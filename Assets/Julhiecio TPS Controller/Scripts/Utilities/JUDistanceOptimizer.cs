using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Serialization;

namespace JUTPS.Optimization
{
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(32000)]
    public class JUDistanceOptimizer : MonoBehaviour
    {
        [Header("Settings")]
        [FormerlySerializedAs("referenceCamera")] public Camera ReferenceCamera;
        [FormerlySerializedAs("checkInterval")] public float CheckInterval = 0.5f;

        // Shared by every optimizer in the scene, 0 means no limit.
        public int MaxAnimatorUpdatesPerFrame = 16;

        [Header("Events")]
        [FormerlySerializedAs("events")] public List<OptimizationDistanceEvent> Events = new List<OptimizationDistanceEvent>();

        private int activeEventIndex = -1;
        private float nextCheckTime;
        private JU.IIsOnRagdoll ragdoll;

        public bool HasActiveEvent => ActiveEvent != null;
        public bool IsOnRagdoll => ragdoll != null && ragdoll.IsOnRagdoll;

        public OptimizationDistanceEvent ActiveEvent
        {
            get
            {
                bool isValidIndex = activeEventIndex >= 0 && activeEventIndex < Events.Count;
                return isValidIndex ? Events[activeEventIndex] : null;
            }
        }

        private void Reset()
        {
            ReferenceCamera = Camera.main;
        }

        private void Start()
        {
            ragdoll = GetComponentInParent<JU.IIsOnRagdoll>();
            FindReferenceCamera();
            SortEventsByDistance();
            nextCheckTime = Time.time + UnityEngine.Random.Range(0f, Mathf.Max(0f, CheckInterval));
        }

        private void Update()
        {
            DistanceCheck();
            JUAnimatorStepScheduler.Step();
        }

        private void OnEnable()
        {
            JUAnimatorStepScheduler.Register(this);
        }

        private void OnDisable()
        {
            JUAnimatorStepScheduler.Unregister(this);
            RevertAll();
        }

        private void OnDestroy()
        {
            RevertAll();
        }

        #region DISTANCE CHECK

        public void ForceUpdateNow()
        {
            nextCheckTime = Time.time;
            DistanceCheck();
        }

        private void DistanceCheck()
        {
            if (Time.time < nextCheckTime) return;

            nextCheckTime = Time.time + Mathf.Max(0.01f, CheckInterval);
            FindReferenceCamera();

            if (ReferenceCamera == null) return;

            float distance = Vector3.Distance(ReferenceCamera.transform.position, transform.position);
            int matchIndex = FindMatchingEventIndex(distance);

            if (matchIndex != activeEventIndex)
            {
                SwitchActiveEvent(matchIndex);
            }
        }

        private int FindMatchingEventIndex(float distance)
        {
            return Events.FindIndex(optimizationEvent => optimizationEvent != null && optimizationEvent.IsInRange(distance));
        }

        private void FindReferenceCamera()
        {
            if (ReferenceCamera == null)
            {
                ReferenceCamera = Camera.main;
            }
        }

        #endregion

        #region EVENTS

        public void RevertAll()
        {
            foreach (var optimizationEvent in Events)
            {
                if (optimizationEvent != null)
                {
                    optimizationEvent.Revert(IsOnRagdoll);
                }
            }

            activeEventIndex = -1;
        }

        private void SwitchActiveEvent(int newEventIndex)
        {
            if (HasActiveEvent)
            {
                ActiveEvent.Revert(IsOnRagdoll);
            }

            activeEventIndex = newEventIndex;

            if (HasActiveEvent)
            {
                ActiveEvent.Apply(this);
            }
        }

        internal void CollectDueAnimators(List<JUAnimatorStepScheduler.AnimatorStepRequest> requests)
        {
            if (!HasActiveEvent || !ActiveEvent.IsManualAnimatorStepActive || IsOnRagdoll) return;

            float sqrDistance = ReferenceCamera != null ? (ReferenceCamera.transform.position - transform.position).sqrMagnitude : 0f;

            ActiveEvent.CollectDueAnimators(Time.deltaTime, sqrDistance, requests);
        }

        private static List<T> GetOwnedComponents<T>(JUDistanceOptimizer owner) where T : Component
        {
            var ownedComponents = new List<T>();

            foreach (var component in owner.GetComponentsInChildren<T>(true))
            {
                if (FindClosestOptimizer(component.transform) == owner)
                {
                    ownedComponents.Add(component);
                }
            }

            return ownedComponents;
        }

        private static JUDistanceOptimizer FindClosestOptimizer(Transform target)
        {
            for (Transform current = target; current != null; current = current.parent)
            {
                if (current.TryGetComponent(out JUDistanceOptimizer optimizer)) return optimizer;
            }

            return null;
        }

        private void SortEventsByDistance()
        {
            Events.Sort((a, b) =>
            {
                if (a == null) return b == null ? 0 : 1;
                if (b == null) return -1;
                return b.DistanceThreshold.CompareTo(a.DistanceThreshold);
            });
        }

        #endregion

        [Serializable]
        public class OptimizationDistanceEvent
        {
            [FormerlySerializedAs("eventName")] public string EventName = "New Optimization Event";
            [FormerlySerializedAs("distanceThreshold")] public float DistanceThreshold = 20f;
            [FormerlySerializedAs("applyWhenBeyond")] public bool ApplyWhenBeyond = true;

            [Header("Physics")]
            [FormerlySerializedAs("setRigidbodiesKinematic")] public bool UseKinematicRigidbodies = true;
            [FormerlySerializedAs("disableColliders")] public bool DisableColliders;

            [Header("Animation")]
            [FormerlySerializedAs("manualAnimatorStep")] public bool UseManualAnimatorStep = true;
            [FormerlySerializedAs("targetAnimatorFPS")] public float TargetAnimatorFPS = 10f;
            [FormerlySerializedAs("fallbackAnimatorUpdateMode")] public AnimatorUpdateMode FallbackAnimatorUpdateMode = AnimatorUpdateMode.Normal;

            [Header("Rendering")]
            [FormerlySerializedAs("disableRenderers")] public bool DisableRenderers = true;

            [Header("Scripts")]
            [FormerlySerializedAs("disableScripts")] public bool DisableScripts = true;
            [FormerlySerializedAs("scriptsToDisable")] public List<MonoBehaviour> ScriptsToDisable = new List<MonoBehaviour>();

            [NonSerialized] private OptimizationRuntimeState state;

            public bool IsManualAnimatorStepActive => UseManualAnimatorStep && TargetAnimatorFPS > 0f;

            public bool IsInRange(float distance)
            {
                return ApplyWhenBeyond ? distance >= DistanceThreshold : distance <= DistanceThreshold;
            }

            #region APPLY

            internal void Apply(JUDistanceOptimizer owner)
            {
                if (state == null)
                {
                    state = new OptimizationRuntimeState();
                }

                if (UseKinematicRigidbodies)
                {
                    ApplyKinematicRigidbodies(owner);
                }

                if (DisableColliders)
                {
                    ApplyDisabledColliders(owner);
                }

                ApplyAnimators(owner);

                if (DisableRenderers)
                {
                    ApplyDisabledRenderers(owner);
                }

                if (DisableScripts)
                {
                    ApplyDisabledScripts();
                }
            }

            private void ApplyKinematicRigidbodies(JUDistanceOptimizer owner)
            {
                foreach (var rigidbody in GetOwnedComponents<Rigidbody>(owner))
                {
                    if (!state.Rigidbodies.ContainsKey(rigidbody))
                    {
                        state.Rigidbodies[rigidbody] = rigidbody.isKinematic;
                    }

                    if (!rigidbody.isKinematic)
                    {
                        rigidbody.linearVelocity = Vector3.zero;
                        rigidbody.angularVelocity = Vector3.zero;
                        rigidbody.isKinematic = true;
                    }
                }
            }

            private void ApplyDisabledColliders(JUDistanceOptimizer owner)
            {
                foreach (var collider in GetOwnedComponents<Collider>(owner))
                {
                    if (!state.Colliders.ContainsKey(collider))
                    {
                        state.Colliders[collider] = collider.enabled;
                    }

                    collider.enabled = false;
                }
            }

            private void ApplyAnimators(JUDistanceOptimizer owner)
            {
                foreach (var animator in GetOwnedComponents<Animator>(owner))
                {
                    if (!state.Animators.ContainsKey(animator))
                    {
                        state.Animators[animator] = new AnimatorState { Enabled = animator.enabled, UpdateMode = animator.updateMode };
                    }

                    if (IsManualAnimatorStepActive)
                    {
                        animator.enabled = false;
                        state.Animators[animator].Timer = 0f;
                    }
                    else
                    {
                        animator.updateMode = FallbackAnimatorUpdateMode;
                    }
                }
            }

            private void ApplyDisabledRenderers(JUDistanceOptimizer owner)
            {
                foreach (var renderer in GetOwnedComponents<Renderer>(owner))
                {
                    if (!state.Renderers.ContainsKey(renderer))
                    {
                        state.Renderers[renderer] = renderer.enabled;
                    }

                    renderer.enabled = false;
                }
            }

            private void ApplyDisabledScripts()
            {
                foreach (var script in ScriptsToDisable)
                {
                    if (script == null || script is JUDistanceOptimizer) continue;

                    if (!state.Scripts.ContainsKey(script))
                    {
                        state.Scripts[script] = script.enabled;
                    }

                    script.enabled = false;
                }
            }

            #endregion

            #region REVERT

            internal void Revert(bool isOnRagdoll)
            {
                if (state == null) return;

                RestoreScripts();
                RestoreRenderers();
                RestoreAnimators(isOnRagdoll);
                RestoreColliders();
                RestoreRigidbodies();

                state.Clear();
            }

            private void RestoreScripts()
            {
                foreach (var pair in state.Scripts)
                {
                    if (pair.Key != null)
                    {
                        pair.Key.enabled = pair.Value;
                    }
                }
            }

            private void RestoreRenderers()
            {
                foreach (var pair in state.Renderers)
                {
                    if (pair.Key != null)
                    {
                        pair.Key.enabled = pair.Value;
                    }
                }
            }

            private void RestoreAnimators(bool isOnRagdoll)
            {
                foreach (var pair in state.Animators)
                {
                    if (pair.Key == null) continue;

                    pair.Key.enabled = pair.Value.Enabled && isOnRagdoll == false;
                    pair.Key.updateMode = pair.Value.UpdateMode;
                }
            }

            private void RestoreColliders()
            {
                foreach (var pair in state.Colliders)
                {
                    if (pair.Key != null)
                    {
                        pair.Key.enabled = pair.Value;
                    }
                }
            }

            private void RestoreRigidbodies()
            {
                foreach (var pair in state.Rigidbodies)
                {
                    if (pair.Key != null)
                    {
                        pair.Key.isKinematic = pair.Value;
                    }
                }
            }

            #endregion

            #region ANIMATOR STEP

            internal void CollectDueAnimators(float deltaTime, float sqrDistance, List<JUAnimatorStepScheduler.AnimatorStepRequest> requests)
            {
                if (state == null) return;

                float step = 1f / Mathf.Max(1f, TargetAnimatorFPS);

                foreach (var pair in state.Animators)
                {
                    Animator animator = pair.Key;
                    AnimatorState animatorState = pair.Value;

                    if (animator == null) continue;

                    if (animator.enabled)
                    {
                        animatorState.Enabled = true;
                        animator.enabled = false;
                    }

                    animatorState.Timer += deltaTime;

                    if (animatorState.Timer >= step)
                    {
                        requests.Add(new JUAnimatorStepScheduler.AnimatorStepRequest(animator, animatorState, sqrDistance));
                    }
                }
            }

            #endregion
        }

        private class OptimizationRuntimeState
        {
            public readonly Dictionary<Rigidbody, bool> Rigidbodies = new Dictionary<Rigidbody, bool>();
            public readonly Dictionary<Collider, bool> Colliders = new Dictionary<Collider, bool>();
            public readonly Dictionary<Renderer, bool> Renderers = new Dictionary<Renderer, bool>();
            public readonly Dictionary<MonoBehaviour, bool> Scripts = new Dictionary<MonoBehaviour, bool>();
            public readonly Dictionary<Animator, AnimatorState> Animators = new Dictionary<Animator, AnimatorState>();

            public void Clear()
            {
                Rigidbodies.Clear();
                Colliders.Clear();
                Renderers.Clear();
                Scripts.Clear();
                Animators.Clear();
            }
        }

        internal class AnimatorState
        {
            public bool Enabled;
            public AnimatorUpdateMode UpdateMode;
            public float Timer;
        }
    }
}
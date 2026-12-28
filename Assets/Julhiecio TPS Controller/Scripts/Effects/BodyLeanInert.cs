using System.Collections.Generic;
using JUTPSActions;
using UnityEngine;
#if UNITY_EDITOR
using UnityEditor;
#endif

namespace JUTPS.FX
{
    // Needs to run before the character LateUpdate.
    [DefaultExecutionOrder(-10)]
    [AddComponentMenu("JU TPS/FX/Body Lean")]
    public class BodyLeanInert : JUTPSAction
    {
        [System.Serializable]
        public class SpineBone
        {
            public Transform Bone;
            [Range(0, 1)] public float ForwardWeight;
            [Range(0, 1)] public float BackwardWeight;
            [Range(0, 1)] public float SideWeight;

            private Quaternion AnimatedLocalRotation;
            private Quaternion LeanedLocalRotation;

            public Vector3 AnimatedPosition { get; private set; }

            public SpineBone(Transform bone, float weight)
            {
                Bone = bone;
                ForwardWeight = weight;
                BackwardWeight = weight;
                SideWeight = weight;
            }

            // When the Animator did not write a new pose, goes back to the last animated one.
            public void StoreAnimatedPose()
            {
                if (Bone.localRotation.Equals(LeanedLocalRotation)) Bone.localRotation = AnimatedLocalRotation;

                AnimatedLocalRotation = Bone.localRotation;
                AnimatedPosition = Bone.position;
            }

            public void Lean(float forwardLean, float sideLean, Vector3 forwardLeanAxis, Vector3 sideLeanAxis)
            {
                float forwardAngle = forwardLean * (forwardLean > 0 ? ForwardWeight : BackwardWeight);

                Bone.rotation = GetLeanRotation(forwardAngle, sideLean * SideWeight, forwardLeanAxis, sideLeanAxis) * Bone.rotation;
                LeanedLocalRotation = Bone.localRotation;
            }
        }

        public enum Axis { X, Y, Z }

        [Header("Root")]
        // Empty uses this transform.
        public Transform Root;

        [Header("Spine")]
        // The sum of the weights should be 1.
        public SpineBone[] SpineBones;

        [Header("Speed")]
        public float SpeedLeanIntensity = 0.8f;

        [Header("Acceleration")]
        public float AccelerationLeanIntensity = 2;
        public float SideLeanIntensity = 0.8f;
        // Speed changes smaller than this are ignored.
        public float AccelerationThreshold = 0.5f;
        public float AccelerationSimulationSpeed = 20;

        [Header("Brake")]
        public float BrakeLeanIntensity = 2.5f;
        public float BrakeThreshold = 2;
        public float BrakeFullDeceleration = 8;
        // How much of the brake lean is kept while the move input is pressed.
        [Range(0, 1)] public float BrakeWhileInputWeight = 0.2f;
        public float BrakeSimulationSpeed = 8;

        [Header("Input")]
        public bool UsePlayerInput = true;
        public float InputLeanIntensity = 4;

        [Header("Limits")]
        [Range(0, 60)] public float MaxForwardLean = 25;
        [Range(0, 60)] public float MaxBackwardLean = 10;
        [Range(0, 60)] public float MaxLeftLean = 12;
        [Range(0, 60)] public float MaxRightLean = 12;

        [Header("Simulation")]
        public float SimulationSpeed = 10;

        [Header("Body Drop")]
        public JUFootPlacement JUFootPlacer;
        [UnityEngine.Serialization.FormerlySerializedAs("RootBoneSpineMovement")]
        public bool EnableBodyDrop = true;
        [UnityEngine.Serialization.FormerlySerializedAs("RootBoneDownMovementIntensity")]
        public float BodyDropIntensity = 0.25f;

        [Header("Gizmos")]
        public bool ShowSpineGizmos = true;
        public bool ShowLimitGizmos = true;

        private Rigidbody RootRigidbody;
        private Vector3 LastRootPosition;
        private Vector3 LastRootVelocity;
        private Vector3 LocalVelocity;
        private float ForwardSpeedChange;
        private float SideAcceleration;

        private float ForwardLean;
        private float SideLean;
        private float SpeedLean;
        private float AccelerationLean;
        private float BrakeLean;
        private float InputLean;

        private Vector3 RootPosition => RootRigidbody ? RootRigidbody.position : Root.position;

        private bool IsUsingPlayerInput => UsePlayerInput && TPSCharacter.IsPlayer && TPSCharacter.UseDefaultControllerInput && TPSCharacter.DirectionTransform;
        private bool CanApplyLean => anim && anim.enabled && Root && TPSCharacter.IsRagdolled == false;
        private bool IsAimingWeapon => TPSCharacter.IsAiming || TPSCharacter.FiringMode;
        private bool IsLeanBlocked => TPSCharacter.IsMeleeAttacking || TPSCharacter.IsDriving || TPSCharacter.IsDead || TPSCharacter.IsGrounded == false;

        protected override void Awake()
        {
            base.Awake();

            if (!Root) Root = transform;
            RootRigidbody = Root.GetComponent<Rigidbody>();
            if (!JUFootPlacer) JUFootPlacer = GetComponent<JUFootPlacement>();
            if (SpineBones == null || SpineBones.Length == 0) SetupHumanoidSpineBones();
        }

        private void Reset()
        {
            SetupHumanoidSpineBones();
        }

        private void OnEnable()
        {
            ResetMovement();
            ResetLean();
        }

        private void FixedUpdate()
        {
            MovementCheck();
        }

        private void LateUpdate()
        {
            if (CanApplyLean == false)
            {
                ResetLean();
                return;
            }

            LeanUpdate();
            BodyDrop();
            ApplyLean();
        }

        #region SPINE SETUP
        public void SetupHumanoidSpineBones()
        {
            if (!anim || !anim.isHuman) return;

            List<SpineBone> spineBones = new List<SpineBone>();
            AddHumanoidSpineBone(spineBones, HumanBodyBones.Hips, 0);
            AddHumanoidSpineBone(spineBones, HumanBodyBones.Spine, 0.4f);
            AddHumanoidSpineBone(spineBones, HumanBodyBones.Chest, 0.35f);
            AddHumanoidSpineBone(spineBones, HumanBodyBones.UpperChest, 0.25f);

            SpineBones = spineBones.ToArray();
        }

        private void AddHumanoidSpineBone(List<SpineBone> spineBones, HumanBodyBones humanBone, float weight)
        {
            Transform bone = anim.GetBoneTransform(humanBone);
            if (bone) spineBones.Add(new SpineBone(bone, weight));
        }
        #endregion

        #region MOVEMENT
        private void MovementCheck()
        {
            if (!Root) return;

            Vector3 rootPosition = RootPosition;
            Vector3 rootVelocity = Vector3.ProjectOnPlane(rootPosition - LastRootPosition, Root.up) / Time.fixedDeltaTime;
            Vector3 rootAcceleration = (rootVelocity - LastRootVelocity) / Time.fixedDeltaTime;

            float speedChange = (rootVelocity.magnitude - LastRootVelocity.magnitude) / Time.fixedDeltaTime;
            float forwardSpeedChange = speedChange * Vector3.Dot((rootVelocity + LastRootVelocity).normalized, Root.forward);

            LastRootPosition = rootPosition;
            LastRootVelocity = rootVelocity;

            float simulationStep = AccelerationSimulationSpeed * Time.fixedDeltaTime;
            LocalVelocity = Root.InverseTransformDirection(rootVelocity);
            ForwardSpeedChange = Mathf.Lerp(ForwardSpeedChange, forwardSpeedChange, simulationStep);
            SideAcceleration = Mathf.Lerp(SideAcceleration, Root.InverseTransformDirection(rootAcceleration).x, simulationStep);
        }

        private Vector3 GetLocalInput()
        {
            if (IsUsingPlayerInput == false) return Vector3.zero;

            float inputAmount = Mathf.Clamp01(new Vector2(TPSCharacter.HorizontalX, TPSCharacter.VerticalY).magnitude);
            Vector3 inputDirection = Vector3.ProjectOnPlane(TPSCharacter.DirectionTransform.forward, Root.up).normalized;

            return Root.InverseTransformDirection(inputDirection) * inputAmount;
        }

        private void ResetMovement()
        {
            if (Root) LastRootPosition = RootPosition;

            LastRootVelocity = Vector3.zero;
            LocalVelocity = Vector3.zero;
            ForwardSpeedChange = 0;
            SideAcceleration = 0;
        }
        #endregion

        #region LEAN
        private void LeanUpdate()
        {
            SpeedLean = 0;
            AccelerationLean = 0;
            BrakeLean = 0;
            InputLean = 0;
            float targetSideLean = 0;

            if (IsAimingWeapon)
            {
                ResetLean();
                return;
            }

            if (IsLeanBlocked == false)
            {
                Vector3 localInput = GetLocalInput();

                SpeedLean = LocalVelocity.z * SpeedLeanIntensity;
                AccelerationLean = Mathf.Max(0, ForwardSpeedChange - AccelerationThreshold) * AccelerationLeanIntensity;
                BrakeLean = GetBrakeLean(localInput.magnitude);
                InputLean = localInput.z * InputLeanIntensity;

                targetSideLean = ApplyAccelerationThreshold(SideAcceleration) * SideLeanIntensity + localInput.x * InputLeanIntensity;
            }

            float targetForwardLean = Mathf.Clamp(SpeedLean + AccelerationLean + BrakeLean + InputLean, -MaxBackwardLean, MaxForwardLean);
            targetSideLean = Mathf.Clamp(targetSideLean, -MaxLeftLean, MaxRightLean);

            bool isLeaningBack = ForwardLean < 0 || targetForwardLean < 0;
            ForwardLean = Mathf.Lerp(ForwardLean, targetForwardLean, (isLeaningBack ? BrakeSimulationSpeed : SimulationSpeed) * Time.deltaTime);
            SideLean = Mathf.Lerp(SideLean, targetSideLean, SimulationSpeed * Time.deltaTime);
        }

        private float GetBrakeLean(float inputAmount)
        {
            float brakeAmount = Mathf.InverseLerp(BrakeThreshold, BrakeFullDeceleration, -ForwardSpeedChange);
            return -brakeAmount * LocalVelocity.magnitude * BrakeLeanIntensity * Mathf.Lerp(1, BrakeWhileInputWeight, inputAmount);
        }

        private float ApplyAccelerationThreshold(float acceleration)
        {
            return Mathf.Sign(acceleration) * Mathf.Max(0, Mathf.Abs(acceleration) - AccelerationThreshold);
        }

        private void BodyDrop()
        {
            if (EnableBodyDrop == false || !JUFootPlacer || ForwardLean >= 0) return;

            JUFootPlacer.LastBodyPositionY -= BodyDropIntensity * -ForwardLean / 10 * Time.deltaTime;
        }

        // Refresh all poses before leaning.
        private void ApplyLean()
        {
            if (SpineBones == null) return;

            foreach (SpineBone spineBone in SpineBones)
            {
                if (spineBone.Bone) spineBone.StoreAnimatedPose();
            }

            foreach (SpineBone spineBone in SpineBones)
            {
                if (spineBone.Bone) spineBone.Lean(ForwardLean, SideLean, Root.right, Root.forward);
            }
        }

        private void ResetLean()
        {
            ForwardLean = 0;
            SideLean = 0;
        }

        private static Quaternion GetLeanRotation(float forwardLean, float sideLean, Vector3 forwardLeanAxis, Vector3 sideLeanAxis)
        {
            return Quaternion.AngleAxis(forwardLean, forwardLeanAxis) * Quaternion.AngleAxis(-sideLean, sideLeanAxis);
        }
        #endregion

        #region GIZMOS
#if UNITY_EDITOR
        private void OnDrawGizmosSelected()
        {
            if (!GetSpineEnds(out Transform spineBase, out Transform spineTop)) return;

            Transform root = Root ? Root : transform;
            float spineLength = Mathf.Max(Vector3.Distance(spineBase.position, spineTop.position), 0.3f);

            if (ShowSpineGizmos) DrawSpineGizmos(root, spineBase, spineTop, spineLength);
            if (ShowLimitGizmos) DrawLimitGizmos(root, spineBase.position, spineLength);
        }

        private void DrawSpineGizmos(Transform root, Transform spineBase, Transform spineTop, float spineLength)
        {
            float leanAmount = Mathf.Max(GetLeanAmount(ForwardLean, MaxBackwardLean, MaxForwardLean), GetLeanAmount(SideLean, MaxLeftLean, MaxRightLean));
            Color leanColor = Color.Lerp(Color.green, Color.red, leanAmount);

            Vector3 lastBonePosition = Vector3.zero;
            Vector3 lastAnimatedPosition = Vector3.zero;
            bool isFirstBone = true;

            foreach (SpineBone spineBone in SpineBones)
            {
                if (!spineBone.Bone) continue;

                Vector3 bonePosition = spineBone.Bone.position;

                Handles.color = leanColor;
                Handles.DrawWireDisc(bonePosition, root.up, 0.03f);
                if (isFirstBone == false) Handles.DrawLine(lastBonePosition, bonePosition);

                if (Application.isPlaying)
                {
                    Handles.color = Color.white;
                    Handles.DrawWireDisc(spineBone.AnimatedPosition, root.up, 0.02f);
                    if (isFirstBone == false) Handles.DrawDottedLine(lastAnimatedPosition, spineBone.AnimatedPosition, 2);
                }

                lastBonePosition = bonePosition;
                lastAnimatedPosition = spineBone.AnimatedPosition;
                isFirstBone = false;
            }

            if (Application.isPlaying == false) return;

            Vector3 leanDirection = GetLeanRotation(ForwardLean, SideLean, root.right, root.forward) * root.up;

            Handles.color = leanColor;
            Handles.DrawLine(spineBase.position, spineBase.position + leanDirection * spineLength);
            Handles.color = Color.white;
            Handles.DrawDottedLine(spineBase.position, spineBase.position + root.up * spineLength, 2);
            Handles.Label(spineTop.position + root.up * 0.15f, "Forward " + ForwardLean.ToString("0.0") + "  Side " + SideLean.ToString("0.0")
                + "\nSpeed " + SpeedLean.ToString("0.0") + "  Acceleration " + AccelerationLean.ToString("0.0") + "  Brake " + BrakeLean.ToString("0.0") + "  Input " + InputLean.ToString("0.0"));
        }

        private void DrawLimitGizmos(Transform root, Vector3 center, float radius)
        {
            Vector3 backwardLimit = Quaternion.AngleAxis(-MaxBackwardLean, root.right) * root.up;
            Vector3 rightLimit = Quaternion.AngleAxis(-MaxRightLean, root.forward) * root.up;

            DrawLimitArc(center, root.right, backwardLimit, MaxBackwardLean + MaxForwardLean, radius, new Color(1, 0.8f, 0.2f));
            DrawLimitArc(center, root.forward, rightLimit, MaxRightLean + MaxLeftLean, radius, new Color(0.2f, 0.8f, 1));
        }

        private void DrawLimitArc(Vector3 center, Vector3 normal, Vector3 from, float angle, float radius, Color color)
        {
            Vector3 to = Quaternion.AngleAxis(angle, normal) * from;

            Handles.color = new Color(color.r, color.g, color.b, 0.08f);
            Handles.DrawSolidArc(center, normal, from, angle, radius);

            Handles.color = color;
            Handles.DrawWireArc(center, normal, from, angle, radius);
            Handles.DrawLine(center, center + from * radius);
            Handles.DrawLine(center, center + to * radius);
        }

        private bool GetSpineEnds(out Transform spineBase, out Transform spineTop)
        {
            spineBase = null;
            spineTop = null;
            if (SpineBones == null) return false;

            foreach (SpineBone spineBone in SpineBones)
            {
                if (!spineBone.Bone) continue;

                if (!spineBase) spineBase = spineBone.Bone;
                spineTop = spineBone.Bone;
            }

            return spineBase;
        }

        private static float GetLeanAmount(float lean, float negativeLimit, float positiveLimit)
        {
            float limit = lean > 0 ? positiveLimit : negativeLimit;
            return limit > 0 ? Mathf.Abs(lean) / limit : 0;
        }
#endif
        #endregion
    }
}

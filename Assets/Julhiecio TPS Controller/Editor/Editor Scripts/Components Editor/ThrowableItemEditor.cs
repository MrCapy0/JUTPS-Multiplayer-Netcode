#if UNITY_EDITOR

using System.Collections.Generic;
using JUTPS.ItemSystem;
using JUTPSEditor;
using UnityEditor;
using UnityEngine;

namespace JUTPS.CustomEditors
{
    [CustomEditor(typeof(ThrowableItem), true)]
    public class ThrowableItemEditor : JUItemEditor
    {
        private const float ArcTimeStep = 0.03f;
        private const float MaxArcTime = 5;
        private const float ArcLineWidth = 3;
        private const float LandingDiscRadius = 0.15f;

        private static readonly string[] ThrowProperties =
        {
            nameof(ThrowableItem.ActiveOnThrow),
            nameof(ThrowableItem.ThrowForce),
            nameof(ThrowableItem.ThrowUpForce),
            nameof(ThrowableItem.RotationForce),
            nameof(ThrowableItem.SecondsToDestroy),
            nameof(ThrowableItem.PositionToThrow),
            nameof(ThrowableItem.DirectionToThrow)
        };

        private static readonly string[] ThrowAnimationProperties =
        {
            nameof(ThrowableItem.AnimationTriggerParameterName),
            nameof(ThrowableItem.ThrowAnimationLayer),
            nameof(ThrowableItem.TransitionLayerSpeed)
        };

        private bool isThrowOpen;
        private bool isThrowAnimationOpen;

        private ThrowableItem Throwable => (ThrowableItem)target;

        protected override void OnEnable()
        {
            base.OnEnable();
            isThrowOpen = LoadTabState(nameof(isThrowOpen), true);
            isThrowAnimationOpen = LoadTabState(nameof(isThrowAnimationOpen));
        }

        protected override void OnDisable()
        {
            SaveTabState(nameof(isThrowOpen), isThrowOpen);
            SaveTabState(nameof(isThrowAnimationOpen), isThrowAnimationOpen);
            base.OnDisable();
        }

        protected virtual void OnSceneGUI()
        {
            if (Throwable.IsThrowed) return;

            Transform owner = GetOwner();

            DrawThrowPositionHandle(owner);
            DrawThrowArc(owner);
        }

        #region THROW
        protected override void DrawExtraTabs()
        {
            isThrowOpen = DrawTab(isThrowOpen, "Rigidbody Icon", "Throw");
            DrawThrow();

            isThrowAnimationOpen = DrawTab(isThrowAnimationOpen, "AnimationClip Icon", "Throw Animation");
            DrawThrowAnimation();
        }

        protected override void AddTabProperties(HashSet<string> tabProperties)
        {
            base.AddTabProperties(tabProperties);

            tabProperties.UnionWith(ThrowProperties);
            tabProperties.UnionWith(ThrowAnimationProperties);
            tabProperties.Add(nameof(ThrowableItem.EnableDefaultThrowAnimation));
        }

        private void DrawThrow()
        {
            if (!isThrowOpen) return;

            if (!Throwable.TryGetComponent(out Rigidbody _))
            {
                GUILayout.Label("This item needs a Rigidbody to be thrown", CustomEditorStyles.WarningStyle());
            }

            DrawProperties(ThrowProperties);
            GUILayout.Space(SectionSpace);
        }

        private void DrawThrowAnimation()
        {
            if (!isThrowAnimationOpen) return;

            SerializedProperty enableDefaultThrowAnimation = serializedObject.FindProperty(nameof(ThrowableItem.EnableDefaultThrowAnimation));

            EditorGUI.BeginDisabledGroup(!enableDefaultThrowAnimation.boolValue);
            DrawProperties(ThrowAnimationProperties);
            EditorGUI.EndDisabledGroup();

            EditorGUILayout.PropertyField(enableDefaultThrowAnimation);
            GUILayout.Space(SectionSpace);
        }

        protected override void DrawStateFields()
        {
            base.DrawStateFields();
            EditorGUILayout.Toggle("Is Throwed", Throwable.IsThrowed);
        }
        #endregion

        #region SCENE VIEW
        // Items outside a character are previewed as if thrown from their own position.
        private Transform GetOwner()
        {
            if (Throwable.Owner != null) return Throwable.Owner.transform;

            JUCharacterController character = Throwable.GetComponentInParent<JUCharacterController>(true);
            return character != null ? character.transform : Throwable.transform;
        }

        private void DrawThrowPositionHandle(Transform owner)
        {
            Vector3 throwPosition = owner.TransformPoint(Throwable.PositionToThrow);

            EditorGUI.BeginChangeCheck();
            throwPosition = Handles.PositionHandle(throwPosition, owner.rotation);

            if (EditorGUI.EndChangeCheck())
            {
                serializedObject.Update();
                serializedObject.FindProperty(nameof(ThrowableItem.PositionToThrow)).vector3Value = owner.InverseTransformPoint(throwPosition);
                serializedObject.ApplyModifiedProperties();
            }
        }

        private void DrawThrowArc(Transform owner)
        {
            if (Event.current.type != EventType.Repaint) return;
            if (!Throwable.TryGetComponent(out Rigidbody throwableRigidbody)) return;

            Vector3 startPosition = owner.TransformPoint(Throwable.PositionToThrow);
            Vector3 impulse = owner.rotation * Throwable.DirectionToThrow * Throwable.ThrowForce + owner.up * Throwable.ThrowUpForce;
            Vector3 startVelocity = impulse / throwableRigidbody.mass;
            Vector3 gravity = throwableRigidbody.useGravity ? Physics.gravity : Vector3.zero;

            float arcTime = Throwable.SecondsToDestroy > 0 ? Mathf.Min(Throwable.SecondsToDestroy, MaxArcTime) : MaxArcTime;
            List<Vector3> arcPoints = new List<Vector3> { startPosition };
            bool hasLanded = false;

            // The arc ends at the height of the owner origin.
            for (float time = ArcTimeStep; time <= arcTime && !hasLanded; time += ArcTimeStep)
            {
                Vector3 position = startPosition + startVelocity * time + gravity * (0.5f * time * time);
                arcPoints.Add(position);
                hasLanded = position.y <= owner.position.y;
            }

            Handles.color = Color.yellow;
            Handles.DrawAAPolyLine(ArcLineWidth, arcPoints.ToArray());

            if (hasLanded)
            {
                Handles.DrawWireDisc(arcPoints[arcPoints.Count - 1], Vector3.up, LandingDiscRadius);
            }

            Handles.color = Color.white;
        }
        #endregion
    }
}

#endif

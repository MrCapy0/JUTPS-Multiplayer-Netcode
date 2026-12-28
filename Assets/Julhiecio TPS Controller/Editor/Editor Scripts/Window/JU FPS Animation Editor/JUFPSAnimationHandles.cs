#if UNITY_EDITOR

using JUTPS.FPSAnimation;
using UnityEditor;
using UnityEngine;

namespace JUTPSEditor
{
    public static class JUFPSAnimationHandles
    {
        private const float HandButtonSize = 0.025f;
        private const float HandNameDistance = 0.06f;

        private static readonly Color HandColor = new Color(0.35f, 0.62f, 0.95f, 0.8f);

        // Returns true while the user moves the hand.
        public static bool DrawHand(JUFPSAnimationPreview preview, bool isRightHand, out Vector3 position, out Quaternion rotation)
        {
            JUArmIK arm = preview.GetArm(isRightHand);
            position = arm.HandPosition;
            rotation = arm.HandRotation;

            EditorGUI.BeginChangeCheck();

            if (Tools.current == Tool.Rotate)
            {
                rotation = Handles.RotationHandle(rotation, position);
            }
            else
            {
                position = Handles.PositionHandle(position, Tools.pivotRotation == PivotRotation.Local ? rotation : preview.ViewRotation);
            }

            return EditorGUI.EndChangeCheck();
        }

        public static void DrawHandName(JUFPSAnimationPreview preview, bool isRightHand, string handName)
        {
            Handles.Label(preview.GetArm(isRightHand).HandPosition + Vector3.up * HandNameDistance, handName, EditorStyles.whiteLabel);
        }

        public static bool DrawSelectHandButton(JUFPSAnimationPreview preview, bool isRightHand)
        {
            Handles.color = HandColor;
            return Handles.Button(preview.GetArm(isRightHand).HandPosition, Quaternion.identity, HandButtonSize, HandButtonSize * 1.5f, Handles.SphereHandleCap);
        }
    }
}

#endif

#if UNITY_EDITOR

using JUTPS.VehicleSystem;
using JUTPSEditor;
using UnityEditor;
using UnityEngine;

namespace JUTPS.CustomEditors
{
    [CustomEditor(typeof(CarController))]
    public class CarControllerEditor : JUWheeledVehicleEditor
    {
        private const string WheelAxlesName = "_wheelAxles";
        private const float WheelLabelWidth = 55;
        private const float WheelColumnSpacing = 6;

        private bool isWheelsOpen;

        protected override string Title => "Car Controller";
        protected override string OverturnCheckName => nameof(CarController.OverturnCheck);

        protected override void OnEnable()
        {
            base.OnEnable();
            isWheelsOpen = LoadTabState(nameof(isWheelsOpen));
        }

        protected override void OnDisable()
        {
            base.OnDisable();
            SaveTabState(nameof(isWheelsOpen), isWheelsOpen);
        }

        protected override void DrawControllerTabs(GUIStyle tabStyle)
        {
            isWheelsOpen = GUILayout.Toggle(isWheelsOpen, JUWizardIcons.Content("WheelCollider Icon", "Wheels"), tabStyle);
            DrawWheels();
        }

        #region WHEELS
        private void DrawWheels()
        {
            if (!isWheelsOpen) return;

            SerializedProperty wheelAxles = serializedObject.FindProperty(WheelAxlesName);
            int removedAxleIndex = -1;

            if (wheelAxles.arraySize == 0)
            {
                DrawWarning("There are no wheel axles, the vehicle will not move.");
            }

            for (int i = 0; i < wheelAxles.arraySize; i++)
            {
                JUWizardStyles.DrawSectionHeader($"Axle {i + 1}");
                DrawAxle(wheelAxles.GetArrayElementAtIndex(i));

                if (GUILayout.Button(JUWizardIcons.Content("Toolbar Minus", "Remove Axle")))
                {
                    removedAxleIndex = i;
                }
            }

            GUILayout.Space(SectionSpace);

            if (GUILayout.Button(JUWizardIcons.Content("Toolbar Plus", "Add Axle")))
            {
                AddAxle(wheelAxles);
            }

            if (removedAxleIndex >= 0)
            {
                wheelAxles.DeleteArrayElementAtIndex(removedAxleIndex);
            }

            GUILayout.Space(SectionSpace);
        }

        private void DrawAxle(SerializedProperty axle)
        {
            DrawChild(axle, nameof(CarController.WheelAxle.ThrottleInfluence));
            DrawChild(axle, nameof(CarController.WheelAxle.BrakeInfluence));
            DrawChild(axle, nameof(CarController.WheelAxle.MaxSteerAngle));

            SerializedProperty leftWheelCollider = axle.FindPropertyRelative(nameof(CarController.WheelAxle.LeftWheelCollider));
            SerializedProperty leftWheelMesh = axle.FindPropertyRelative(nameof(CarController.WheelAxle.LeftWheelMesh));
            SerializedProperty rightWheelCollider = axle.FindPropertyRelative(nameof(CarController.WheelAxle.RightWheelCollider));
            SerializedProperty rightWheelMesh = axle.FindPropertyRelative(nameof(CarController.WheelAxle.RightWheelMesh));

            EditorGUILayout.BeginHorizontal();
            DrawWheelColumn(leftWheelCollider, leftWheelMesh);
            GUILayout.Space(WheelColumnSpacing);
            DrawWheelColumn(rightWheelCollider, rightWheelMesh);
            EditorGUILayout.EndHorizontal();

            DrawWheelWarnings("Left wheel", leftWheelCollider, leftWheelMesh);
            DrawWheelWarnings("Right wheel", rightWheelCollider, rightWheelMesh);
        }

        private void DrawWheelColumn(SerializedProperty wheelCollider, SerializedProperty wheelMesh)
        {
            float defaultLabelWidth = EditorGUIUtility.labelWidth;
            EditorGUIUtility.labelWidth = WheelLabelWidth;

            EditorGUILayout.BeginVertical(JUWizardStyles.Flexible);
            EditorGUILayout.PropertyField(wheelCollider, new GUIContent("Collider"), JUWizardStyles.Flexible);
            EditorGUILayout.PropertyField(wheelMesh, new GUIContent("Mesh"), JUWizardStyles.Flexible);
            EditorGUILayout.EndVertical();

            EditorGUIUtility.labelWidth = defaultLabelWidth;
        }

        private void AddAxle(SerializedProperty wheelAxles)
        {
            wheelAxles.arraySize++;

            // A new array element copies the last one, the same wheels can't be on two axles.
            SerializedProperty axle = wheelAxles.GetArrayElementAtIndex(wheelAxles.arraySize - 1);
            axle.FindPropertyRelative(nameof(CarController.WheelAxle.LeftWheelCollider)).objectReferenceValue = null;
            axle.FindPropertyRelative(nameof(CarController.WheelAxle.LeftWheelMesh)).objectReferenceValue = null;
            axle.FindPropertyRelative(nameof(CarController.WheelAxle.RightWheelCollider)).objectReferenceValue = null;
            axle.FindPropertyRelative(nameof(CarController.WheelAxle.RightWheelMesh)).objectReferenceValue = null;
        }
        #endregion
    }
}

#endif

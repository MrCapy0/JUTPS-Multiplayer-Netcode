#if UNITY_EDITOR

using JUTPS.VehicleSystem;
using JUTPSEditor;
using UnityEditor;
using UnityEngine;

namespace JUTPS.CustomEditors
{
    [CustomEditor(typeof(MotorcycleController))]
    public class MotorcycleControllerEditor : JUWheeledVehicleEditor
    {
        private bool isWheelsOpen;
        private bool isInclinationOpen;
        private bool isLoopingOpen;

        protected override string Title => "Motorcycle Controller";
        protected override string OverturnCheckName => nameof(MotorcycleController.OverturnCheck);

        protected override void OnEnable()
        {
            base.OnEnable();
            isWheelsOpen = LoadTabState(nameof(isWheelsOpen));
            isInclinationOpen = LoadTabState(nameof(isInclinationOpen));
            isLoopingOpen = LoadTabState(nameof(isLoopingOpen));
        }

        protected override void OnDisable()
        {
            base.OnDisable();
            SaveTabState(nameof(isWheelsOpen), isWheelsOpen);
            SaveTabState(nameof(isInclinationOpen), isInclinationOpen);
            SaveTabState(nameof(isLoopingOpen), isLoopingOpen);
        }

        protected override void DrawControllerTabs(GUIStyle tabStyle)
        {
            isWheelsOpen = GUILayout.Toggle(isWheelsOpen, JUWizardIcons.Content("WheelCollider Icon", "Wheels"), tabStyle);
            DrawWheels();

            isInclinationOpen = GUILayout.Toggle(isInclinationOpen, JUWizardIcons.Content("RotateTool", "Inclination"), tabStyle);
            DrawInclination();

            isLoopingOpen = GUILayout.Toggle(isLoopingOpen, JUWizardIcons.Content("Refresh", "Looping"), tabStyle);
            DrawLooping();
        }

        #region WHEELS
        private void DrawWheels()
        {
            if (!isWheelsOpen) return;

            DrawWheel("Front Wheel", nameof(MotorcycleController.FrontWheel));
            DrawWheel("Back Wheel", nameof(MotorcycleController.BackWheel));
            GUILayout.Space(SectionSpace);
        }

        private void DrawWheel(string wheelName, string propertyName)
        {
            SerializedProperty wheel = serializedObject.FindProperty(propertyName);

            JUWizardStyles.DrawSectionHeader(wheelName);
            DrawChildren(wheel);

            SerializedProperty wheelCollider = wheel.FindPropertyRelative(nameof(MotorcycleController.Wheel.WheelCollider));
            SerializedProperty wheelMesh = wheel.FindPropertyRelative(nameof(MotorcycleController.Wheel.WheelMesh));
            DrawWheelWarnings(wheelName, wheelCollider, wheelMesh);
        }
        #endregion

        #region INCLINATION
        private void DrawInclination()
        {
            if (!isInclinationOpen) return;

            DrawChildren(serializedObject.FindProperty(nameof(MotorcycleController.Inclination)));

            SerializedProperty usePhysicalLean = DrawProperty(nameof(MotorcycleController.UsePhysicalLean));

            EditorGUI.BeginDisabledGroup(!usePhysicalLean.boolValue);
            DrawProperty(nameof(MotorcycleController.PhysicalLeanStiffness));
            EditorGUI.EndDisabledGroup();

            GUILayout.Space(SectionSpace);
        }
        #endregion

        #region LOOPING
        private void DrawLooping()
        {
            if (!isLoopingOpen) return;

            SerializedProperty enableLooping = DrawProperty(nameof(MotorcycleController.EnableLooping));

            EditorGUI.BeginDisabledGroup(!enableLooping.boolValue);
            DrawProperty(nameof(MotorcycleController.LoopTag));
            DrawProperty(nameof(MotorcycleController.AlignWithLoopSpeed));
            EditorGUI.EndDisabledGroup();

            GUILayout.Space(SectionSpace);
        }
        #endregion
    }
}

#endif

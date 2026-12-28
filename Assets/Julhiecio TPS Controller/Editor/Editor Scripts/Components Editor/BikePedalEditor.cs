#if UNITY_EDITOR

using JUTPS.VehicleSystem;
using JUTPSEditor;
using UnityEditor;
using UnityEngine;

namespace JUTPS.CustomEditors
{
    [CustomEditor(typeof(BikePedal))]
    public class BikePedalEditor : Editor
    {
        private const float TabIconSize = 16;
        private const float SectionSpace = 6;

        private bool isPedalsOpen;
        private bool isIKTargetsOpen;

        private BikePedal Pedal => (BikePedal)target;

        private void OnEnable()
        {
            isPedalsOpen = LoadTabState(nameof(isPedalsOpen), true);
            isIKTargetsOpen = LoadTabState(nameof(isIKTargetsOpen));
        }

        private void OnDisable()
        {
            SaveTabState(nameof(isPedalsOpen), isPedalsOpen);
            SaveTabState(nameof(isIKTargetsOpen), isIKTargetsOpen);
        }

        public override void OnInspectorGUI()
        {
            using JUInspectorScope inspectorScope = new JUInspectorScope();

            serializedObject.Update();

            GUIStyle tabStyle = CustomEditorStyles.Toolbar();
            CustomEditorUtilities.JUTPSTitle("Bike Pedal");
            DrawMissingReferences();
            EditorGUIUtility.SetIconSize(new Vector2(TabIconSize, TabIconSize));

            isPedalsOpen = GUILayout.Toggle(isPedalsOpen, JUWizardIcons.Content("WheelCollider Icon", "Pedals"), tabStyle);
            DrawPedals();

            isIKTargetsOpen = GUILayout.Toggle(isIKTargetsOpen, JUWizardIcons.Content("Avatar Icon", "IK Targets"), tabStyle);
            DrawIKTargets();

            EditorGUIUtility.SetIconSize(Vector2.zero);
            serializedObject.ApplyModifiedProperties();
        }

        private void DrawMissingReferences()
        {
            if (Pedal.GetComponentInParent<MotorcycleController>(true) == null)
            {
                GUILayout.Label("There is no Motorcycle Controller on the parent objects, the pedals won't rotate.", CustomEditorStyles.WarningStyle());
            }

            if (Pedal.RightPedal == null || Pedal.LeftPedal == null)
            {
                GUILayout.Label("Right Pedal and Left Pedal are required, the script throws errors without them.", CustomEditorStyles.WarningStyle());
            }

            if (Pedal.BackWheel == null || Pedal.RightFootTarget == null || Pedal.LeftFootTarget == null)
            {
                GUILayout.Label("Back Wheel and both foot targets are required, the pedals won't rotate without them.", CustomEditorStyles.WarningStyle());
            }
        }

        #region SETTINGS
        private void DrawPedals()
        {
            if (!isPedalsOpen) return;

            DrawProperty(nameof(BikePedal.Bike));
            DrawProperty(nameof(BikePedal.BackWheel));
            DrawProperty(nameof(BikePedal.PedalRotateSpeed));
            DrawProperty(nameof(BikePedal.RightPedal));
            DrawProperty(nameof(BikePedal.LeftPedal));
            GUILayout.Space(SectionSpace);
        }

        private void DrawIKTargets()
        {
            if (!isIKTargetsOpen) return;

            DrawProperty(nameof(BikePedal.FootUpOrientator));
            DrawProperty(nameof(BikePedal.RightFootTarget));
            DrawProperty(nameof(BikePedal.LeftFootTarget));
            GUILayout.Space(SectionSpace);
        }
        #endregion

        #region UTILITIES
        private void DrawProperty(string propertyName)
        {
            EditorGUILayout.PropertyField(serializedObject.FindProperty(propertyName));
        }

        private static bool LoadTabState(string tabName, bool defaultValue = false)
        {
            return EditorPrefs.GetBool($"{nameof(BikePedalEditor)}.{tabName}", defaultValue);
        }

        private static void SaveTabState(string tabName, bool isOpen)
        {
            EditorPrefs.SetBool($"{nameof(BikePedalEditor)}.{tabName}", isOpen);
        }
        #endregion
    }
}

#endif

#if UNITY_EDITOR

using JUTPS.VehicleSystem;
using JUTPSEditor;
using UnityEditor;
using UnityEngine;

namespace JUTPS.CustomEditors
{
    public abstract class JUWheeledVehicleEditor : Editor
    {
        private const float TabIconSize = 16;
        private const float MetersPerSecondToKmh = 3.6f;

        protected const float SectionSpace = 6;

        private bool isVehicleOpen;
        private bool isEngineOpen;
        private bool isSteeringOpen;
        private bool isArcadeOpen;
        private bool isOverturnOpen;
        private bool isStatesOpen;

        protected abstract string Title { get; }
        protected abstract string OverturnCheckName { get; }

        private JUWheeledVehicle Vehicle => (JUWheeledVehicle)target;

        protected virtual void OnEnable()
        {
            isVehicleOpen = LoadTabState(nameof(isVehicleOpen), true);
            isEngineOpen = LoadTabState(nameof(isEngineOpen));
            isSteeringOpen = LoadTabState(nameof(isSteeringOpen));
            isArcadeOpen = LoadTabState(nameof(isArcadeOpen));
            isOverturnOpen = LoadTabState(nameof(isOverturnOpen));
            isStatesOpen = LoadTabState(nameof(isStatesOpen));
        }

        protected virtual void OnDisable()
        {
            SaveTabState(nameof(isVehicleOpen), isVehicleOpen);
            SaveTabState(nameof(isEngineOpen), isEngineOpen);
            SaveTabState(nameof(isSteeringOpen), isSteeringOpen);
            SaveTabState(nameof(isArcadeOpen), isArcadeOpen);
            SaveTabState(nameof(isOverturnOpen), isOverturnOpen);
            SaveTabState(nameof(isStatesOpen), isStatesOpen);
        }

        protected virtual void OnSceneGUI()
        {
            if (!isEngineOpen) return;

            DrawCenterOfMassHandle();
        }

        public override bool RequiresConstantRepaint()
        {
            return Application.isPlaying && (isStatesOpen || isOverturnOpen);
        }

        public override void OnInspectorGUI()
        {
            using JUInspectorScope inspectorScope = new JUInspectorScope();

            serializedObject.Update();

            GUIStyle tabStyle = CustomEditorStyles.Toolbar();
            CustomEditorUtilities.JUTPSTitle(Title);
            DrawRigidbodyWarning();
            EditorGUIUtility.SetIconSize(new Vector2(TabIconSize, TabIconSize));

            isVehicleOpen = GUILayout.Toggle(isVehicleOpen, JUWizardIcons.Content("SettingsIcon", "Vehicle"), tabStyle);
            DrawVehicle();

            EditorGUI.BeginChangeCheck();
            isEngineOpen = GUILayout.Toggle(isEngineOpen, JUWizardIcons.Content("Rigidbody Icon", "Engine"), tabStyle);

            if (EditorGUI.EndChangeCheck())
            {
                SceneView.RepaintAll();
            }

            DrawEngine();

            isSteeringOpen = GUILayout.Toggle(isSteeringOpen, JUWizardIcons.Content("RotateTool", "Steering And Input Smoothing"), tabStyle);
            DrawSteering();

            isArcadeOpen = GUILayout.Toggle(isArcadeOpen, JUWizardIcons.Content("Transform Icon", "Arcade"), tabStyle);
            DrawArcade();

            isOverturnOpen = GUILayout.Toggle(isOverturnOpen, JUWizardIcons.Content("BoxCollider Icon", "Overturn"), tabStyle);
            DrawOverturn();

            DrawControllerTabs(tabStyle);

            if (Application.isPlaying)
            {
                isStatesOpen = GUILayout.Toggle(isStatesOpen, JUWizardIcons.Content("PlayButton", "States"), tabStyle);
                DrawStates();
            }

            EditorGUIUtility.SetIconSize(Vector2.zero);
            serializedObject.ApplyModifiedProperties();
        }

        protected abstract void DrawControllerTabs(GUIStyle tabStyle);

        #region SETTINGS
        private void DrawRigidbodyWarning()
        {
            if (Vehicle.GetComponent<Rigidbody>() != null) return;

            DrawWarning("There is no Rigidbody on this object, the vehicle will not move.");
        }

        private void DrawVehicle()
        {
            if (!isVehicleOpen) return;

            DrawProperty(nameof(JUWheeledVehicle.IsOn));
            DrawProperty(nameof(JUWheeledVehicle.ControlsEnabled));
            DrawProperty(nameof(JUWheeledVehicle.UsePlayerInputs));
            DrawProperty(nameof(JUWheeledVehicle.PlayerInputs));
            GUILayout.Space(SectionSpace);
        }

        private void DrawEngine()
        {
            if (!isEngineOpen) return;

            DrawChildren(serializedObject.FindProperty(nameof(JUWheeledVehicle.Engine)));
            GUILayout.Space(SectionSpace);
        }

        private void DrawSteering()
        {
            if (!isSteeringOpen) return;

            JUWizardStyles.DrawSectionHeader("Steering");
            GUIContent steerVsSpeedLabel = new GUIContent("Steer Vs Speed", "Time is the speed in m/s and value is the steer multiplier, from 0 to 1.");
            EditorGUILayout.PropertyField(serializedObject.FindProperty(nameof(JUWheeledVehicle.SteerVsSpeed)), steerVsSpeedLabel);

            JUWizardStyles.DrawSectionHeader("Input Smoothing");
            DrawChildren(serializedObject.FindProperty(nameof(JUWheeledVehicle.DrivePadSmooth)));
            GUILayout.Space(SectionSpace);
        }

        private void DrawArcade()
        {
            if (!isArcadeOpen) return;

            DrawProperty(nameof(JUWheeledVehicle.RotateToUpInAirSpeed));
            GUILayout.Space(SectionSpace);
        }

        private void DrawOverturn()
        {
            if (!isOverturnOpen) return;

            SerializedProperty overturnCheck = serializedObject.FindProperty(OverturnCheckName);

            DrawChild(overturnCheck, nameof(JUVehicle.VehicleOverturnCheck.CheckboxPosition));
            DrawChild(overturnCheck, nameof(JUVehicle.VehicleOverturnCheck.CheckboxScale));
            DrawChild(overturnCheck, nameof(JUVehicle.VehicleOverturnCheck.CheckboxLayerMask));

            SerializedProperty enableAntiOverturn = DrawChild(overturnCheck, nameof(JUVehicle.VehicleOverturnCheck.EnableAntiOverturn));

            EditorGUI.BeginDisabledGroup(!enableAntiOverturn.boolValue);
            DrawChild(overturnCheck, nameof(JUVehicle.VehicleOverturnCheck.AntiOverturnSpeed));
            EditorGUI.EndDisabledGroup();

            EditorGUI.BeginDisabledGroup(true);
            DrawChild(overturnCheck, nameof(JUVehicle.VehicleOverturnCheck.IsOverturned));
            EditorGUI.EndDisabledGroup();

            GUILayout.Space(SectionSpace);
        }
        #endregion

        #region STATES
        private void DrawStates()
        {
            if (!isStatesOpen) return;

            EditorGUI.BeginDisabledGroup(true);
            EditorGUILayout.FloatField("Speed (km/h)", Vehicle.ForwardSpeed * MetersPerSecondToKmh);
            EditorGUILayout.Toggle("Is Grounded", Vehicle.IsGrounded);
            EditorGUILayout.FloatField("Final Horizontal", Vehicle.FinalHorizontal);
            EditorGUILayout.FloatField("Final Vertical", Vehicle.FinalVertical);
            EditorGUILayout.FloatField("Final Brake", Vehicle.FinalBrake);
            EditorGUILayout.FloatField("Current Steer Vs Speed", Vehicle.CurrentSteerVsSpeed);
            EditorGUI.EndDisabledGroup();

            GUILayout.Space(SectionSpace);
        }
        #endregion

        #region SCENE VIEW
        private void DrawCenterOfMassHandle()
        {
            serializedObject.Update();

            Transform vehicleTransform = Vehicle.transform;
            SerializedProperty centerOfMass = serializedObject.FindProperty(nameof(JUWheeledVehicle.Engine)).FindPropertyRelative(nameof(JUWheeledVehicle.EngineSettings.CenterOfMass));

            // The Rigidbody center of mass ignores the transform scale.
            Vector3 handlePosition = vehicleTransform.position + vehicleTransform.rotation * centerOfMass.vector3Value;

            EditorGUI.BeginChangeCheck();
            handlePosition = Handles.PositionHandle(handlePosition, vehicleTransform.rotation);

            if (EditorGUI.EndChangeCheck())
            {
                centerOfMass.vector3Value = Quaternion.Inverse(vehicleTransform.rotation) * (handlePosition - vehicleTransform.position);
                serializedObject.ApplyModifiedProperties();
            }
        }
        #endregion

        #region UTILITIES
        protected SerializedProperty DrawProperty(string propertyName)
        {
            SerializedProperty property = serializedObject.FindProperty(propertyName);
            EditorGUILayout.PropertyField(property);

            return property;
        }

        protected SerializedProperty DrawChild(SerializedProperty parent, string childName)
        {
            SerializedProperty child = parent.FindPropertyRelative(childName);
            EditorGUILayout.PropertyField(child);

            return child;
        }

        protected void DrawChildren(SerializedProperty parent)
        {
            SerializedProperty child = parent.Copy();
            SerializedProperty endProperty = parent.GetEndProperty();
            bool enterChildren = true;

            while (child.NextVisible(enterChildren) && !SerializedProperty.EqualContents(child, endProperty))
            {
                EditorGUILayout.PropertyField(child, true);
                enterChildren = false;
            }
        }

        protected void DrawWarning(string message)
        {
            GUILayout.Label(message, CustomEditorStyles.WarningStyle());
        }

        protected void DrawWheelWarnings(string wheelName, SerializedProperty wheelCollider, SerializedProperty wheelMesh)
        {
            if (wheelCollider.objectReferenceValue == null)
            {
                DrawWarning($"{wheelName} has no Wheel Collider.");
            }

            if (wheelMesh.objectReferenceValue == null)
            {
                DrawWarning($"{wheelName} has no mesh.");
            }
        }

        protected bool LoadTabState(string tabName, bool defaultValue = false)
        {
            return EditorPrefs.GetBool($"{GetType().Name}.{tabName}", defaultValue);
        }

        protected void SaveTabState(string tabName, bool isOpen)
        {
            EditorPrefs.SetBool($"{GetType().Name}.{tabName}", isOpen);
        }
        #endregion
    }
}

#endif

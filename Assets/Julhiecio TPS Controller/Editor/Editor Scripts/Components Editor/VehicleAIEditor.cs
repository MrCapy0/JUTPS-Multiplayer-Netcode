#if UNITY_EDITOR

using JUTPS.AI;
using JUTPS.VehicleSystem;
using JUTPSEditor;
using UnityEditor;
using UnityEngine;

namespace JUTPS.CustomEditors
{
    [CustomEditor(typeof(VehicleAI))]
    public class VehicleAIEditor : Editor
    {
        private const float TabIconSize = 16;
        private const float SectionSpace = 6;

        private bool isDestinationOpen;
        private bool isPathFollowingOpen;
        private bool isFrontCheckOpen;
        private bool isEventsOpen;
        private bool isStatesOpen;

        private VehicleAI Vehicle => (VehicleAI)target;

        private void OnEnable()
        {
            isDestinationOpen = LoadTabState(nameof(isDestinationOpen), true);
            isPathFollowingOpen = LoadTabState(nameof(isPathFollowingOpen));
            isFrontCheckOpen = LoadTabState(nameof(isFrontCheckOpen));
            isEventsOpen = LoadTabState(nameof(isEventsOpen));
            isStatesOpen = LoadTabState(nameof(isStatesOpen));
        }

        private void OnDisable()
        {
            SaveTabState(nameof(isDestinationOpen), isDestinationOpen);
            SaveTabState(nameof(isPathFollowingOpen), isPathFollowingOpen);
            SaveTabState(nameof(isFrontCheckOpen), isFrontCheckOpen);
            SaveTabState(nameof(isEventsOpen), isEventsOpen);
            SaveTabState(nameof(isStatesOpen), isStatesOpen);
        }

        public override bool RequiresConstantRepaint()
        {
            return Application.isPlaying && (isStatesOpen || isFrontCheckOpen);
        }

        public override void OnInspectorGUI()
        {
            using JUInspectorScope inspectorScope = new JUInspectorScope();

            serializedObject.Update();

            GUIStyle tabStyle = CustomEditorStyles.Toolbar();
            CustomEditorUtilities.JUTPSTitle("Vehicle AI");
            EditorGUIUtility.SetIconSize(new Vector2(TabIconSize, TabIconSize));

            if (Vehicle.GetComponent<JUWheeledVehicle>() == null)
            {
                GUILayout.Label("There is no JU Wheeled Vehicle on this object.", CustomEditorStyles.WarningStyle());
            }

            isDestinationOpen = GUILayout.Toggle(isDestinationOpen, JUWizardIcons.Content("NavMeshAgent Icon", "Destination"), tabStyle);
            DrawDestination();

            isPathFollowingOpen = GUILayout.Toggle(isPathFollowingOpen, JUWizardIcons.Content("SettingsIcon", "Path Following"), tabStyle);
            DrawPathFollowing();

            isFrontCheckOpen = GUILayout.Toggle(isFrontCheckOpen, JUWizardIcons.Content("Transform Icon", "Front Check"), tabStyle);
            DrawFrontCheck();

            isEventsOpen = GUILayout.Toggle(isEventsOpen, JUWizardIcons.Content("EventSystem Icon", "Events"), tabStyle);
            DrawEvents();

            if (Application.isPlaying)
            {
                isStatesOpen = GUILayout.Toggle(isStatesOpen, JUWizardIcons.Content("PlayButton", "States"), tabStyle);
                DrawStates();
            }

            EditorGUIUtility.SetIconSize(Vector2.zero);
            serializedObject.ApplyModifiedProperties();
        }

        private void OnSceneGUI()
        {
            DestinationHandle();
        }

        #region SETTINGS
        private void DrawDestination()
        {
            if (!isDestinationOpen) return;

            SerializedProperty enablePathfinding = DrawProperty(nameof(VehicleAI.EnablePathfinding));

            if (enablePathfinding.boolValue)
            {
                DrawProperty(nameof(VehicleAI.RecalculatePathRefreshRate));
                DrawProperty(nameof(VehicleAI.Destination));
            }
            else
            {
                SerializedProperty waypointPath = DrawProperty(nameof(VehicleAI.WaypointPath));

                if (waypointPath.objectReferenceValue == null)
                {
                    GUILayout.Label("Waypoint Path is missing, the vehicle has no path to follow.", CustomEditorStyles.WarningStyle());
                }
            }

            GUILayout.Space(SectionSpace);
        }

        private void DrawPathFollowing()
        {
            if (!isPathFollowingOpen) return;

            DrawProperty(nameof(VehicleAI.DistanceToContinuePath));
            DrawProperty(nameof(VehicleAI.VehicleDesacelerationIntensity));
            DrawProperty(nameof(VehicleAI.CheckNearestPointOnPath));
            DrawProperty(nameof(VehicleAI.OnEndPath));
            GUILayout.Space(SectionSpace);
        }

        private void DrawFrontCheck()
        {
            if (!isFrontCheckOpen) return;

            SerializedProperty frontCheck = serializedObject.FindProperty(nameof(VehicleAI.FrontCheck));

            EditorGUILayout.PropertyField(frontCheck.FindPropertyRelative(nameof(JUVehicle.VehicleRaycastCheck.OriginPosition)));
            EditorGUILayout.PropertyField(frontCheck.FindPropertyRelative(nameof(JUVehicle.VehicleRaycastCheck.RayMaxDistance)));
            EditorGUILayout.PropertyField(frontCheck.FindPropertyRelative(nameof(JUVehicle.VehicleRaycastCheck.RayLayerMask)));

            EditorGUI.BeginDisabledGroup(true);
            EditorGUILayout.PropertyField(frontCheck.FindPropertyRelative(nameof(JUVehicle.VehicleRaycastCheck.IsCollided)));
            EditorGUI.EndDisabledGroup();

            GUILayout.Space(SectionSpace);
        }

        private void DrawEvents()
        {
            if (!isEventsOpen) return;

            DrawProperty(nameof(VehicleAI.OnStartPath));
            DrawProperty(nameof(VehicleAI.OnFollowing));
            DrawProperty(nameof(VehicleAI.OnEnded));
            GUILayout.Space(SectionSpace);
        }
        #endregion

        #region STATES
        private void DrawStates()
        {
            if (!isStatesOpen) return;

            EditorGUI.BeginDisabledGroup(true);
            EditorGUILayout.IntField("Current Waypoint", Vehicle.CurrentWayPointToFollow);
            EditorGUILayout.IntField("Path Points", Vehicle.PathToDestination != null ? Vehicle.PathToDestination.Length : 0);
            EditorGUILayout.ObjectField("Front Check Hit", Vehicle.FrontCheck.raycastHit.collider, typeof(Collider), true);
            EditorGUI.EndDisabledGroup();

            GUILayout.Space(SectionSpace);
        }
        #endregion

        #region SCENE HANDLES
        private void DestinationHandle()
        {
            if (!Vehicle.EnablePathfinding) return;

            EditorGUI.BeginChangeCheck();
            Vector3 destination = Handles.PositionHandle(Vehicle.Destination, Quaternion.identity);

            if (EditorGUI.EndChangeCheck())
            {
                serializedObject.Update();
                serializedObject.FindProperty(nameof(VehicleAI.Destination)).vector3Value = destination;
                serializedObject.ApplyModifiedProperties();
            }
        }
        #endregion

        #region UTILITIES
        private SerializedProperty DrawProperty(string propertyName)
        {
            SerializedProperty property = serializedObject.FindProperty(propertyName);
            EditorGUILayout.PropertyField(property);

            return property;
        }

        private static bool LoadTabState(string tabName, bool defaultValue = false)
        {
            return EditorPrefs.GetBool($"{nameof(VehicleAIEditor)}.{tabName}", defaultValue);
        }

        private static void SaveTabState(string tabName, bool isOpen)
        {
            EditorPrefs.SetBool($"{nameof(VehicleAIEditor)}.{tabName}", isOpen);
        }
        #endregion
    }
}

#endif

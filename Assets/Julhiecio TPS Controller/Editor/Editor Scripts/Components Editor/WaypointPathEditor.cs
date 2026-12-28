#if UNITY_EDITOR

using System.Collections.Generic;
using JUTPS.AI;
using JUTPSEditor;
using UnityEditor;
using UnityEditorInternal;
using UnityEngine;

namespace JUTPS.CustomEditors
{
    [CustomEditor(typeof(WaypointPath))]
    public class WaypointPathEditor : Editor
    {
        private const float TabIconSize = 16;
        private const float SectionSpace = 6;
        private const float WaypointNumberWidth = 30;
        private const float DefaultWaypointDistance = 2;
        private const float GroundCheckHeight = 1;
        private const float WaypointButtonSize = 0.12f;
        private const float WaypointLabelHeight = 0.4f;

        private bool isWaypointsOpen;
        private bool isSettingsOpen;
        private bool isGizmoOpen;

        private List<Transform> waypoints = new List<Transform>();
        private ReorderableList waypointList;
        private int selectedIndex = -1;
        private int listedWaypointCount;

        private WaypointPath Path => (WaypointPath)target;
        private bool HasSelectedWaypoint => selectedIndex >= 0 && selectedIndex < waypoints.Count;
        private bool CanEditWaypoints => target != null && !Application.isPlaying && !EditorUtility.IsPersistent(target);

        private void OnEnable()
        {
            isWaypointsOpen = LoadTabState(nameof(isWaypointsOpen), true);
            isSettingsOpen = LoadTabState(nameof(isSettingsOpen));
            isGizmoOpen = LoadTabState(nameof(isGizmoOpen));

            CreateWaypointList();
            RebuildPath();

            Undo.undoRedoPerformed += OnUndoRedo;
        }

        private void OnDisable()
        {
            SaveTabState(nameof(isWaypointsOpen), isWaypointsOpen);
            SaveTabState(nameof(isSettingsOpen), isSettingsOpen);
            SaveTabState(nameof(isGizmoOpen), isGizmoOpen);

            Undo.undoRedoPerformed -= OnUndoRedo;
            Tools.hidden = false;
        }

        public override void OnInspectorGUI()
        {
            using JUInspectorScope inspectorScope = new JUInspectorScope();

            serializedObject.Update();

            GUIStyle tabStyle = CustomEditorStyles.Toolbar();
            CustomEditorUtilities.JUTPSTitle("Waypoint Path");
            EditorGUIUtility.SetIconSize(new Vector2(TabIconSize, TabIconSize));

            isWaypointsOpen = GUILayout.Toggle(isWaypointsOpen, JUWizardIcons.Content("Transform Icon", "Waypoints"), tabStyle);
            DrawWaypoints();

            isSettingsOpen = GUILayout.Toggle(isSettingsOpen, JUWizardIcons.Content("SettingsIcon", "Settings"), tabStyle);
            DrawSettings();

            isGizmoOpen = GUILayout.Toggle(isGizmoOpen, JUWizardIcons.Content("ViewToolOrbit", "Gizmo"), tabStyle);
            DrawGizmo();

            EditorGUIUtility.SetIconSize(Vector2.zero);
            serializedObject.ApplyModifiedProperties();
        }

        private void OnSceneGUI()
        {
            UpdateWaypoints();
            Tools.hidden = CanEditWaypoints && HasSelectedWaypoint;

            DrawWaypointLabels();

            if (!CanEditWaypoints) return;

            DrawWaypointButtons();
            DrawWaypointHandle();
        }

        #region WAYPOINTS
        private void DrawWaypoints()
        {
            if (!isWaypointsOpen) return;

            UpdateWaypoints();

            if (listedWaypointCount != waypoints.Count)
            {
                CreateWaypointList();
            }

            DrawPathInfo();

            EditorGUI.BeginDisabledGroup(!CanEditWaypoints);
            waypointList.DoLayoutList();
            DrawWaypointListButtons();
            EditorGUI.EndDisabledGroup();

            if (EditorUtility.IsPersistent(target))
            {
                JUWizardStyles.DrawNotice("Open the prefab to edit the waypoints.", MessageType.Info);
            }

            GUILayout.Space(SectionSpace);
        }

        private void DrawPathInfo()
        {
            Vector3[] positions = GetPathPositions();

            EditorGUILayout.LabelField("Points", positions.Length.ToString());
            EditorGUILayout.LabelField("Total Length", $"{GetPathLength(positions):0.00} m");
        }

        private void DrawWaypointListButtons()
        {
            EditorGUILayout.BeginHorizontal();

            if (GUILayout.Button("Add"))
            {
                AddWaypoint();
            }

            EditorGUI.BeginDisabledGroup(!HasSelectedWaypoint);

            if (GUILayout.Button("Insert"))
            {
                InsertWaypoint();
            }

            EditorGUI.BeginDisabledGroup(waypoints.Count <= 1);

            if (GUILayout.Button("Remove"))
            {
                RemoveWaypoint();
            }

            EditorGUI.EndDisabledGroup();

            if (GUILayout.Button("Deselect"))
            {
                SelectWaypoint(-1);
            }

            EditorGUI.EndDisabledGroup();
            EditorGUILayout.EndHorizontal();

            EditorGUILayout.BeginHorizontal();

            if (GUILayout.Button("Reverse"))
            {
                ReverseWaypoints();
            }

            if (GUILayout.Button(HasSelectedWaypoint ? "Snap Selected To Ground" : "Snap All To Ground"))
            {
                SnapToGround();
            }

            EditorGUILayout.EndHorizontal();
        }

        private void CreateWaypointList()
        {
            waypointList = new ReorderableList(waypoints, typeof(Transform), true, false, false, false);
            waypointList.drawElementCallback = DrawWaypointElement;
            waypointList.onSelectCallback = list => SelectWaypoint(list.index);
            waypointList.onReorderCallbackWithDetails = (list, oldIndex, newIndex) => MoveWaypointInList(newIndex);
            waypointList.index = selectedIndex;
            listedWaypointCount = waypoints.Count;
        }

        private void DrawWaypointElement(Rect rect, int index, bool isActive, bool isFocused)
        {
            Rect numberRect = new Rect(rect.x, rect.y, WaypointNumberWidth, rect.height);
            Rect nameRect = new Rect(numberRect.xMax, rect.y, rect.width - WaypointNumberWidth, rect.height);

            GUI.Label(numberRect, (index + 1).ToString());
            GUI.Label(nameRect, waypoints[index].name);
        }
        #endregion

        #region SETTINGS
        private void DrawSettings()
        {
            if (!isSettingsOpen) return;

            DrawProperty(nameof(WaypointPath.ClearWaypointsAfterGettingPathPositions));
            DrawProperty(nameof(WaypointPath.ReverseOnStart));
            GUILayout.Space(SectionSpace);
        }

        private void DrawGizmo()
        {
            if (!isGizmoOpen) return;

            SerializedProperty drawPath = DrawProperty(nameof(WaypointPath.DrawPath));

            EditorGUI.BeginDisabledGroup(!drawPath.boolValue);
            DrawProperty(nameof(WaypointPath.LineColor));
            DrawProperty(nameof(WaypointPath.CornerColor));
            EditorGUI.EndDisabledGroup();
            GUILayout.Space(SectionSpace);
        }
        #endregion

        #region WAYPOINT EDITING
        private void AddWaypoint()
        {
            CreateWaypoint(waypoints.Count, GetNextWaypointPosition(), "Add Waypoint");
        }

        private void InsertWaypoint()
        {
            Vector3 position = GetNextWaypointPosition();

            if (selectedIndex < waypoints.Count - 1)
            {
                position = Vector3.Lerp(waypoints[selectedIndex].position, waypoints[selectedIndex + 1].position, 0.5f);
            }

            CreateWaypoint(selectedIndex + 1, position, "Insert Waypoint");
        }

        private void CreateWaypoint(int index, Vector3 position, string undoName)
        {
            GameObject waypoint = new GameObject(GameObjectUtility.GetUniqueNameForSibling(Path.transform, "Waypoint"));
            GameObjectUtility.SetParentAndAlign(waypoint, Path.gameObject);
            waypoint.transform.position = position;
            Undo.RegisterCreatedObjectUndo(waypoint, undoName);

            waypoints.Insert(index, waypoint.transform);
            ApplyWaypointOrder(undoName);
            SelectWaypoint(index);
        }

        private void RemoveWaypoint()
        {
            const string undoName = "Remove Waypoint";

            Undo.DestroyObjectImmediate(waypoints[selectedIndex].gameObject);
            RefreshPath(undoName);
            Undo.SetCurrentGroupName(undoName);
            SelectWaypoint(Mathf.Min(selectedIndex, waypoints.Count - 1));
        }

        private void ReverseWaypoints()
        {
            waypoints.Reverse();
            ApplyWaypointOrder("Reverse Waypoints");

            if (HasSelectedWaypoint)
            {
                SelectWaypoint(waypoints.Count - 1 - selectedIndex);
            }
        }

        private void MoveWaypointInList(int newIndex)
        {
            ApplyWaypointOrder("Reorder Waypoints");
            SelectWaypoint(newIndex);
        }

        private void SnapToGround()
        {
            const string undoName = "Snap Waypoints To Ground";

            List<Transform> waypointsToSnap = HasSelectedWaypoint ? new List<Transform> { waypoints[selectedIndex] } : waypoints;
            PhysicsScene physicsScene = Path.gameObject.scene.GetPhysicsScene();

            Physics.SyncTransforms();
            Undo.RecordObjects(waypointsToSnap.ToArray(), undoName);

            foreach (Transform waypoint in waypointsToSnap)
            {
                Vector3 origin = waypoint.position + Vector3.up * GroundCheckHeight;
                if (!physicsScene.Raycast(origin, Vector3.down, out RaycastHit hit, Mathf.Infinity, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) continue;

                waypoint.position = hit.point;
                PrefabUtility.RecordPrefabInstancePropertyModifications(waypoint);
            }

            RefreshPath(undoName);
        }

        private void ApplyWaypointOrder(string undoName)
        {
            List<Transform> children = WaypointUtilities.GetAllWaypointsChilds(Path.transform);

            // Unity does not allow reordering the children that come from a prefab, so the points swap places instead.
            if (children.Exists(IsPrefabChild))
            {
                SwapWaypointPlaces(children, undoName);
            }
            else
            {
                for (int i = 0; i < waypoints.Count; i++)
                {
                    Undo.SetSiblingIndex(waypoints[i], i, undoName);
                }
            }

            RefreshPath(undoName);
            Undo.SetCurrentGroupName(undoName);
        }

        private void SwapWaypointPlaces(List<Transform> children, string undoName)
        {
            List<Vector3> positions = waypoints.ConvertAll(waypoint => waypoint.localPosition);
            List<Quaternion> rotations = waypoints.ConvertAll(waypoint => waypoint.localRotation);

            Undo.RecordObjects(children.ToArray(), undoName);

            for (int i = 0; i < children.Count; i++)
            {
                children[i].localPosition = positions[i];
                children[i].localRotation = rotations[i];
                PrefabUtility.RecordPrefabInstancePropertyModifications(children[i]);
            }
        }

        private void SelectWaypoint(int index)
        {
            selectedIndex = index;
            waypointList.index = index;

            Repaint();
            SceneView.RepaintAll();
        }
        #endregion

        #region SCENE
        private void DrawWaypointLabels()
        {
            Vector3[] positions = GetPathPositions();

            for (int i = 0; i < positions.Length; i++)
            {
                Vector3 labelPosition = positions[i] + Vector3.up * HandleUtility.GetHandleSize(positions[i]) * WaypointLabelHeight;
                Handles.Label(labelPosition, (i + 1).ToString(), EditorStyles.whiteBoldLabel);
            }
        }

        private void DrawWaypointButtons()
        {
            using (new Handles.DrawingScope(Path.CornerColor))
            {
                for (int i = 0; i < waypoints.Count; i++)
                {
                    if (i == selectedIndex) continue;

                    Vector3 position = waypoints[i].position;
                    float buttonSize = HandleUtility.GetHandleSize(position) * WaypointButtonSize;

                    if (Handles.Button(position, Quaternion.identity, buttonSize, buttonSize, Handles.SphereHandleCap))
                    {
                        SelectWaypoint(i);
                    }
                }
            }
        }

        private void DrawWaypointHandle()
        {
            if (!HasSelectedWaypoint) return;

            Transform waypoint = waypoints[selectedIndex];
            Quaternion handleRotation = Tools.pivotRotation == PivotRotation.Local ? waypoint.rotation : Quaternion.identity;

            EditorGUI.BeginChangeCheck();
            Vector3 position = Handles.PositionHandle(waypoint.position, handleRotation);

            if (EditorGUI.EndChangeCheck())
            {
                const string undoName = "Move Waypoint";

                Undo.RecordObject(waypoint, undoName);
                waypoint.position = position;
                PrefabUtility.RecordPrefabInstancePropertyModifications(waypoint);
                RefreshPath(undoName);
            }
        }
        #endregion

        #region PATH
        private void OnUndoRedo()
        {
            RebuildPath();
            Repaint();
        }

        private void RefreshPath(string undoName)
        {
            Undo.RecordObject(Path, undoName);
            RebuildPath();
            PrefabUtility.RecordPrefabInstancePropertyModifications(Path);
        }

        private void RebuildPath()
        {
            if (!CanEditWaypoints) return;

            UpdateWaypoints();
            if (waypoints.Count == 0) return;

            Path.RefreshWaypoints();
        }

        private void UpdateWaypoints()
        {
            waypoints.Clear();
            waypoints.AddRange(WaypointUtilities.GetAllWaypointsChilds(Path.transform));
        }

        private Vector3[] GetPathPositions()
        {
            if (Application.isPlaying && Path.WaypointPathPositions != null) return Path.WaypointPathPositions;

            return WaypointUtilities.GetWaypointsPositions(Path.transform);
        }

        private static float GetPathLength(Vector3[] positions)
        {
            float pathLength = 0;

            for (int i = 1; i < positions.Length; i++)
            {
                pathLength += Vector3.Distance(positions[i - 1], positions[i]);
            }

            return pathLength;
        }

        private Vector3 GetNextWaypointPosition()
        {
            if (waypoints.Count == 0) return Path.transform.position;

            Vector3 lastPosition = waypoints[waypoints.Count - 1].position;
            Vector3 nextOffset = Path.transform.forward * DefaultWaypointDistance;

            if (waypoints.Count > 1 && waypoints[waypoints.Count - 2].position != lastPosition)
            {
                nextOffset = lastPosition - waypoints[waypoints.Count - 2].position;
            }

            return lastPosition + nextOffset;
        }

        private static bool IsPrefabChild(Transform waypoint)
        {
            return PrefabUtility.IsPartOfPrefabInstance(waypoint) && !PrefabUtility.IsOutermostPrefabInstanceRoot(waypoint.gameObject);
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
            return EditorPrefs.GetBool($"{nameof(WaypointPathEditor)}.{tabName}", defaultValue);
        }

        private static void SaveTabState(string tabName, bool isOpen)
        {
            EditorPrefs.SetBool($"{nameof(WaypointPathEditor)}.{tabName}", isOpen);
        }
        #endregion
    }
}

#endif

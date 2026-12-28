
using System.Collections.Generic;
using UnityEngine;

#if UNITY_EDITOR
using UnityEditor;
using JUTPSEditor;
using JUTPS.CustomEditors;
#endif

namespace JUTPS.Utilities
{
    [ExecuteAlways]
    [DisallowMultipleComponent]
    [AddComponentMenu("JU TPS/Utilities/JU Bone Pose Editor")]
    public class JUBonePoseEditor : MonoBehaviour
    {
        [Header("Bone Selection")]
        public Transform SelectedBone;

        [Header("Editing")]
        public bool EditPosition = true;
        public bool EditRotation = true;

        public bool ShowBoneNames;
        public bool ShowBoneLines;
        public float BonePointSize = 0.025f;
        public float BoneLineWidth = 2f;
        public Color PointColor = new Color(0.2f, 0.8f, 1f, 1f);
        public Color BoneColor = new Color(0.2f, 0.8f, 1f, 1f);
        public Color SelectedBoneColor = new Color(1f, 0.65f, 0.1f, 1f);

        public void SelectBone(Transform bone)
        {
            SelectedBone = bone;
        }

        public void ClearSelection()
        {
            SelectedBone = null;
        }
    }

#if UNITY_EDITOR

    [CustomEditor(typeof(JUBonePoseEditor))]
    public class JUBonePoseEditorInspector : Editor
    {
        private JUBonePoseEditor BoneEditor;

        private readonly HashSet<Transform> Bones = new HashSet<Transform>();
        private readonly List<Transform> BoneList = new List<Transform>();

        private bool EditingTab = true;
        private bool DisplaySettingsTab;

        private void OnEnable()
        {
            BoneEditor = (JUBonePoseEditor)target;
        }

        public override void OnInspectorGUI()
        {
            using JUInspectorScope inspectorScope = new JUInspectorScope();

            serializedObject.Update();

            try
            {
                BoneEditor = (JUBonePoseEditor)target;

                if (BoneEditor != null)
                {
                    JUTPSEditor.CustomEditorUtilities.JUTPSTitle("Bone Pose Editor");

                    EditorGUIUtility.SetIconSize(new Vector2(16, 16));

                    if (!ValidateArmature()) return;

                    EditingTab = GUILayout.Toggle(EditingTab,CustomEditorUtilities.Icon("d_TransformTool", "Bone Editing"),CustomEditorStyles.Toolbar());

                    if (EditingTab)
                    {
                        EditingTabVariables();
                    }

                    DisplaySettingsTab = GUILayout.Toggle(DisplaySettingsTab,CustomEditorUtilities.Icon("SettingsIcon", "Display Settings"),CustomEditorStyles.Toolbar());

                    if (DisplaySettingsTab)
                    {
                        DisplaySettingsVariables();
                    }
                }
            }
            finally
            {
                EditorGUIUtility.SetIconSize(Vector2.zero);
            }

            serializedObject.ApplyModifiedProperties();
        }

        private void EditingTabVariables()
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                DrawEditingToggle("Edit Position", "d_MoveTool", "EditPosition");
                DrawEditingToggle("Edit Rotation", "d_RotateTool", "EditRotation");
            }

            EditorGUILayout.Space(8);

            EditorGUILayout.LabelField("Bone Selection", EditorStyles.boldLabel);

            if (BoneEditor.SelectedBone != null)
            {
                EditorGUILayout.ObjectField("Selected Bone", BoneEditor.SelectedBone, typeof(Transform), true);
            }
            else
            {
                EditorGUILayout.HelpBox("Select a bone point in the Scene View to edit its transform.", MessageType.Info);
            }

            EditorGUILayout.Space(8);

            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button(CustomEditorUtilities.Icon("d_Refresh", "Refresh Bones"), GUILayout.Height(25)))
                {
                    CollectBones();
                    SceneView.RepaintAll();
                }

                if (GUILayout.Button(CustomEditorUtilities.Icon("d_TreeEditor.Trash", "Clear Selection"), GUILayout.Height(25)))
                {
                    Undo.RecordObject(BoneEditor, "Clear Bone Selection");

                    BoneEditor.ClearSelection();

                    EditorUtility.SetDirty(BoneEditor);
                    SceneView.RepaintAll();
                }
            }
        }

        private void DisplaySettingsVariables()
        {
            EditorGUILayout.PropertyField(serializedObject.FindProperty("ShowBoneNames"), new GUIContent("Show Bone Names"));
            EditorGUILayout.PropertyField(serializedObject.FindProperty("ShowBoneLines"), new GUIContent("Show Bone Lines"));

            SerializedProperty bonePointSize = serializedObject.FindProperty("BonePointSize");
            SerializedProperty boneLineWidth = serializedObject.FindProperty("BoneLineWidth");

            EditorGUILayout.Slider(bonePointSize, 0.005f, 0.3f, new GUIContent("Bone Point Size"));
            EditorGUILayout.Slider(boneLineWidth, 0.1f, 70f, new GUIContent("Bone Line Width"));

            EditorGUILayout.Space(8);

            EditorGUILayout.PropertyField(serializedObject.FindProperty("PointColor"), new GUIContent("Point Color"));
            EditorGUILayout.PropertyField(serializedObject.FindProperty("BoneColor"), new GUIContent("Bone Color"));
            EditorGUILayout.PropertyField(serializedObject.FindProperty("SelectedBoneColor"), new GUIContent("Selected Bone Color"));

            EditorGUILayout.Space(8);

            if (GUILayout.Button("Reset Display Settings"))
            {
                Undo.RecordObject(BoneEditor, "Reset Display Settings");

                BoneEditor.ShowBoneNames = false;
                BoneEditor.ShowBoneLines = true;
                BoneEditor.BonePointSize = 0.025f;
                BoneEditor.BoneLineWidth = 2f;
                BoneEditor.PointColor = Color.white;
                BoneEditor.BoneColor = new Color(0.2f, 0.8f, 1f, 1f);
                BoneEditor.SelectedBoneColor = new Color(1f, 0.65f, 0.1f, 1f);

                EditorUtility.SetDirty(BoneEditor);
            }
        }

        private void DrawEditingToggle(string label, string iconName, string propertyName)
        {
            SerializedProperty property = serializedObject.FindProperty(propertyName);

            if (property == null)
                return;

            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                property.boolValue = GUILayout.Toggle(property.boolValue,
                    CustomEditorUtilities.Icon(iconName, label),
                    GUILayout.Height(22)
                );
            }
        }

        private bool ValidateArmature()
        {
            SkinnedMeshRenderer[] renderers = BoneEditor.GetComponentsInChildren<SkinnedMeshRenderer>(true);

            foreach (SkinnedMeshRenderer renderer in renderers)
            {
                if (renderer != null && renderer.rootBone != null) return true;
            }

            EditorGUILayout.HelpBox("No armature/rig could be found. Make sure the character has a Skinned Mesh Renderer with a valid Root Bone.", MessageType.Warning);
            return false;
        }

        private void OnSceneGUI()
        {
            if (BoneEditor == null ||
                BoneEditor.gameObject != Selection.activeGameObject)
            {
                return;
            }

            CollectBones();

            DrawBones();
            DrawSelectedBoneHandles();
        }

        private void CollectBones()
        {
            Bones.Clear();
            BoneList.Clear();

            SkinnedMeshRenderer[] renderers =
                BoneEditor.GetComponentsInChildren<SkinnedMeshRenderer>(true);

            foreach (SkinnedMeshRenderer renderer in renderers)
            {
                if (renderer == null || renderer.rootBone == null)
                    continue;

                Transform[] hierarchy =
                    renderer.rootBone.GetComponentsInChildren<Transform>(true);

                foreach (Transform bone in hierarchy)
                {
                    if (bone != null && Bones.Add(bone))
                    {
                        BoneList.Add(bone);
                    }
                }
            }

            if (BoneEditor.SelectedBone != null &&
                !Bones.Contains(BoneEditor.SelectedBone))
            {
                BoneEditor.ClearSelection();
            }
        }

        private void DrawBones()
        {
            foreach (Transform bone in BoneList)
            {
                if (bone == null) continue;

                bool selected = bone == BoneEditor.SelectedBone;

                // Draw Lines
                Color color = selected ? BoneEditor.SelectedBoneColor : BoneEditor.BoneColor;
                Handles.color = color;

                if (BoneEditor.ShowBoneLines) DrawBone(bone, color);

                float size = GetHandleSize(bone.position);

                // Draw Names
                if (BoneEditor.ShowBoneNames)
                {
                    Handles.Label(bone.position + Vector3.up * size, bone.name);
                }

                // Draw Points
                Handles.color = selected ? BoneEditor.SelectedBoneColor : BoneEditor.PointColor;

                if (Handles.Button(bone.position, Quaternion.identity, size, size, Handles.DotHandleCap))
                {
                    SelectBone(bone);
                }
            }
        }

        private void DrawBone(Transform bone, Color color)
        {
            if (bone == null)
                return;

            Handles.color = color;

            for (int i = 0; i < bone.childCount; i++)
            {
                Transform child = bone.GetChild(i);

                if (!Bones.Contains(child))
                    continue;

                Handles.DrawAAPolyLine(BoneEditor.BoneLineWidth, bone.position, child.position);
            }
        }

        private void DrawSelectedBoneHandles()
        {
            Transform bone = BoneEditor.SelectedBone;

            if (bone == null || !Bones.Contains(bone))
                return;

            EditorGUI.BeginChangeCheck();

            Vector3 position = bone.position;
            Quaternion rotation = bone.rotation;

            if (BoneEditor.EditPosition)
            {
                position = Handles.PositionHandle(position, bone.rotation);
            }

            if (BoneEditor.EditRotation)
            {
                rotation = Handles.RotationHandle(rotation, position);
            }

            if (EditorGUI.EndChangeCheck())
            {
                Undo.RecordObject(bone, "Edit Bone Transform");

                if (BoneEditor.EditPosition)
                {
                    bone.position = position;
                }

                if (BoneEditor.EditRotation)
                {
                    bone.rotation = rotation;
                }

                EditorUtility.SetDirty(bone);

                if (PrefabUtility.IsPartOfPrefabInstance(bone))
                {
                    PrefabUtility.RecordPrefabInstancePropertyModifications(bone);
                }
            }
        }

        private void SelectBone(Transform bone)
        {
            if (bone == null || BoneEditor.SelectedBone == bone)
                return;

            Undo.RecordObject(BoneEditor, "Select Bone");

            BoneEditor.SelectBone(bone);

            EditorUtility.SetDirty(BoneEditor);

            SceneView.RepaintAll();
            Repaint();
        }

        private float GetHandleSize(Vector3 position)
        {
            return HandleUtility.GetHandleSize(position)
                * Mathf.Max(0.001f, BoneEditor.BonePointSize);
        }
    }

#endif
}

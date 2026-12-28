#if UNITY_EDITOR

using JUTPS.Utilities;
using JUTPSEditor;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace JUTPS.CustomEditors
{
    [CustomEditor(typeof(JUIconGenerator))]
    public class JUIconGeneratorEditor : Editor
    {
        private const float TabIconSize = 16;
        private const float PreviewHeight = 256;
        private const float PreviewPadding = 8;
        private const float PreviewTitleHeight = 26;
        private const float SectionSpace = 6;
        private const float MinDistance = 0.01f;
        private const float RotationHandleSize = 1.5f;
        private const float MoveHandleSize = 0.15f;

        private readonly Color previewLineColor = new Color(0.35f, 0.35f, 0.35f);
        private readonly int[] resolutionPresets = { 64, 128, 256, 512, 1024, 2048 };
        private readonly string[] resolutionPresetNames = { "Custom", "Very Low (64)", "Low (128)", "Medium (256)", "High (512)", "Very High (1024)", "Ultra (2048)" };

        private JUIconGenerator Generator;

        private bool isRenderOpen;
        private bool isOutlineOpen;
        private bool isPositionOpen;
        private bool isCameraOpen;
        private bool isSaveOpen;
        private bool isPreviewOutdated;

        // Prefab assets and Prefab Mode have no scene lights to render the icon.
        private bool IsPlacedInScene => EditorUtility.IsPersistent(Generator) == false && EditorSceneManager.IsPreviewScene(Generator.gameObject.scene) == false;

        private void OnEnable()
        {
            Generator = (JUIconGenerator)target;

            isRenderOpen = LoadTabState(nameof(isRenderOpen), true);
            isOutlineOpen = LoadTabState(nameof(isOutlineOpen));
            isPositionOpen = LoadTabState(nameof(isPositionOpen));
            isCameraOpen = LoadTabState(nameof(isCameraOpen));
            isSaveOpen = LoadTabState(nameof(isSaveOpen));

            isPreviewOutdated = true;
            EditorApplication.update += UpdatePreview;
        }

        private void OnDisable()
        {
            EditorApplication.update -= UpdatePreview;

            SaveTabState(nameof(isRenderOpen), isRenderOpen);
            SaveTabState(nameof(isOutlineOpen), isOutlineOpen);
            SaveTabState(nameof(isPositionOpen), isPositionOpen);
            SaveTabState(nameof(isCameraOpen), isCameraOpen);
            SaveTabState(nameof(isSaveOpen), isSaveOpen);

            Generator.ClearAllTemporaryReferences();
        }

        public override void OnInspectorGUI()
        {
            using JUInspectorScope inspectorScope = new JUInspectorScope();

            serializedObject.Update();

            GUIStyle tabStyle = CustomEditorStyles.Toolbar();
            CustomEditorUtilities.JUTPSTitle("Icon Generator");
            EditorGUIUtility.SetIconSize(new Vector2(TabIconSize, TabIconSize));

            DrawPreviewSection();

            isRenderOpen = GUILayout.Toggle(isRenderOpen, JUWizardIcons.Content("SettingsIcon", "Render"), tabStyle);
            DrawRender();

            isOutlineOpen = GUILayout.Toggle(isOutlineOpen, JUWizardIcons.Content("RectTool", "Outline"), tabStyle);
            DrawOutline();

            isPositionOpen = GUILayout.Toggle(isPositionOpen, JUWizardIcons.Content("MoveTool", "Position"), tabStyle);
            DrawPosition();

            isCameraOpen = GUILayout.Toggle(isCameraOpen, JUWizardIcons.Content("Camera Icon", "Camera"), tabStyle);
            DrawCamera();

            isSaveOpen = GUILayout.Toggle(isSaveOpen, JUWizardIcons.Content("Folder Icon", "Save"), tabStyle);
            DrawSave();

            EditorGUIUtility.SetIconSize(Vector2.zero);

            if (serializedObject.ApplyModifiedProperties())
            {
                UpdateViews();
            }
        }

        public void OnSceneGUI()
        {
            if (IsPlacedInScene == false) return;

            if (Event.current.type == EventType.Repaint)
            {
                CaptureWithGizmos();
                DrawViewArea();
            }

            PositionHandles();
            DistanceHandle();
            RotationHandles();
        }

        #region PREVIEW
        // Unity draws the gizmos in any camera rendered during the Scene View GUI, so the clean icon is rendered here.
        private void UpdatePreview()
        {
            if (Generator == null || isPreviewOutdated == false) return;
            if (IsPlacedInScene == false) return;

            isPreviewOutdated = false;

            if (Generator.RenderGizmos == false)
            {
                Generator.CaptureObject();
            }

            Generator.DrawIcon();
            Repaint();
        }

        private void CaptureWithGizmos()
        {
            isPreviewOutdated = true;

            if (Generator.RenderGizmos)
            {
                Generator.CaptureObject();
            }
        }

        private void UpdateViews()
        {
            isPreviewOutdated = true;
            SceneView.RepaintAll();
        }

        private void DrawPreviewSection()
        {
            if (IsPlacedInScene == false)
            {
                JUWizardStyles.DrawNotice("Place the prefab in a scene to generate the icon.", MessageType.Info);
                GUILayout.Space(SectionSpace);
                return;
            }

            DrawPreview();
            DrawButtons();
            GUILayout.Space(SectionSpace);
        }

        private void DrawPreview()
        {
            Rect areaRect = GUILayoutUtility.GetRect(0, PreviewTitleHeight + PreviewHeight, GUILayout.ExpandWidth(true));
            Rect titleRect = new Rect(areaRect.x + PreviewPadding, areaRect.y, areaRect.width - PreviewPadding * 2, PreviewTitleHeight);

            JUWindowElements.DrawArea(areaRect);
            EditorGUI.LabelField(titleRect, $"Preview ({Generator.IconSize.x} x {Generator.IconSize.y})", EditorStyles.boldLabel);
            EditorGUI.DrawRect(new Rect(areaRect.x, titleRect.yMax, areaRect.width, 1), previewLineColor);

            if (Generator.currentrendertexture == null) return;

            Rect iconRect = new Rect(titleRect.x, titleRect.yMax + PreviewPadding, titleRect.width, PreviewHeight - PreviewPadding * 2);
            EditorGUI.DrawTextureTransparent(iconRect, Generator.currentrendertexture, ScaleMode.ScaleToFit);
        }

        private void DrawButtons()
        {
            GUILayout.Space(SectionSpace);
            EditorGUILayout.BeginHorizontal();

            if (GUILayout.Button(JUWizardIcons.Content(JUWizardIcons.FrameItem, "Frame Object")))
            {
                FrameObject();
            }

            if (GUILayout.Button(JUWizardIcons.Content(JUWizardIcons.ResetToDefaults, "Reset Rotation")))
            {
                SetCameraRotation(Quaternion.identity);
            }

            EditorGUILayout.EndHorizontal();

            if (GUILayout.Button(JUWizardIcons.Content(JUWizardIcons.SaveProfile, "Save Icon")))
            {
                EditorApplication.delayCall += Generator.SaveTexture;
            }
        }

        private void FrameObject()
        {
            serializedObject.ApplyModifiedProperties();

            Undo.RecordObject(Generator, "Frame Icon Object");
            Generator.FrameObject();

            serializedObject.Update();
            UpdateViews();
        }

        private void SetCameraRotation(Quaternion rotation)
        {
            serializedObject.ApplyModifiedProperties();

            Undo.RecordObject(Generator, "Rotate Icon View");
            Generator.CameraRotation = rotation;

            serializedObject.Update();
            UpdateViews();
        }
        #endregion

        #region TABS
        private void DrawRender()
        {
            if (!isRenderOpen) return;

            DrawResolutionPresets();
            DrawProperty(nameof(JUIconGenerator.Resolution));
            SerializedProperty renderType = DrawProperty(nameof(JUIconGenerator.RenderType));

            EditorGUI.BeginDisabledGroup(renderType.enumValueIndex != (int)JUIconGenerator.RenderModes.ColorVector);
            DrawProperty(nameof(JUIconGenerator.VectorColor));
            EditorGUI.EndDisabledGroup();

            GUILayout.Space(SectionSpace);
            DrawProperty(nameof(JUIconGenerator.IsolateObject));
            DrawProperty(nameof(JUIconGenerator.RenderGizmos));
            GUILayout.Space(SectionSpace);
        }

        private void DrawResolutionPresets()
        {
            SerializedProperty resolution = serializedObject.FindProperty(nameof(JUIconGenerator.Resolution));

            // The first option is Custom, used when the resolution is not in the list.
            int currentPreset = System.Array.FindIndex(resolutionPresets, size => resolution.vector2Value == Vector2.one * size) + 1;
            int selectedPreset = EditorGUILayout.Popup("Resolution Preset", currentPreset, resolutionPresetNames);

            if (selectedPreset != currentPreset && selectedPreset > 0)
            {
                resolution.vector2Value = Vector2.one * resolutionPresets[selectedPreset - 1];
            }
        }

        private void DrawOutline()
        {
            if (!isOutlineOpen) return;

            SerializedProperty useOutline = DrawProperty(nameof(JUIconGenerator.UseOutline));

            EditorGUI.BeginDisabledGroup(!useOutline.boolValue);
            DrawProperty(nameof(JUIconGenerator.OutlineColor));
            DrawProperty(nameof(JUIconGenerator.OutlineThickness));
            EditorGUI.EndDisabledGroup();
            GUILayout.Space(SectionSpace);
        }

        private void DrawPosition()
        {
            if (!isPositionOpen) return;

            DrawProperty(nameof(JUIconGenerator.Distance));
            DrawProperty(nameof(JUIconGenerator.CenterOffset));
            DrawProperty(nameof(JUIconGenerator.LockZAxisRotation));
            GUILayout.Space(SectionSpace);
        }

        private void DrawCamera()
        {
            if (!isCameraOpen) return;

            SerializedProperty projection = DrawProperty(nameof(JUIconGenerator.Projection));

            EditorGUI.BeginDisabledGroup(projection.enumValueIndex != (int)JUIconGenerator.CameraViewMode.Perspective);
            DrawProperty(nameof(JUIconGenerator.FieldOfView));
            EditorGUI.EndDisabledGroup();

            DrawProperty(nameof(JUIconGenerator.RenderDistance));
            DrawProperty(nameof(JUIconGenerator.ViewLayer));
            GUILayout.Space(SectionSpace);
        }

        private void DrawSave()
        {
            if (!isSaveOpen) return;

            DrawProperty(nameof(JUIconGenerator.PathToSave));
            GUILayout.Space(SectionSpace);
        }
        #endregion

        #region HANDLES
        private void DrawViewArea()
        {
            Vector3 right = Generator.ViewRotation * Vector3.right * Generator.ViewSize.x * 0.5f;
            Vector3 up = Generator.ViewRotation * Vector3.up * Generator.ViewSize.y * 0.5f;
            Vector3 center = Generator.ViewCenter;

            Vector3[] corners = { center - right - up, center - right + up, center + right + up, center + right - up };

            Handles.color = Color.white;

            for (int i = 0; i < corners.Length; i++)
            {
                Handles.DrawLine(corners[i], corners[(i + 1) % corners.Length]);

                if (Generator.Projection == JUIconGenerator.CameraViewMode.Perspective)
                {
                    Handles.DrawLine(Generator.CameraPosition, corners[i]);
                }
            }
        }

        private void PositionHandles()
        {
            Quaternion viewRotation = Generator.ViewRotation;
            Vector3 cameraPosition = Generator.CameraPosition;
            Vector3 right = viewRotation * Vector3.right;
            Vector3 up = viewRotation * Vector3.up;
            float handleSize = HandleUtility.GetHandleSize(cameraPosition);

            EditorGUI.BeginChangeCheck();

            Handles.color = Handles.xAxisColor;
            Vector3 movedPosition = Handles.Slider(cameraPosition, right, handleSize, Handles.ArrowHandleCap, 0);
            Handles.color = Handles.yAxisColor;
            movedPosition = Handles.Slider(movedPosition, up, handleSize, Handles.ArrowHandleCap, 0);
            Handles.color = Color.white;
            movedPosition = Handles.Slider2D(movedPosition, viewRotation * Vector3.forward, right, up, handleSize * MoveHandleSize, Handles.RectangleHandleCap, 0);

            if (EditorGUI.EndChangeCheck())
            {
                Undo.RecordObject(Generator, "Move Icon View");
                Generator.CenterOffset += movedPosition - cameraPosition;
            }
        }

        private void DistanceHandle()
        {
            Vector3 cameraPosition = Generator.CameraPosition;
            Vector3 backward = Generator.ViewRotation * Vector3.back;

            EditorGUI.BeginChangeCheck();

            Handles.color = Handles.zAxisColor;
            Vector3 movedPosition = Handles.Slider(cameraPosition, backward, HandleUtility.GetHandleSize(cameraPosition), Handles.ArrowHandleCap, 0);

            if (EditorGUI.EndChangeCheck())
            {
                Undo.RecordObject(Generator, "Change Icon View Distance");
                Generator.Distance = Mathf.Max(MinDistance, Generator.Distance + Vector3.Dot(movedPosition - cameraPosition, backward));
            }
        }

        private void RotationHandles()
        {
            Quaternion viewRotation = Generator.ViewRotation;
            Vector3 center = Generator.ViewCenter;
            float handleSize = HandleUtility.GetHandleSize(center) * RotationHandleSize;

            EditorGUI.BeginChangeCheck();

            Handles.color = Handles.yAxisColor;
            viewRotation = Handles.Disc(viewRotation, center, viewRotation * Vector3.up, handleSize, true, 5);
            Handles.color = Handles.xAxisColor;
            viewRotation = Handles.Disc(viewRotation, center, viewRotation * Vector3.right, handleSize, true, 5);

            if (Generator.LockZAxisRotation == false)
            {
                Handles.color = Handles.zAxisColor;
                viewRotation = Handles.Disc(viewRotation, center, viewRotation * Vector3.forward, handleSize, false, 5);
            }

            if (EditorGUI.EndChangeCheck())
            {
                Undo.RecordObject(Generator, "Rotate Icon View");
                Generator.CameraRotation = viewRotation;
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
            return EditorPrefs.GetBool($"{nameof(JUIconGeneratorEditor)}.{tabName}", defaultValue);
        }

        private static void SaveTabState(string tabName, bool isOpen)
        {
            EditorPrefs.SetBool($"{nameof(JUIconGeneratorEditor)}.{tabName}", isOpen);
        }
        #endregion
    }
}

#endif

#if UNITY_EDITOR

using System.IO;
using UnityEditor;
using UnityEngine;

namespace JUTPSEditor
{
    public class JUSwordTrailTextureWindow : EditorWindow
    {
        private const string WindowTitle = "Sword Trail Texture Generator";
        private const string WindowDescription = "Generate procedural sword trail textures, check them on a swing preview and save them as PNG.";
        private const int SwingPreviewWidth = 560;
        private const int SwingPreviewHeight = 300;
        private const float PreviewSpacing = 8;
        private const float PreviewLabelHeight = 20;

        private readonly int[] TextureSizes = { 32, 64, 128, 256, 512, 1024, 2048 };
        private readonly Vector2 IconSize = new Vector2(16, 16);
        private readonly Color PreviewBackgroundColor = new Color(0.12f, 0.12f, 0.12f);
        private readonly Color PreviewOutlineColor = new Color(0.24f, 0.24f, 0.24f);
        private readonly Color PreviewInfoColor = new Color(0.65f, 0.65f, 0.65f);

        private readonly (string Title, string[] Fields)[] SettingsSections =
        {
            ("Head", new[]
            {
                nameof(JUSwordTrailTextureSettings.HeadLength),
                nameof(JUSwordTrailTextureSettings.HeadSoftness),
                nameof(JUSwordTrailTextureSettings.HeadRaggedness),
                nameof(JUSwordTrailTextureSettings.HeadIntensity)
            }),
            ("Streaks", new[]
            {
                nameof(JUSwordTrailTextureSettings.StreakCount),
                nameof(JUSwordTrailTextureSettings.StreakMinLength),
                nameof(JUSwordTrailTextureSettings.StreakMaxLength),
                nameof(JUSwordTrailTextureSettings.StreakThickness),
                nameof(JUSwordTrailTextureSettings.StreakIntensity),
                nameof(JUSwordTrailTextureSettings.StreakFalloff),
                nameof(JUSwordTrailTextureSettings.TipBias),
                nameof(JUSwordTrailTextureSettings.StreakWobble)
            }),
            ("Detail", new[]
            {
                nameof(JUSwordTrailTextureSettings.NoiseAmount),
                nameof(JUSwordTrailTextureSettings.NoiseScale)
            }),
            ("Edges", new[]
            {
                nameof(JUSwordTrailTextureSettings.TopBottomFade),
                nameof(JUSwordTrailTextureSettings.HeadFadeIn),
                nameof(JUSwordTrailTextureSettings.TailFade)
            }),
            ("Output", new[]
            {
                nameof(JUSwordTrailTextureSettings.Brightness),
                nameof(JUSwordTrailTextureSettings.Contrast),
                nameof(JUSwordTrailTextureSettings.Gamma),
                nameof(JUSwordTrailTextureSettings.OutputMode),
                nameof(JUSwordTrailTextureSettings.FlipHorizontal),
                nameof(JUSwordTrailTextureSettings.FlipVertical)
            })
        };

        [SerializeField] private JUSwordTrailTextureSettings Settings = new JUSwordTrailTextureSettings();
        [SerializeField] private Color PreviewTint = new Color(0.6f, 0.42f, 1f);

        private SerializedObject SerializedWindow;
        private string[] TextureSizeNames;
        private Color32[] TexturePixels;
        private Texture2D TrailTexture;
        private Texture2D SwingPreviewTexture;
        private Vector2 SettingsScroll;
        private GUIStyle PreviewInfoStyle;

        private bool IsAlphaMode => Settings.OutputMode == JUSwordTrailTextureSettings.TextureOutputMode.WhiteWithAlpha;

        [MenuItem("Window/JUTPS Tools/Sword Trail Texture Generator")]
        public static void ShowWindow()
        {
            bool isAlreadyOpen = HasOpenInstances<JUSwordTrailTextureWindow>();
            JUSwordTrailTextureWindow window = GetWindow<JUSwordTrailTextureWindow>("Sword Trail Texture Generator");
            window.minSize = new Vector2(350, 520);

            if (isAlreadyOpen) return;

            window.position = new Rect(window.position.x, window.position.y, 520, 720);
        }

        private void OnEnable()
        {
            SerializedWindow = new SerializedObject(this);
            TextureSizeNames = System.Array.ConvertAll(TextureSizes, size => size.ToString());

            Undo.undoRedoPerformed += RegenerateTexture;
            RegenerateTexture();
        }

        private void OnDisable()
        {
            Undo.undoRedoPerformed -= RegenerateTexture;

            DestroyImmediate(TrailTexture);
            DestroyImmediate(SwingPreviewTexture);
        }

        private void OnGUI()
        {
            EditorGUIUtility.SetIconSize(IconSize);

            try
            {
                DrawWindow();
            }
            finally
            {
                EditorGUIUtility.SetIconSize(Vector2.zero);
            }
        }

        #region LAYOUT
        private void DrawWindow()
        {
            EditorGUIUtility.labelWidth = Mathf.Clamp(position.width * 0.38f, 110, 170);

            JUWizardStyles.DrawHeader(WindowTitle, WindowDescription);
            DrawPreviewPanel();
            JUWizardStyles.DrawSeparator();
            DrawSettingsPanel();
            DrawFooter();
        }

        private void DrawFooter()
        {
            JUWizardStyles.DrawSeparator();
            EditorGUILayout.BeginVertical(JUWizardStyles.Footer);
            EditorGUILayout.BeginHorizontal();

            if (GUILayout.Button(JUWizardIcons.Content(JUWizardIcons.ResetToDefaults, "Reset To Defaults"), GUILayout.Height(30), GUILayout.Width(150)))
            {
                ResetSettings();
            }

            if (GUILayout.Button(JUWizardIcons.Content(JUWizardIcons.SaveProfile, "Save PNG"), GUILayout.Height(30), GUILayout.MinWidth(0)))
            {
                SaveTexture();
                GUIUtility.ExitGUI();
            }

            EditorGUILayout.EndHorizontal();
            EditorGUILayout.EndVertical();
        }
        #endregion

        #region SETTINGS
        private void DrawSettingsPanel()
        {
            SettingsScroll = EditorGUILayout.BeginScrollView(SettingsScroll, false, false, GUIStyle.none, GUI.skin.verticalScrollbar, GUIStyle.none, GUILayout.ExpandHeight(true));
            EditorGUILayout.BeginVertical(JUWizardStyles.Panel);
            SerializedWindow.Update();

            EditorGUI.BeginChangeCheck();
            DrawTextureFields();
            DrawGeneratorSections();

            if (EditorGUI.EndChangeCheck())
            {
                SerializedWindow.ApplyModifiedProperties();
                RegenerateTexture();
            }

            EditorGUI.BeginChangeCheck();
            DrawPreviewFields();

            if (EditorGUI.EndChangeCheck())
            {
                SerializedWindow.ApplyModifiedProperties();
                RefreshSwingPreview();
            }

            EditorGUILayout.EndVertical();
            EditorGUILayout.EndScrollView();
        }

        private void DrawTextureFields()
        {
            SerializedProperty settingsProperty = SerializedWindow.FindProperty(nameof(Settings));
            SerializedProperty widthProperty = settingsProperty.FindPropertyRelative(nameof(Settings.Width));
            SerializedProperty heightProperty = settingsProperty.FindPropertyRelative(nameof(Settings.Height));
            SerializedProperty seedProperty = settingsProperty.FindPropertyRelative(nameof(Settings.Seed));

            JUWizardStyles.DrawSectionHeader("Texture");
            widthProperty.intValue = EditorGUILayout.IntPopup("Width", widthProperty.intValue, TextureSizeNames, TextureSizes, JUWizardStyles.Flexible);
            heightProperty.intValue = EditorGUILayout.IntPopup("Height", heightProperty.intValue, TextureSizeNames, TextureSizes, JUWizardStyles.Flexible);

            EditorGUILayout.BeginHorizontal();
            seedProperty.intValue = EditorGUILayout.IntField("Seed", seedProperty.intValue, JUWizardStyles.Flexible);

            if (GUILayout.Button("Randomize", GUILayout.Width(80)))
            {
                seedProperty.intValue = Random.Range(0, 99999);
            }

            EditorGUILayout.EndHorizontal();
        }

        private void DrawGeneratorSections()
        {
            SerializedProperty settingsProperty = SerializedWindow.FindProperty(nameof(Settings));

            foreach ((string title, string[] fields) in SettingsSections)
            {
                JUWizardStyles.DrawSectionHeader(title);

                foreach (string field in fields)
                {
                    EditorGUILayout.PropertyField(settingsProperty.FindPropertyRelative(field));
                }
            }
        }

        private void DrawPreviewFields()
        {
            JUWizardStyles.DrawSectionHeader("Preview");
            EditorGUILayout.PropertyField(SerializedWindow.FindProperty(nameof(PreviewTint)));
        }

        private void ResetSettings()
        {
            Undo.RecordObject(this, "Reset Sword Trail Texture");

            Settings = new JUSwordTrailTextureSettings();
            SerializedWindow.Update();
            RegenerateTexture();
        }
        #endregion

        #region PREVIEW
        private void DrawPreviewPanel()
        {
            float previewHeight = Mathf.Clamp(position.height * 0.3f, 130, 280);
            Rect panelRect = GUILayoutUtility.GetRect(0, previewHeight, GUILayout.ExpandWidth(true));
            Rect previewArea = new Rect(panelRect.x + PreviewSpacing, panelRect.y + PreviewSpacing, panelRect.width - PreviewSpacing * 2, panelRect.height - PreviewSpacing * 2);

            float previewWidth = (previewArea.width - PreviewSpacing) * 0.5f;
            Rect textureArea = new Rect(previewArea.x, previewArea.y, previewWidth, previewArea.height);
            Rect swingArea = new Rect(textureArea.xMax + PreviewSpacing, previewArea.y, previewWidth, previewArea.height);

            GUIContent textureLabel = new GUIContent("Texture", "Left is the trail head, top is the blade tip.");
            DrawPreviewArea(textureArea, TrailTexture, textureLabel, Settings.Width + " x " + Settings.Height, IsAlphaMode);
            DrawPreviewArea(swingArea, SwingPreviewTexture, new GUIContent("Swing Preview"), null, false);
        }

        private void DrawPreviewArea(Rect area, Texture2D texture, GUIContent label, string info, bool isTransparent)
        {
            if (PreviewInfoStyle == null)
            {
                PreviewInfoStyle = new GUIStyle(EditorStyles.miniLabel) { alignment = TextAnchor.MiddleRight };
                PreviewInfoStyle.normal.textColor = PreviewInfoColor;
            }

            EditorGUI.DrawRect(area, PreviewBackgroundColor);
            JUWizardStyles.DrawOutline(area, PreviewOutlineColor);

            Rect labelRect = new Rect(area.x + 8, area.y + 2, area.width - 16, PreviewLabelHeight);
            GUI.Label(labelRect, label, EditorStyles.miniBoldLabel);

            if (!string.IsNullOrEmpty(info)) GUI.Label(labelRect, info, PreviewInfoStyle);
            if (!texture) return;

            Rect textureRect = new Rect(area.x + 8, area.y + PreviewLabelHeight + 4, area.width - 16, area.height - PreviewLabelHeight - 12);

            if (isTransparent)
            {
                EditorGUI.DrawTextureTransparent(textureRect, texture, ScaleMode.ScaleToFit);
            }
            else
            {
                GUI.DrawTexture(textureRect, texture, ScaleMode.ScaleToFit);
            }
        }

        private void RegenerateTexture()
        {
            TexturePixels = JUSwordTrailTextureGenerator.GeneratePixels(Settings);
            TrailTexture = ApplyPixels(TrailTexture, Settings.Width, Settings.Height, TexturePixels);

            RefreshSwingPreview();
        }

        private void RefreshSwingPreview()
        {
            Color32[] previewPixels = JUSwordTrailTextureGenerator.CreateSwingPreviewPixels(TexturePixels, Settings, PreviewTint, SwingPreviewWidth, SwingPreviewHeight);
            SwingPreviewTexture = ApplyPixels(SwingPreviewTexture, SwingPreviewWidth, SwingPreviewHeight, previewPixels);

            Repaint();
        }

        private static Texture2D ApplyPixels(Texture2D texture, int width, int height, Color32[] pixels)
        {
            if (!texture || texture.width != width || texture.height != height)
            {
                if (texture) DestroyImmediate(texture);

                texture = new Texture2D(width, height, TextureFormat.RGBA32, false)
                {
                    wrapMode = TextureWrapMode.Clamp,
                    hideFlags = HideFlags.HideAndDontSave
                };
            }

            texture.SetPixels32(pixels);
            texture.Apply();

            return texture;
        }
        #endregion

        #region SAVE
        private void SaveTexture()
        {
            string defaultName = "SwordTrail_" + Settings.Width + "x" + Settings.Height + "_" + Settings.Seed;
            string path = EditorUtility.SaveFilePanelInProject("Save Sword Trail Texture", defaultName, "png", "Choose where to save the trail texture.");

            if (string.IsNullOrEmpty(path)) return;

            File.WriteAllBytes(path, TrailTexture.EncodeToPNG());
            AssetDatabase.ImportAsset(path);
            EditorGUIUtility.PingObject(AssetDatabase.LoadAssetAtPath<Texture2D>(path));
        }
        #endregion
    }
}

#endif

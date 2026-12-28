using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEditor;
#if UNITY_EDITOR
namespace JUTPSEditor
{
    public static class CustomEditorStyles
    {
        public static GUIStyle WarningStyle()
        {
            GUIStyle WarningStyle = new GUIStyle(EditorStyles.helpBox);
            WarningStyle.normal.textColor = Color.yellow;
            WarningStyle.fontSize = 12;
            return WarningStyle;
        }

        public static GUIStyle NormalStateStyle()
        {
            GUIStyle normalStateStyle = new GUIStyle(EditorStyles.objectField);
            normalStateStyle.fontSize = 12;
            return normalStateStyle;
        }
        public static GUIStyle EnabledStyle()
        {
            GUIStyle enabledStyle = new GUIStyle(EditorStyles.objectField);
            enabledStyle.normal.textColor = new Color(0.3f, 0.7f, 0.3f, 1F);
            enabledStyle.fontSize = 12;
            return enabledStyle;
        }
        public static GUIStyle DisabledStyle()
        {
            GUIStyle disabledStyle = new GUIStyle(EditorStyles.objectField);
            disabledStyle.normal.textColor = new Color(1f, 0.3f, 0.3f, 1F);
            disabledStyle.fontSize = 12;
            return disabledStyle;
        }
        public static GUIStyle MiniButtonStyle()
        {
            GUIStyle minibuttonstyle = new GUIStyle(EditorStyles.miniButtonMid);
            minibuttonstyle.fontSize = 12;
            minibuttonstyle.alignment = TextAnchor.MiddleCenter;
            return minibuttonstyle;
        }
        public static GUIStyle MiniLeftButtonStyle()
        {
            GUIStyle minibuttonleftstyle = new GUIStyle(EditorStyles.miniButtonLeft);
            minibuttonleftstyle.fontSize = 12;
            minibuttonleftstyle.alignment = TextAnchor.MiddleLeft;
            return minibuttonleftstyle;
        }
        public static GUIStyle DangerButtonStyle()
        {
            GUIStyle DangerButton = new GUIStyle(EditorStyles.miniButtonMid);
            DangerButton.normal.textColor = new Color(1, 0.6f, 0.6f, 1F);
            DangerButton.fontSize = 12;
            DangerButton.fontStyle = FontStyle.Bold;
            return DangerButton;
        }
        public static GUIStyle StateStyle()
        {
            GUIStyle DangerButton = new GUIStyle(EditorStyles.radioButton);
            DangerButton.fontSize = 11;
            DangerButton.fontStyle = FontStyle.Normal;
            return DangerButton;
        }
        public static void Icon(string iconName = "ToolIcon", int PixelSize = 22)
        {
            Texture2D icon = Resources.Load("Resources/Editor Resources/Textures/" + iconName) as Texture2D;
            GUILayout.Label(icon, EditorStyles.toolbar, GUILayout.Width(PixelSize), GUILayout.Height(PixelSize));
        }
        public static GUIStyle Toolbar()
        {
            GUIStyle toolbar = new GUIStyle(EditorStyles.objectFieldThumb);

            toolbar.alignment = TextAnchor.MiddleLeft;
            toolbar.fontSize = 13;
            toolbar.onNormal.background = CustomEditorUtilities.GetImage("TabBackground2");

            toolbar.fontStyle = FontStyle.Bold;
            return toolbar;
        }
        public static GUIStyle MiniToolbar()
        {
            GUIStyle toolbar = new GUIStyle(EditorStyles.objectField);
            toolbar.fontSize = 14;
            toolbar.fontStyle = FontStyle.Normal;
            toolbar.alignment = TextAnchor.MiddleCenter;
            return toolbar;
        }
        public static GUIStyle LabelButton()
        {
            GUIStyle toolbar = new GUIStyle("textfield");

            toolbar.imagePosition = ImagePosition.ImageOnly;
            return toolbar;
        }
        public static GUIStyle Title(int fontsize = 0)
        {
            GUIStyle titleStyle = new GUIStyle(EditorStyles.label);

            if (fontsize == 0)
            {
                titleStyle.fontSize = 15;
            }
            else
            {
                titleStyle.fontSize = fontsize;
            }
            titleStyle.fontStyle = FontStyle.Bold;
            titleStyle.alignment = TextAnchor.LowerLeft;
            return titleStyle;
        }
        public static GUIStyle Header()
        {
            GUIStyle header = new GUIStyle(EditorStyles.objectFieldThumb);
            header.font = JUTPSEditorFont();
            header.fontSize = 18;
            return header;
        }
        public static GUIStyle ErrorStyle()
        {
            GUIStyle ErrorStyle = new GUIStyle(EditorStyles.helpBox);
            ErrorStyle.normal.textColor = new Color(1, 0.4f, 0.4f, 1F);
            ErrorStyle.fontSize = 12;
            ErrorStyle.wordWrap = true;
            return ErrorStyle;
        }
        public static Font JUTPSEditorFont()
        {
            return Resources.Load<Font>("Editor Resources/Fonts/Electrolize-Regular");
        }
    }
#if UNITY_6000_5_OR_NEWER
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
#endif
    public static partial class CustomEditorUtilities
    {
        private static Texture2D logo;
        private const float InspectorTopMargin = 4;
        private static readonly Color TitleLineColor = new Color(0.35f, 0.35f, 0.35f);

        public static void JUTPSTitle(string TitleName)
        {
            if (logo == null)
            {
                logo = GetImage("JUTPSLOGO");
            }

            Rect titleRect = GUILayoutUtility.GetRect(0, 30, GUILayout.ExpandWidth(true));
            Rect backgroundRect = new Rect(0, titleRect.y, EditorGUIUtility.currentViewWidth, titleRect.height);

            // Covers the empty space that the Inspector leaves above the first field.
            if (titleRect.y <= InspectorTopMargin)
            {
                backgroundRect.yMin = 0;
            }

            Rect logoRect = new Rect(titleRect.x, backgroundRect.center.y - 10, 70, 20);
            Rect textRect = new Rect(logoRect.xMax + 8, backgroundRect.y, titleRect.xMax - logoRect.xMax - 8, backgroundRect.height);

            EditorGUI.DrawRect(backgroundRect, JUWindowElements.AreaColor);
            EditorGUI.DrawRect(new Rect(backgroundRect.x, backgroundRect.yMax - 1, backgroundRect.width, 1), TitleLineColor);

            if (logo != null)
            {
                GUI.DrawTexture(logoRect, logo, ScaleMode.ScaleToFit);
            }

            GUIStyle titleStyle = CustomEditorStyles.Title();
            titleStyle.font = CustomEditorStyles.JUTPSEditorFont();
            titleStyle.fontStyle = FontStyle.Normal;
            titleStyle.alignment = TextAnchor.MiddleLeft;
            GUI.Label(textRect, TitleName, titleStyle);

            GUILayout.Space(4);
        }

        public static void DrawTabItem(Texture2D Cover = null, string Title = "Title", string LabelText = "Description", float Height = 32, float Width = 256, bool NoBackground = false)
        {
            if (NoBackground == false)
            {
                GUILayout.BeginHorizontal(JUTPSEditor.CustomEditorStyles.MiniToolbar(), GUILayout.Height(Height), GUILayout.Width(Width));
            }
            else
            {
                GUILayout.BeginHorizontal(GUILayout.Height(Height), GUILayout.Width(Width));
            }
            if (Cover != null) RenderImageWithResize(Cover, new Vector2(64, 64));

          GUILayout.BeginVertical();
            GUILayout.Label(Title, JUTPSEditor.CustomEditorStyles.Title(16), GUILayout.Width(Width + (Cover == null ? Height + 37 : 0)));
            GUILayout.Label(LabelText, GUILayout.Width(Width + (Cover == null ? Height+37 : 0)));

            GUILayout.EndVertical();


        GUILayout.EndHorizontal();
        }
        public static Texture2D GetImage(string ImageName)
        {
            if (Resources.Load("Editor Resources/Textures/" + ImageName) == null)
            {
                Debug.Log("Unable to load image, check image name and directory path.");
                return null;
            }
            
            Texture2D img = Resources.Load("Editor Resources/Textures/" + ImageName) as Texture2D;

            return img;
        }
        public static void RenderImage(Texture2D image)
        {
            GUILayout.Label(image, GUILayout.ExpandWidth(true), GUILayout.ExpandHeight(true));
        }
        public static void RenderImageWithResize(Texture2D image, Vector2 Size)
        {
            GUILayout.Label(image, GUILayout.Width(Size.x), GUILayout.Height(Size.y));
        }

        public static GUIContent Icon(string iconName, string text)
        {
            GUIContent icon = EditorGUIUtility.IconContent(iconName);

            if (icon == null || icon.image == null)
            {
                icon = new GUIContent();
            }

            return new GUIContent(" " + text, icon.image);
        }
    }
    public static class LayerMaskUtilities
    {
        public static LayerMask GroundMask()
        {
            LayerMask groundmask = LayerMask.GetMask("Default", "Terrain", "Walls", "VehicleMeshCollider");
            return groundmask;
        }
        public static LayerMask CrosshairMask()
        {
            LayerMask crosshair = LayerMask.GetMask("Default", "Terrain", "Walls", "VehicleMeshCollider");
            return crosshair;
        }
        public static LayerMask CameraCollisionMask()
        {
            LayerMask crosshair = LayerMask.GetMask("Default", "Terrain", "Walls", "VehicleMeshCollider");
            return crosshair;
        }
        public static LayerMask DrivingCameraCollisionMask()
        {
            LayerMask crosshair = LayerMask.GetMask("Default", "Terrain", "Walls");
            return crosshair;
        }
    }
}
#endif

#if UNITY_EDITOR

using UnityEditor;
using UnityEngine;

namespace JUTPSEditor
{
#if UNITY_6000_5_OR_NEWER
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
#endif
    public static partial class JUWindowElements
    {
        public const float CardHeight = 66;
        public const float CardButtonWidth = 104;
        public const float CardButtonHeight = 30;
        public const float CardSpacing = 4;
        public const float DefaultCardIconSize = 32;

        private const float CardPadding = 12;

        private static readonly Color DarkSkinAreaColor = new Color(0.12f, 0.12f, 0.12f);
        private static readonly Color LightSkinAreaColor = new Color(0.58f, 0.58f, 0.58f);
        private static readonly Color AreaOutlineColor = new Color(0.24f, 0.24f, 0.24f);

        private static GUIStyle textAreaStyle;
        private static GUIStyle tabTitleStyle;
        private static GUIStyle cardTitleStyle;
        private static GUIStyle cardNoteStyle;

        public static Color AreaColor => EditorGUIUtility.isProSkin ? DarkSkinAreaColor : LightSkinAreaColor;

        #region AREAS
        public static void DrawArea(Rect rect)
        {
            EditorGUI.DrawRect(rect, AreaColor);
            JUWizardStyles.DrawOutline(rect, AreaOutlineColor);
        }

        public static void DrawTabHeader(string title, string description)
        {
            InitializeStyles();

            Rect headerRect = EditorGUILayout.BeginVertical(textAreaStyle);
            if (Event.current.type == EventType.Repaint) EditorGUI.DrawRect(headerRect, AreaColor);

            GUILayout.Label(title, tabTitleStyle);
            GUILayout.Label(description, EditorStyles.wordWrappedMiniLabel);

            EditorGUILayout.EndVertical();
            JUWizardStyles.DrawSeparator();
        }

        public static void DrawTextArea(string text)
        {
            InitializeStyles();

            Rect areaRect = EditorGUILayout.BeginVertical(textAreaStyle);
            if (Event.current.type == EventType.Repaint) DrawArea(areaRect);

            GUILayout.Label(text, EditorStyles.wordWrappedMiniLabel);
            EditorGUILayout.EndVertical();
        }
        #endregion

        #region CARDS
        public static Rect DrawCard(Texture icon, string title, string description, float sideWidth, string titleNote = null, float iconSize = DefaultCardIconSize, bool useCoverLayout = false)
        {
            InitializeStyles();

            Rect cardRect = GUILayoutUtility.GetRect(0, CardHeight, GUILayout.ExpandWidth(true));
            DrawArea(cardRect);

            Rect sideRect = new Rect(cardRect.xMax - sideWidth - CardPadding, cardRect.y, sideWidth, CardHeight);
            Rect iconAreaRect = useCoverLayout
                ? new Rect(cardRect.x + 1, cardRect.y + 1, CardHeight - 2, CardHeight - 2)
                : new Rect(cardRect.x + CardPadding, cardRect.y, iconSize, CardHeight);

            float drawnIconSize = Mathf.Min(iconSize, iconAreaRect.width);
            Rect iconRect = new Rect(iconAreaRect.center.x - drawnIconSize * 0.5f, iconAreaRect.center.y - drawnIconSize * 0.5f, drawnIconSize, drawnIconSize);

            float textX = icon ? iconAreaRect.xMax + CardPadding : cardRect.x + CardPadding;
            float textWidth = sideRect.x - textX - CardPadding;
            Rect titleRect = new Rect(textX, cardRect.y + 8, textWidth, 20);

            if (icon) GUI.DrawTexture(iconRect, icon, useCoverLayout ? ScaleMode.ScaleAndCrop : ScaleMode.ScaleToFit);
            if (icon && useCoverLayout) EditorGUI.DrawRect(new Rect(iconAreaRect.xMax, cardRect.y, 1, CardHeight), AreaOutlineColor);

            GUI.Label(titleRect, title, cardTitleStyle);
            GUI.Label(new Rect(textX, cardRect.y + 27, textWidth, CardHeight - 31), description, EditorStyles.wordWrappedMiniLabel);

            if (!string.IsNullOrEmpty(titleNote))
            {
                float titleWidth = cardTitleStyle.CalcSize(new GUIContent(title)).x + 4;
                GUI.Label(new Rect(titleRect.x + titleWidth, titleRect.y, Mathf.Max(0, textWidth - titleWidth), titleRect.height), titleNote, cardNoteStyle);
            }

            return sideRect;
        }

        public static bool DrawCardButton(Rect sideRect, string label)
        {
            Rect buttonRect = new Rect(sideRect.x, sideRect.y + (sideRect.height - CardButtonHeight) * 0.5f, sideRect.width, CardButtonHeight);
            return GUI.Button(buttonRect, label);
        }

        public static Texture LoadLargeIcon(string iconName)
        {
            Texture icon = JUWizardIcons.Load(iconName + "@2x");
            return icon ? icon : JUWizardIcons.Load(iconName);
        }
        #endregion

        private static void InitializeStyles()
        {
            if (textAreaStyle != null) return;

            textAreaStyle = new GUIStyle { padding = new RectOffset(8, 8, 6, 8) };
            tabTitleStyle = new GUIStyle(EditorStyles.boldLabel) { fontSize = 13 };
            cardTitleStyle = new GUIStyle(EditorStyles.boldLabel) { fontSize = 13, alignment = TextAnchor.MiddleLeft };
            cardNoteStyle = new GUIStyle(EditorStyles.miniLabel) { alignment = TextAnchor.MiddleLeft };
        }
    }
}

#endif

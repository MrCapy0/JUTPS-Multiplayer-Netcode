#if UNITY_EDITOR

using UnityEditor;
using UnityEngine;

namespace JUTPSEditor
{
    public static class JUWizardStyles
    {
        private const float HeaderHeight = 72;
        private const float SeparatorHeight = 2;
        private const float TitleHeight = 26;

        // Empty space the title font leaves above the letters.
        private const float TitleTopSpacing = 6;

        private const float NoticeIconSize = 16;
        private const string BannerResourcePath = "Editor Resources/Textures/JUCharacterBanner";
        private const string BannerAssetPath = "Assets/Julhiecio TPS Controller/Resources/Editor Resources/Textures/JUCharacterBanner.png";
        private const string LogoResourcePath = "Editor Resources/Textures/JUIcon";
        private const float LogoSize = 68;
        private const float LogoPadding = 6;

        private static readonly Color HeaderBackgroundColor = new Color(0.12f, 0.12f, 0.12f);
        private static readonly Color SeparatorColor = new Color(0.24f, 0.24f, 0.24f);
        private static readonly Color SectionLineColor = new Color(0.35f, 0.35f, 0.35f, 0.6f);
        private static readonly Color TitleColor = new Color(0.95f, 0.95f, 0.95f);
        private static readonly Color DescriptionColor = new Color(0.65f, 0.65f, 0.65f);
        private static readonly Color DarkSkinPanelColor = new Color(0.16f, 0.16f, 0.16f);
        private static readonly Color LightSkinPanelColor = new Color(0.66f, 0.66f, 0.66f);
        private static readonly Color InfoColor = new Color(0.35f, 0.62f, 0.95f);
        private static readonly Color WarningColor = new Color(0.95f, 0.75f, 0.3f);
        private static readonly Color ErrorColor = new Color(0.92f, 0.36f, 0.32f);

        public static readonly GUILayoutOption[] Flexible = { GUILayout.MinWidth(0) };

        private static GUIStyle titleStyle;
        private static GUIStyle descriptionStyle;
        private static GUIStyle panelStyle;
        private static GUIStyle footerStyle;
        private static GUIStyle sideTabStyle;
        private static GUIStyle sectionHeaderStyle;
        private static GUIStyle sectionFoldoutStyle;
        private static GUIStyle noticeStyle;
        private static Texture2D bannerTexture;
        private static bool isBannerLoaded;
        private static Texture2D logoTexture;
        private static bool isLogoLoaded;

        #region STYLES
        public static GUIStyle Panel
        {
            get
            {
                if (panelStyle == null || panelStyle.normal.background == null)
                {
                    panelStyle = new GUIStyle
                    {
                        padding = new RectOffset(8, 8, 8, 8),
                        margin = new RectOffset(0, 0, 0, 0)
                    };

                    panelStyle.normal.background = CreateTexture(EditorGUIUtility.isProSkin ? DarkSkinPanelColor : LightSkinPanelColor);
                }

                return panelStyle;
            }
        }

        public static GUIStyle Footer
        {
            get
            {
                if (footerStyle == null)
                {
                    footerStyle = new GUIStyle { padding = new RectOffset(8, 8, 4, 8) };
                }

                return footerStyle;
            }
        }

        public static GUIStyle SideTab
        {
            get
            {
                if (sideTabStyle == null)
                {
                    sideTabStyle = new GUIStyle(CustomEditorStyles.Toolbar())
                    {
                        alignment = TextAnchor.MiddleLeft,
                        clipping = TextClipping.Clip,
                        fixedHeight = 26,
                        margin = new RectOffset(4, 4, 2, 2)
                    };
                }

                return sideTabStyle;
            }
        }
        #endregion

        #region HEADER
        public static Rect DrawHeader(string title, string description, float sideContentWidth = 0, bool useCharacterBanner = false)
        {
            InitializeHeaderStyles();

            Rect headerRect = GUILayoutUtility.GetRect(0, HeaderHeight + SeparatorHeight, GUILayout.ExpandWidth(true));
            Rect backgroundRect = new Rect(headerRect.x, headerRect.y, headerRect.width, HeaderHeight);
            Rect separatorRect = new Rect(headerRect.x, backgroundRect.yMax, headerRect.width, SeparatorHeight);

            EditorGUI.DrawRect(backgroundRect, HeaderBackgroundColor);
            float bannerWidth = useCharacterBanner ? DrawBanner(backgroundRect) : DrawLogo(backgroundRect);
            EditorGUI.DrawRect(separatorRect, SeparatorColor);

            float textX = headerRect.x + Mathf.Min(bannerWidth, headerRect.width * 0.5f) + 16;
            float textWidth = headerRect.xMax - textX - 12 - sideContentWidth;

            float descriptionHeight = descriptionStyle.CalcHeight(new GUIContent(description), textWidth);
            float titleY = headerRect.y + (HeaderHeight - TitleHeight - descriptionHeight - TitleTopSpacing) * 0.5f;

            GUI.Label(new Rect(textX, titleY, textWidth, TitleHeight), title, titleStyle);
            GUI.Label(new Rect(textX, titleY + TitleHeight, textWidth, descriptionHeight), description, descriptionStyle);

            return backgroundRect;
        }

        private static float DrawBanner(Rect backgroundRect)
        {
            Texture2D banner = GetBanner();
            if (banner == null || banner.height == 0) return 0;

            float nativeScale = 1 / EditorGUIUtility.pixelsPerPoint;
            float widthScale = backgroundRect.width / banner.width;
            float heightScale = backgroundRect.height / banner.height;
            float bannerScale = Mathf.Min(nativeScale, widthScale, heightScale);

            float bannerWidth = banner.width * bannerScale;
            float bannerHeight = banner.height * bannerScale;

            Rect bannerRect = new Rect(backgroundRect.x, backgroundRect.y + (backgroundRect.height - bannerHeight) * 0.5f, bannerWidth, bannerHeight);
            GUI.DrawTexture(bannerRect, banner, ScaleMode.ScaleToFit);

            return bannerWidth;
        }

        private static float DrawLogo(Rect backgroundRect)
        {
            if (!isLogoLoaded)
            {
                logoTexture = Resources.Load<Texture2D>(LogoResourcePath);
                isLogoLoaded = true;
            }

            if (!logoTexture) return 0;

            Rect logoRect = new Rect(backgroundRect.x + LogoPadding, backgroundRect.y + (backgroundRect.height - LogoSize) * 0.5f, LogoSize, LogoSize);
            GUI.DrawTexture(logoRect, logoTexture, ScaleMode.ScaleToFit);

            return LogoPadding + LogoSize;
        }

        private static Texture2D GetBanner()
        {
            if (isBannerLoaded) return bannerTexture;

            bannerTexture = Resources.Load<Texture2D>(BannerResourcePath);
            if (bannerTexture == null) bannerTexture = AssetDatabase.LoadAssetAtPath<Texture2D>(BannerAssetPath);

            isBannerLoaded = true;
            return bannerTexture;
        }

        private static void InitializeHeaderStyles()
        {
            if (titleStyle != null) return;

            titleStyle = new GUIStyle(EditorStyles.label) { font = CustomEditorStyles.JUTPSEditorFont(), fontSize = 18 };
            descriptionStyle = new GUIStyle(EditorStyles.label) { fontSize = 11, wordWrap = true };

            SetStaticTextColor(titleStyle, TitleColor);
            SetStaticTextColor(descriptionStyle, DescriptionColor);
        }
        #endregion

        #region SECTIONS
        public static void DrawSectionHeader(string title)
        {
            if (sectionHeaderStyle == null)
            {
                sectionHeaderStyle = new GUIStyle(EditorStyles.boldLabel) { fontSize = 13 };
            }

            GUILayout.Space(8);
            EditorGUILayout.LabelField(title, sectionHeaderStyle, GUILayout.Height(20));

            Rect lineRect = GUILayoutUtility.GetRect(0, 1, GUILayout.ExpandWidth(true));
            EditorGUI.DrawRect(lineRect, SectionLineColor);
            GUILayout.Space(4);
        }

        public static bool DrawFoldoutSection(string title, bool isExpanded)
        {
            if (sectionFoldoutStyle == null)
            {
                sectionFoldoutStyle = new GUIStyle(EditorStyles.foldout) { fontSize = 13, fontStyle = FontStyle.Bold };
            }

            GUILayout.Space(6);
            Rect foldoutRect = GUILayoutUtility.GetRect(0, 20, GUILayout.ExpandWidth(true));
            bool shouldExpand = EditorGUI.Foldout(foldoutRect, isExpanded, title, true, sectionFoldoutStyle);

            Rect lineRect = GUILayoutUtility.GetRect(0, 1, GUILayout.ExpandWidth(true));
            EditorGUI.DrawRect(lineRect, SectionLineColor);
            GUILayout.Space(4);

            return shouldExpand;
        }

        public static void DrawSeparator()
        {
            Rect lineRect = GUILayoutUtility.GetRect(0, 1, GUILayout.ExpandWidth(true));
            EditorGUI.DrawRect(lineRect, SeparatorColor);
        }

        public static void DrawNotice(string message, MessageType type)
        {
            if (noticeStyle == null)
            {
                noticeStyle = new GUIStyle(EditorStyles.label)
                {
                    wordWrap = true,
                    fontSize = 11,
                    padding = new RectOffset(28, 8, 5, 5),
                    margin = new RectOffset(0, 0, 3, 3)
                };
            }

            Color accentColor = GetNoticeColor(type);
            GUIContent content = new GUIContent(message);
            Rect noticeRect = GUILayoutUtility.GetRect(content, noticeStyle, GUILayout.ExpandWidth(true));

            EditorGUI.DrawRect(noticeRect, new Color(accentColor.r, accentColor.g, accentColor.b, 0.08f));
            DrawOutline(noticeRect, accentColor);

            Rect iconRect = new Rect(noticeRect.x + 7, noticeRect.y + 5, NoticeIconSize, NoticeIconSize);
            GUI.DrawTexture(iconRect, GetNoticeIcon(type), ScaleMode.ScaleToFit);
            GUI.Label(noticeRect, content, noticeStyle);
        }

        public static void DrawOutline(Rect rect, Color color)
        {
            EditorGUI.DrawRect(new Rect(rect.x, rect.y, rect.width, 1), color);
            EditorGUI.DrawRect(new Rect(rect.x, rect.yMax - 1, rect.width, 1), color);
            EditorGUI.DrawRect(new Rect(rect.x, rect.y, 1, rect.height), color);
            EditorGUI.DrawRect(new Rect(rect.xMax - 1, rect.y, 1, rect.height), color);
        }

        private static Color GetNoticeColor(MessageType type)
        {
            switch (type)
            {
                case MessageType.Warning: return WarningColor;
                case MessageType.Error: return ErrorColor;
                default: return InfoColor;
            }
        }

        private static Texture GetNoticeIcon(MessageType type)
        {
            switch (type)
            {
                case MessageType.Warning: return EditorGUIUtility.IconContent("console.warnicon.sml").image;
                case MessageType.Error: return EditorGUIUtility.IconContent("console.erroricon.sml").image;
                default: return EditorGUIUtility.IconContent("console.infoicon.sml").image;
            }
        }
        #endregion

        private static void SetStaticTextColor(GUIStyle style, Color color)
        {
            style.normal.textColor = color;
            style.hover.textColor = color;
            style.active.textColor = color;
            style.focused.textColor = color;
        }

        private static Texture2D CreateTexture(Color color)
        {
            Texture2D texture = new Texture2D(1, 1) { hideFlags = HideFlags.HideAndDontSave };
            texture.SetPixel(0, 0, color);
            texture.Apply();

            return texture;
        }
    }
}

#endif

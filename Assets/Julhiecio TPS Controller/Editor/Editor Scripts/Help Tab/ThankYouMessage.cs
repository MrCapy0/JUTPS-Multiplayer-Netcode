#if UNITY_EDITOR

using System;
using System.IO;
using JUTPSEditor;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// This window does not work correctly on linux.
#if !UNITY_EDITOR_LINUX

namespace JUTPS.CustomEditors
{
    [InitializeOnLoad]
    public class StartThankyouMessage
    {
        private const string WasShownSessionKey = "JUTPS_ThankYouMessageWasShown";

        static StartThankyouMessage()
        {
            if (Application.isBatchMode || ThankYouWindow.IsStartupDisabled) return;
            if (SessionState.GetBool(WasShownSessionKey, false)) return;

            SessionState.SetBool(WasShownSessionKey, true);
            EditorApplication.delayCall += ThankYouWindow.ShowWindow;
        }
    }

#if UNITY_6000_5_OR_NEWER
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
#endif
    public partial class ThankYouWindow : EditorWindow
    {
        private enum Tab { GetStarted, QuickStartTools, DemoScenes, Support }

        private const string Version = "4.0.0";
        private const string WindowTitle = "Welcome to JU TPS";
        private const string WindowDescription = "Thanks for choosing JU TPS. Here is everything you need to get started.";

        private const string NeverShowPrefsKey = "JUTPS_NeverShowWelcomeWindow_" + Version;

        private const string ChangelogUrl = "https://jugamedev.com/changelog";
        private const string YoutubeUrl = "https://www.youtube.com/c/JulhiecioGameDev";
        private const string AssetStoreReviewUrl = "https://assetstore.unity.com/packages/slug/251334";
        private const string DemoScenesFolder = "/Demo Scenes/";
        private const string SceneIcon = "SceneAsset Icon";
        private const float SidebarWidth = 150;
        private const float HeaderSideWidth = 110;
        private const float WhatsNewButtonWidth = 92;
        private const float WhatsNewButtonHeight = 20;
        private const float ButtonHeight = 30;
        private const float ButtonSpacing = 4;
        private const float SceneRowHeight = 28;
        private const float SceneRowSpacing = 3;
        private const float OpenDemoButtonWidth = 90;
        private const float NotImportedLabelWidth = 120;

        private static readonly Vector2 WindowSize = new Vector2(560, 490);
        private static readonly Vector2 IconSize = new Vector2(16, 16);
        private static readonly Color VersionColor = new Color(0.65f, 0.65f, 0.65f);

        private static readonly string[] TabNames = { "Get Started", "Quick Start Tools", "Demo Scenes", "Support" };
        private static readonly string[] TabIcons = { "TextAsset Icon", "SettingsIcon", SceneIcon, "_Help" };
        private static readonly string[] TabDescriptions =
        {
            "Learn how JU TPS works through the documentation and video tutorials.",
            "Set up characters, items and vehicles in a few clicks with the setup wizards.",
            "Open a ready-made scene to see each system working and use it as a reference for your own game.",
            "Stuck on something? Talk directly with the developer in the Discord community, or send an email to the support."
        };

        private static readonly (string Label, string SceneName)[] DemoScenes =
        {
            ("Demo Menu", "Menu"),
            ("Third Person Shooter", "ThirdPerson Shooter Demo"),
            ("FPS Sample", "FPS Sample"),
            ("Top Down", "Top Down Demo"),
            ("Sidescroller", "Sidescroller Demo"),
            ("Sidescroller Mobile", "Sidescroller Mobile Demo"),
            ("Cover System", "Cover Demo"),
            ("Camera Switch", "Camera Switch System"),
            ("Gravity Switch", "Gravity Switch Demo"),
            ("Interaction System", "Intaraction System Demo"),
            ("Ammo Items", "Ammo Items Demo"),
            ("External Inventory", "External Inventory Demo"),
            ("Save & Load", "Save Load Demo"),
            ("Vehicle AI", "Vehicle AI Demo")
        };

        private static readonly (string Label, string SceneName)[] AIExampleScenes =
        {
            ("Attack", "AI Attack Example"),
            ("Damage Detector", "AI Damage Detector Example"),
            ("Escape", "AI Escape Example"),
            ("Field Of View", "AI Field Of View Sensor Example"),
            ("Hear Sensor", "AI Hear Sensor Example"),
            ("Follow Point", "AI Follow Point Example"),
            ("Follow Waypoint", "AI Follow Waypoint Example"),
            ("Patrol", "AI Model Patrol Example"),
            ("Zombie", "AI ModelZombie Example"),
            ("Random Inside Area", "AI Move Random Inside Area"),
            ("Random Around Point", "AI Walk Random Around Point Example")
        };

        [SerializeField] private Tab CurrentTab;

        private GUIContent[] TabContents;
        private (Texture Icon, string Title, string Description, string ButtonLabel, Action OnClick)[] GetStartedCards;
        private (Texture Icon, string Title, string Description, string ButtonLabel, Action OnClick)[] QuickStartCards;
        private (GUIContent Content, Action OnClick)[] SupportButtons;
        private (GUIContent Title, string ScenePath)[] DemoSceneEntries;
        private (GUIContent Title, string ScenePath)[] AIExampleEntries;
        private GUIContent WhatsNewContent;
        private GUIStyle VersionStyle;
        private GUIStyle SceneTitleStyle;
        private GUIStyle NotImportedStyle;
        private Vector2 ScrollPosition;
        private bool NeverShowOnStartup;

        public static bool IsStartupDisabled => EditorPrefs.GetBool(NeverShowPrefsKey, false);

        [MenuItem("Window/JU TPS/Start Window")]
        public static void ShowWindow()
        {
            ThankYouWindow window = GetWindow<ThankYouWindow>();

            window.titleContent = new GUIContent(WindowTitle, Resources.Load<Texture2D>("Editor Resources/Textures/UIHealthIcon"));
            window.minSize = WindowSize;
            window.maxSize = WindowSize;

            Vector2 windowPosition = EditorGUIUtility.GetMainWindowPosition().center - WindowSize * 0.5f;
            window.position = new Rect(windowPosition, WindowSize);
        }

        private void OnEnable()
        {
            NeverShowOnStartup = IsStartupDisabled;

            CreateTabs();
            CreateButtons();
            CreateSceneEntries();
        }

        private void OnProjectChange()
        {
            CreateSceneEntries();
            Repaint();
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
            DrawHeader();

            EditorGUILayout.BeginHorizontal();
            DrawSidebar();

            EditorGUILayout.BeginVertical();
            JUWindowElements.DrawTabHeader(TabNames[(int)CurrentTab], TabDescriptions[(int)CurrentTab]);

            ScrollPosition = EditorGUILayout.BeginScrollView(ScrollPosition, false, false, GUIStyle.none, GUI.skin.verticalScrollbar, GUIStyle.none, GUILayout.ExpandHeight(true));
            EditorGUILayout.BeginVertical(JUWizardStyles.Panel);

            DrawCurrentTab();

            EditorGUILayout.EndVertical();
            EditorGUILayout.EndScrollView();

            EditorGUILayout.EndVertical();
            EditorGUILayout.EndHorizontal();

            DrawFooter();
        }

        private void DrawHeader()
        {
            if (VersionStyle == null)
            {
                VersionStyle = new GUIStyle(EditorStyles.miniBoldLabel) { alignment = TextAnchor.MiddleRight };
                VersionStyle.normal.textColor = VersionColor;
            }

            Rect headerRect = JUWizardStyles.DrawHeader(WindowTitle, WindowDescription, HeaderSideWidth);
            float sideXMax = headerRect.xMax - 12;

            GUI.Label(new Rect(sideXMax - HeaderSideWidth, headerRect.y + 12, HeaderSideWidth, 18), "Version " + Version, VersionStyle);

            Rect whatsNewRect = new Rect(sideXMax - WhatsNewButtonWidth, headerRect.y + 40, WhatsNewButtonWidth, WhatsNewButtonHeight);

            if (GUI.Button(whatsNewRect, WhatsNewContent))
            {
                Application.OpenURL(ChangelogUrl);
            }
        }

        private void DrawFooter()
        {
            JUWizardStyles.DrawSeparator();
            EditorGUILayout.BeginVertical(JUWizardStyles.Footer);
            EditorGUILayout.BeginHorizontal();

            EditorGUILayout.BeginVertical(GUILayout.Height(ButtonHeight));
            GUILayout.FlexibleSpace();

            EditorGUI.BeginChangeCheck();
            NeverShowOnStartup = GUILayout.Toggle(NeverShowOnStartup, " Don't show on startup");

            if (EditorGUI.EndChangeCheck()) EditorPrefs.SetBool(NeverShowPrefsKey, NeverShowOnStartup);

            GUILayout.FlexibleSpace();
            EditorGUILayout.EndVertical();

            GUILayout.FlexibleSpace();

            if (GUILayout.Button("Close", GUILayout.Height(ButtonHeight), GUILayout.Width(100)))
            {
                Close();
                GUIUtility.ExitGUI();
            }

            EditorGUILayout.EndHorizontal();
            EditorGUILayout.EndVertical();
        }
        #endregion

        #region TABS
        private void CreateTabs()
        {
            TabContents = new GUIContent[TabNames.Length];

            for (int tab = 0; tab < TabNames.Length; tab++)
            {
                TabContents[tab] = JUWizardIcons.Content(TabIcons[tab], TabNames[tab]);
            }
        }

        private void DrawSidebar()
        {
            EditorGUILayout.BeginVertical(GUILayout.Width(SidebarWidth));

            for (int tab = 0; tab < TabContents.Length; tab++)
            {
                bool isSelected = GUILayout.Toggle((int)CurrentTab == tab, TabContents[tab], JUWizardStyles.SideTab);

                if (isSelected && (int)CurrentTab != tab)
                {
                    CurrentTab = (Tab)tab;
                    ScrollPosition = Vector2.zero;
                    GUIUtility.ExitGUI();
                }
            }

            EditorGUILayout.EndVertical();
        }

        private void DrawCurrentTab()
        {
            switch (CurrentTab)
            {
                case Tab.GetStarted:
                    DrawCards(GetStartedCards);
                    break;
                case Tab.QuickStartTools:
                    DrawCards(QuickStartCards);
                    break;
                case Tab.DemoScenes:
                    DrawDemoScenes();
                    break;
                case Tab.Support:
                    DrawButtonGrid(SupportButtons, columns: 2);
                    break;
            }
        }

        private static void DrawCards((Texture Icon, string Title, string Description, string ButtonLabel, Action OnClick)[] cards)
        {
            foreach ((Texture icon, string title, string description, string buttonLabel, Action onClick) in cards)
            {
                Rect sideRect = JUWindowElements.DrawCard(icon, title, description, JUWindowElements.CardButtonWidth);

                if (JUWindowElements.DrawCardButton(sideRect, buttonLabel))
                {
                    onClick();
                    GUIUtility.ExitGUI();
                }

                GUILayout.Space(JUWindowElements.CardSpacing);
            }
        }

        private void DrawDemoScenes()
        {
            EditorGUI.BeginDisabledGroup(EditorApplication.isPlayingOrWillChangePlaymode);

            GUILayout.Label("Demos", EditorStyles.miniBoldLabel);
            DrawSceneList(DemoSceneEntries);

            GUILayout.Space(4);
            GUILayout.Label("AI Examples", EditorStyles.miniBoldLabel);
            DrawSceneList(AIExampleEntries);

            EditorGUI.EndDisabledGroup();
        }
        #endregion

        #region BUTTONS
        private void CreateButtons()
        {
            WhatsNewContent = JUWizardIcons.Content("UnityEditor.VersionControl", "What's new?");

            GetStartedCards = new (Texture, string, string, string, Action)[]
            {
                (JUWindowElements.LoadLargeIcon("TextAsset Icon"), "Documentation", "Guides and references for every system of JU TPS.", "Open Docs", HelpTabOptions.OpenDocumentation),
                (JUWindowElements.LoadLargeIcon("PlayButton"), "YouTube Channel", "Video tutorials and showcases of new features.", "Watch Videos", () => Application.OpenURL(YoutubeUrl)),
                (JUWindowElements.LoadLargeIcon("Package Manager"), "Import Addons", "Install the extra addons that come with JU TPS.", "Open Installer", JUTPSEditor.JUAddonInstallationWizard.AddonInstallerWindowEditor.ShowWindow),
                (JUWindowElements.LoadLargeIcon("Favorite"), "Rate JU TPS", "Enjoying the asset? A review on the Asset Store helps a lot.", "Leave a Review", () => Application.OpenURL(AssetStoreReviewUrl))
            };

            QuickStartCards = new (Texture, string, string, string, Action)[]
            {
                (JUWindowElements.LoadLargeIcon(JUWizardIcons.CharacterSetupTab), "Character Wizard", "Turn any humanoid model into a playable or AI character.", "Open Wizard", JUCharacterSetupWizard.Open),
                (JUWindowElements.LoadLargeIcon(JUWizardIcons.ItemSetupTab), "Item Wizard", "Set up weapons and items with aim, IK and reload positions.", "Open Wizard", JUItemSetupWizard.Open),
                (JUWindowElements.LoadLargeIcon(JUWizardIcons.VehicleSetupTab), "Vehicle Wizard", "Create drivable vehicles with wheels and suspension.", "Open Wizard", JUVehicleSetupWizard.Open)
            };

            SupportButtons = new[]
            {
                CreateButton("BuildSettings.Web.Small", "Discord Community", HelpTabOptions.OpenCommunity),
                CreateButton("_Help", "Support Email", HelpTabOptions.OpenSupportEmail)
            };
        }

        private static (GUIContent Content, Action OnClick) CreateButton(string iconName, string label, Action onClick)
        {
            return (JUWizardIcons.Content(iconName, label), onClick);
        }

        private static void DrawButtonGrid((GUIContent Content, Action OnClick)[] buttons, int columns)
        {
            for (int rowStart = 0; rowStart < buttons.Length; rowStart += columns)
            {
                Rect rowRect = GUILayoutUtility.GetRect(0, ButtonHeight, GUILayout.ExpandWidth(true));
                float buttonWidth = (rowRect.width - ButtonSpacing * (columns - 1)) / columns;

                for (int column = 0; column < columns && rowStart + column < buttons.Length; column++)
                {
                    (GUIContent content, Action onClick) = buttons[rowStart + column];
                    Rect buttonRect = new Rect(rowRect.x + column * (buttonWidth + ButtonSpacing), rowRect.y, buttonWidth, rowRect.height);

                    EditorGUI.BeginDisabledGroup(onClick == null);

                    if (GUI.Button(buttonRect, content))
                    {
                        onClick();
                        GUIUtility.ExitGUI();
                    }

                    EditorGUI.EndDisabledGroup();
                }

                GUILayout.Space(ButtonSpacing);
            }
        }
        #endregion

        #region DEMO SCENES
        private void CreateSceneEntries()
        {
            DemoSceneEntries = FindSceneEntries(DemoScenes);
            AIExampleEntries = FindSceneEntries(AIExampleScenes);
        }

        private static (GUIContent Title, string ScenePath)[] FindSceneEntries((string Label, string SceneName)[] scenes)
        {
            return Array.ConvertAll(scenes, scene => (JUWizardIcons.Content(SceneIcon, scene.Label), FindDemoScenePath(scene.SceneName)));
        }

        private void DrawSceneList((GUIContent Title, string ScenePath)[] sceneEntries)
        {
            if (SceneTitleStyle == null)
            {
                SceneTitleStyle = new GUIStyle(EditorStyles.boldLabel) { fontSize = 12, alignment = TextAnchor.MiddleLeft };
                NotImportedStyle = new GUIStyle(EditorStyles.miniLabel) { alignment = TextAnchor.MiddleRight };
            }

            foreach ((GUIContent title, string scenePath) in sceneEntries)
            {
                DrawSceneRow(title, scenePath);
                GUILayout.Space(SceneRowSpacing);
            }
        }

        private void DrawSceneRow(GUIContent title, string scenePath)
        {
            Rect rowRect = GUILayoutUtility.GetRect(0, SceneRowHeight, GUILayout.ExpandWidth(true));
            bool isImported = scenePath != null;

            JUWindowElements.DrawArea(rowRect);

            float sideWidth = isImported ? OpenDemoButtonWidth : NotImportedLabelWidth;
            Rect sideRect = new Rect(rowRect.xMax - sideWidth - 4, rowRect.y + 4, sideWidth, rowRect.height - 8);
            Rect titleRect = new Rect(rowRect.x + 8, rowRect.y, sideRect.x - rowRect.x - 12, rowRect.height);

            EditorGUI.BeginDisabledGroup(!isImported);
            GUI.Label(titleRect, title, SceneTitleStyle);
            EditorGUI.EndDisabledGroup();

            if (!isImported)
            {
                GUI.Label(sideRect, "Scene not imported", NotImportedStyle);
                return;
            }

            if (GUI.Button(sideRect, "Open Demo"))
            {
                OpenScene(scenePath);
                GUIUtility.ExitGUI();
            }
        }

        private static string FindDemoScenePath(string sceneName)
        {
            foreach (string guid in AssetDatabase.FindAssets(sceneName + " t:Scene"))
            {
                string scenePath = AssetDatabase.GUIDToAssetPath(guid);

                if (scenePath.Contains(DemoScenesFolder) && Path.GetFileNameWithoutExtension(scenePath) == sceneName)
                {
                    return scenePath;
                }
            }

            return null;
        }

        private static void OpenScene(string scenePath)
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

            EditorSceneManager.OpenScene(scenePath);
        }
        #endregion
    }
}

#endif
#endif

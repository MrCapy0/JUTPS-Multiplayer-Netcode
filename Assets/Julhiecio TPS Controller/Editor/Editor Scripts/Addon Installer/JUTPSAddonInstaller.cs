#if UNITY_EDITOR

using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace JUTPSEditor.JUAddonInstallationWizard
{
#if UNITY_6000_5_OR_NEWER
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
#endif
    public partial class AddonInstallerWindowEditor : EditorWindow
    {
        private const string WindowTitle = "Addon Installer";
        private const string WindowDescription = "Import extra features and resources made for JU TPS.";
        private const string PackageIconPath = "Editor Resources/Textures/PackageIcon";
        private const float PackageIconSize = 36;
        private const float SidebarWidth = 150;
        private const float HeaderSideWidth = 110;
        private const float FooterButtonHeight = 30;

        private static readonly Vector2 WindowSize = new Vector2(560, 490);
        private static readonly Vector2 IconSize = new Vector2(16, 16);
        private static readonly Color HeaderNoteColor = new Color(0.65f, 0.65f, 0.65f);

        private static readonly string[] TabNames = { "Default Addons", "External Addons" };
        private static readonly string[] TabIcons = { "Package Manager", "Folder Icon" };
        private static readonly string[] TabDescriptions =
        {
            "Addons made for JU TPS that come with the asset. Import only the ones your project needs.",
            "Addons from other creators. Any Addon Profile set to the External category shows up here."
        };

        private static readonly string[] ImportButtonLabels = { "Import", "Reimport", "Update", "Package Missing" };
        private static readonly string[] StateNotes = { "", "Installed", "Update available", "Package missing" };

        [SerializeField] private JUAddonCategory CurrentCategory;

        private readonly List<JUAddonProfile> CurrentAddons = new List<JUAddonProfile>();
        private readonly Dictionary<JUAddonProfile, JUAddonState> AddonStates = new Dictionary<JUAddonProfile, JUAddonState>();
        private readonly HashSet<JUAddonProfile> ExpandedChangelogs = new HashSet<JUAddonProfile>();

        private GUIContent[] TabContents;
        private Texture DefaultCover;
        private GUIStyle HeaderNoteStyle;
        private Vector2 ScrollPosition;
        private int InstalledAddonCount;
        private int AddonCount;

        [MenuItem("Window/JU TPS/Addons Installer")]
        public static void ShowWindow()
        {
            AddonInstallerWindowEditor window = GetWindow<AddonInstallerWindowEditor>();

            window.titleContent = new GUIContent("JU Addon Installer", Resources.Load<Texture2D>(PackageIconPath));
            window.minSize = WindowSize;
            window.maxSize = WindowSize;

            Vector2 windowPosition = EditorGUIUtility.GetMainWindowPosition().center - WindowSize * 0.5f;
            window.position = new Rect(windowPosition, WindowSize);
        }

        private void OnEnable()
        {
            CreateTabs();
            RefreshAddons();
        }

        private void OnFocus()
        {
            RefreshAddons();
        }

        private void OnProjectChange()
        {
            RefreshAddons();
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
            JUWindowElements.DrawTabHeader(TabNames[(int)CurrentCategory], TabDescriptions[(int)CurrentCategory]);

            ScrollPosition = EditorGUILayout.BeginScrollView(ScrollPosition, false, false, GUIStyle.none, GUI.skin.verticalScrollbar, GUIStyle.none, GUILayout.ExpandHeight(true));
            EditorGUILayout.BeginVertical(JUWizardStyles.Panel);

            DrawAddons();

            EditorGUILayout.EndVertical();
            EditorGUILayout.EndScrollView();

            EditorGUILayout.EndVertical();
            EditorGUILayout.EndHorizontal();

            DrawFooter();
        }

        private void DrawHeader()
        {
            if (HeaderNoteStyle == null)
            {
                HeaderNoteStyle = new GUIStyle(EditorStyles.miniBoldLabel) { alignment = TextAnchor.MiddleRight };
                HeaderNoteStyle.normal.textColor = HeaderNoteColor;
            }

            Rect headerRect = JUWizardStyles.DrawHeader(WindowTitle, WindowDescription, HeaderSideWidth);
            Rect noteRect = new Rect(headerRect.xMax - HeaderSideWidth - 12, headerRect.y + 12, HeaderSideWidth, 18);

            GUI.Label(noteRect, InstalledAddonCount + " of " + AddonCount + " installed", HeaderNoteStyle);
        }

        private void DrawFooter()
        {
            JUWizardStyles.DrawSeparator();
            EditorGUILayout.BeginVertical(JUWizardStyles.Footer);
            EditorGUILayout.BeginHorizontal();

            if (GUILayout.Button(JUWizardIcons.Content("Folder Icon", "Open Addons Folder"), GUILayout.Height(FooterButtonHeight), GUILayout.Width(170)))
            {
                PingAddonsFolder();
            }

            GUILayout.FlexibleSpace();

            if (GUILayout.Button("Close", GUILayout.Height(FooterButtonHeight), GUILayout.Width(100)))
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

            DefaultCover = Resources.Load<Texture2D>(PackageIconPath);
        }

        private void DrawSidebar()
        {
            EditorGUILayout.BeginVertical(GUILayout.Width(SidebarWidth));

            for (int tab = 0; tab < TabContents.Length; tab++)
            {
                bool isSelected = GUILayout.Toggle((int)CurrentCategory == tab, TabContents[tab], JUWizardStyles.SideTab);

                if (isSelected && (int)CurrentCategory != tab)
                {
                    CurrentCategory = (JUAddonCategory)tab;
                    ScrollPosition = Vector2.zero;
                    RefreshAddons();
                    GUIUtility.ExitGUI();
                }
            }

            EditorGUILayout.EndVertical();
        }
        #endregion

        #region ADDONS
        private void RefreshAddons()
        {
            List<JUAddonProfile> allAddons = JUAddonUtility.FindAllAddons();

            CurrentAddons.Clear();
            AddonStates.Clear();
            InstalledAddonCount = 0;
            AddonCount = allAddons.Count;

            foreach (JUAddonProfile addon in allAddons)
            {
                JUAddonState state = JUAddonUtility.GetState(addon);
                AddonStates[addon] = state;

                if (state == JUAddonState.Installed || state == JUAddonState.UpdateAvailable) InstalledAddonCount++;
                if (addon.Category == CurrentCategory) CurrentAddons.Add(addon);
            }
        }

        private void DrawAddons()
        {
            if (CurrentAddons.Count == 0)
            {
                JUWindowElements.DrawTextArea("No addons found in this category.");
                return;
            }

            foreach (JUAddonProfile addon in CurrentAddons)
            {
                if (!addon) continue;

                DrawAddonCard(addon, AddonStates[addon]);
                GUILayout.Space(JUWindowElements.CardSpacing);
            }
        }

        private void DrawAddonCard(JUAddonProfile addon, JUAddonState state)
        {
            Texture cover = addon.Cover ? addon.Cover : DefaultCover;
            Rect sideRect = JUWindowElements.DrawCard(cover, addon.AddonName, addon.Description, JUWindowElements.CardButtonWidth, titleNote: GetTitleNote(addon, state), iconSize: addon.Cover ? JUWindowElements.CardHeight : PackageIconSize, useCoverLayout: true);

            bool hasChangelog = !string.IsNullOrEmpty(addon.Changelog);

            if (hasChangelog)
            {
                DrawImportButton(new Rect(sideRect.x, sideRect.y + 8, sideRect.width, 26), addon, state);
                DrawChangelogToggle(new Rect(sideRect.x, sideRect.y + 40, sideRect.width, 18), addon);
            }
            else
            {
                Rect importRect = new Rect(sideRect.x, sideRect.y + (sideRect.height - JUWindowElements.CardButtonHeight) * 0.5f, sideRect.width, JUWindowElements.CardButtonHeight);
                DrawImportButton(importRect, addon, state);
            }

            if (hasChangelog && ExpandedChangelogs.Contains(addon))
            {
                JUWindowElements.DrawTextArea(addon.Changelog);
            }
        }

        private void DrawImportButton(Rect buttonRect, JUAddonProfile addon, JUAddonState state)
        {
            EditorGUI.BeginDisabledGroup(state == JUAddonState.PackageMissing);

            if (GUI.Button(buttonRect, ImportButtonLabels[(int)state]))
            {
                JUAddonUtility.ImportAddon(addon);
                GUIUtility.ExitGUI();
            }

            EditorGUI.EndDisabledGroup();
        }

        private void DrawChangelogToggle(Rect toggleRect, JUAddonProfile addon)
        {
            bool isExpanded = ExpandedChangelogs.Contains(addon);
            bool shouldExpand = GUI.Toggle(toggleRect, isExpanded, "Changelog", EditorStyles.miniButton);

            if (shouldExpand == isExpanded) return;

            if (shouldExpand)
            {
                ExpandedChangelogs.Add(addon);
            }
            else
            {
                ExpandedChangelogs.Remove(addon);
            }
        }

        private static string GetTitleNote(JUAddonProfile addon, JUAddonState state)
        {
            string version = "v" + addon.Version;

            if (state != JUAddonState.NotInstalled) return version + "  " + StateNotes[(int)state];
            if (JUAddonUtility.IsRecommended(addon)) return version + "  Recommended";

            return version;
        }

        private void PingAddonsFolder()
        {
            string installerFolder = Path.GetDirectoryName(AssetDatabase.GetAssetPath(MonoScript.FromScriptableObject(this))).Replace('\\', '/');
            Object addonsFolder = AssetDatabase.LoadAssetAtPath<Object>(installerFolder + "/Addons/" + CurrentCategory);

            if (!addonsFolder) return;

            Selection.activeObject = addonsFolder;
            EditorGUIUtility.PingObject(addonsFolder);
        }
        #endregion
    }
}

#endif

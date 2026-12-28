#if UNITY_EDITOR

using System;
using System.Collections.Generic;
using JUTPS.FX;
using JUTPS.ItemSystem;
using JUTPS.WeaponSystem;
using UnityEditor;
using UnityEngine;

namespace JUTPSEditor
{
#if UNITY_6000_5_OR_NEWER
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
#endif
    public partial class JUItemSetupWizard : JUSetupWizardCore
    {
        private enum Tab { ItemSetup, IKPositions, ReloadAnimation, BatchSetup }

        private const string BatchSetupDescription = "Models become new item prefabs in the output folder, and item prefabs are updated in place. Every item uses the current profile settings.";
        private const int PresetsPerRow = 5;

        private static readonly string[] ItemTabNames = { "Item Setup", "IK Positions", "Reload Animation", "Batch Setup" };
        private static readonly string[] ItemTabIcons = { JUWizardIcons.ItemSetupTab, JUWizardIcons.IKPositionsTab, JUWizardIcons.ReloadAnimationTab, JUWizardIcons.BatchSetupTab };

        private static readonly JUItemPoint[] IKPoints = { JUItemPoint.OppositeHand, JUItemPoint.ShootPosition, JUItemPoint.BulletShell, JUItemPoint.Damager, JUItemPoint.SwordTrailStart, JUItemPoint.SwordTrailEnd };
        private static readonly JUItemPoint[] ReloadPoints = { JUItemPoint.MagazineHand, JUItemPoint.SlideHand };
        private static readonly JUItemPoint[] WeaponPoints = { JUItemPoint.ShootPosition, JUItemPoint.OppositeHand, JUItemPoint.BulletShell, JUItemPoint.MagazineHand, JUItemPoint.SlideHand };
        private static readonly JUItemPoint[] MeleeWeaponPoints = { JUItemPoint.OppositeHand, JUItemPoint.Damager, JUItemPoint.SwordTrailStart, JUItemPoint.SwordTrailEnd };
        private static readonly JUItemPoint[] HoldablePoints = { JUItemPoint.OppositeHand };
        private static readonly JUItemPoint[] NoPoints = { };
        private static readonly string[] HiddenReloadProperties = { "m_Script", "MagazineHandPosition", "SlideHandPosition" };

        [SerializeField] private GameObject item;

        [SerializeField] private bool isPresetsExpanded;
        [SerializeField] private bool isPositionsExpanded;
        [SerializeField] private bool hasItemChanges;

        [SerializeField] private bool isReloadPreviewEnabled;
        [SerializeField] private float reloadPreviewTime = 0.3f;
        [SerializeField] private float reloadPreviewLength = 2;

        [SerializeField] private JUModelForwardAxis modelForwardAxis;
        [SerializeField] private List<GameObject> batchSources = new List<GameObject>();
        [SerializeField] private string batchOutputFolder = "Assets";
        [SerializeField] private JUExistingPrefabAction existingPrefabAction;

        private JUItemPoint selectedPoint;
        private SerializedObject serializedProfile;
        private SerializedObject serializedReloadAnimation;

        protected override string WizardTitle => "Item Setup Wizard";
        protected override string WizardDescription => "Set up JU TPS items, their hand and shoot positions and their reload animation, and save everything in reusable profiles.";
        protected override string[] TabNames => ItemTabNames;
        protected override string[] TabIcons => ItemTabIcons;
        protected override string DefaultProfileName => item != null ? item.name + " Item Profile" : "Item Setup Profile";
        protected override string ProfilesFolderName => "Item Default Profiles";

        private Tab SelectedTab => (Tab)CurrentTab;
        private JUItemSetupProfile ActiveProfile => (JUItemSetupProfile)WorkingProfile;
        private JUItemSetupProfile LoadedProfile => ProfileSession.LoadedProfile as JUItemSetupProfile;
        private bool HasItemScript => item != null && item.GetComponent<JUItem>() != null;
        private bool IsEditingPoints => SelectedTab == Tab.IKPositions || SelectedTab == Tab.ReloadAnimation;
        private JUItemPoint[] CurrentPoints => SelectedTab == Tab.ReloadAnimation ? ReloadPoints : IKPoints;

        private bool HasMatchingItemType
        {
            get
            {
                JUItem existingItem = item != null ? item.GetComponent<JUItem>() : null;
                return existingItem == null || JUItemModuleCatalog.IsMatchingItem(existingItem, ActiveProfile.ItemType);
            }
        }

        [MenuItem("Window/JUTPS Tools/Item Setup Wizard")]
        public static void Open()
        {
            JUItemSetupWizard window = GetWindow<JUItemSetupWizard>("Item Wizard");
            window.minSize = new Vector2(460, 520);
        }

        protected override void OnDisable()
        {
            base.OnDisable();
            ReleasePoint();
        }

        #region LAYOUT
        protected override void DrawSelection()
        {
            EditorGUI.BeginChangeCheck();
            GameObject selectedItem = (GameObject)EditorGUILayout.ObjectField("Item", item, typeof(GameObject), true, JUWizardStyles.Flexible);

            if (EditorGUI.EndChangeCheck()) RunAndExitGUI(() => SelectItem(selectedItem));

            DrawProfileField<JUItemSetupProfile>();
        }

        private void SelectItem(GameObject selectedItem)
        {
            ReleasePoint();
            hasItemChanges = false;
            ClearMessage();

            item = OpenSelectedObject(selectedItem, modelHint: " The Batch Setup tab also creates item prefabs from models.");
        }

        protected override void DrawCurrentTab()
        {
            switch (SelectedTab)
            {
                case Tab.ItemSetup:
                    DrawItemSetupTab();
                    break;
                case Tab.IKPositions:
                    DrawIKPositionsTab();
                    break;
                case Tab.ReloadAnimation:
                    DrawReloadAnimationTab();
                    break;
                case Tab.BatchSetup:
                    DrawBatchSetupTab();
                    break;
            }
        }

        protected override void DrawFooterContent()
        {
            switch (SelectedTab)
            {
                case Tab.ItemSetup:
                    DrawFooterButton(HasItemScript ? "Apply Profile To Item" : "Setup Item", GetItemWaitingLabel(), SetupItem);
                    break;
                case Tab.BatchSetup:
                    DrawFooterButton($"Set Up {batchSources.Count} Item(s)", batchSources.Count > 0 ? null : "Drop Items To Set Up", ProcessBatch);
                    break;
            }
        }

        protected override void OnTabChanged()
        {
            ReleasePoint();
        }

        private string GetItemWaitingLabel()
        {
            if (item == null) return "Select an Item";
            if (!HasMatchingItemType) return "Item Type Does Not Match";

            return null;
        }
        #endregion

        #region ITEM SETUP TAB
        private void DrawItemSetupTab()
        {
            GUIContent readContent = JUWizardIcons.Content(JUWizardIcons.ReadSettingsFromItem, "Read Settings From Item", "Copies the scripts, physics and positions of the selected item into the profile.");
            DrawProfileOptions(readContent, HasItemScript, ReadSettingsFromItem, "Restores the default scripts, values and positions of the current item type.", ResetActiveProfile);

            isPresetsExpanded = JUWizardStyles.DrawFoldoutSection("Load Default Presets", isPresetsExpanded);
            if (isPresetsExpanded) DrawPresets();

            JUWizardStyles.DrawSectionHeader("Item");
            DrawItemSettings();

            JUItemPoint[] profilePoints = GetProfilePoints(ActiveProfile.ItemType);

            if (profilePoints.Length > 0)
            {
                isPositionsExpanded = JUWizardStyles.DrawFoldoutSection("Positions", isPositionsExpanded);
                if (isPositionsExpanded) DrawProfilePoints(profilePoints);
            }

            JUWizardStyles.DrawSectionHeader("Scripts");
            DrawModuleList(ActiveProfile, ActiveProfile.Modules, JUModuleCategory.Item, () => JUItemSetupProfileEditor.DrawMissingDefaultScripts(ActiveProfile));
        }

        private void DrawPresets()
        {
            for (int rowStart = 0; rowStart < JUItemPresets.Names.Length; rowStart += PresetsPerRow)
            {
                EditorGUILayout.BeginHorizontal();

                for (int presetIndex = rowStart; presetIndex < Mathf.Min(rowStart + PresetsPerRow, JUItemPresets.Names.Length); presetIndex++)
                {
                    if (GUILayout.Button(JUItemPresets.Names[presetIndex], JUWizardStyles.Flexible)) RunAndExitGUI(() => ApplyPreset(presetIndex));
                }

                EditorGUILayout.EndHorizontal();
            }
        }

        private void DrawItemSettings()
        {
            EditorGUI.BeginChangeCheck();
            JUItemType itemType = (JUItemType)EditorGUILayout.EnumPopup("Item Type", ActiveProfile.ItemType, JUWizardStyles.Flexible);

            if (EditorGUI.EndChangeCheck()) RunAndExitGUI(() => EditProfile("Change Item Type", () => ActiveProfile.SetItemType(itemType)));

            if (!HasMatchingItemType)
            {
                JUWizardStyles.DrawNotice($"'{item.name}' is a {item.GetComponent<JUItem>().GetType().Name}. Change the Item Type to match it, or use Read Settings From Item.", MessageType.Warning);
            }

            if (item != null && !HasItemScript)
            {
                GUIContent forwardAxisContent = new GUIContent("Model Forward Axis", "The model axis that points to the muzzle or to the blade tip. The model is turned so this axis becomes the item forward.");
                modelForwardAxis = (JUModelForwardAxis)EditorGUILayout.EnumPopup(forwardAxisContent, modelForwardAxis, JUWizardStyles.Flexible);
            }

            SerializedObject profileObject = GetSerializedProfile();
            profileObject.Update();

            DrawLayerProperty(profileObject.FindProperty("ItemLayer"));
            DrawProfileProperty(profileObject, "ColliderType");

            SerializedProperty addRigidbodyProperty = DrawProfileProperty(profileObject, "AddRigidbody");
            EditorGUI.BeginDisabledGroup(addRigidbodyProperty != null && !addRigidbodyProperty.boolValue);
            DrawProfileProperty(profileObject, "IsKinematic");
            EditorGUI.EndDisabledGroup();

            if (JUItemModuleCatalog.IsHoldable(ActiveProfile.ItemType))
            {
                DrawProfileProperty(profileObject, "UseOppositeHandIK");
            }

            if (ActiveProfile.ItemType == JUItemType.Weapon)
            {
                DrawProfileProperty(profileObject, "BulletShellPrefab");
                DrawPartPath("Magazine", profileObject.FindProperty("MagazinePath"), JUItemPointUtility.FindMagazine);
                DrawPartPath("Slide", profileObject.FindProperty("SlidePath"), JUItemPointUtility.FindSlide);
            }

            if (ActiveProfile.ItemType == JUItemType.MeleeWeapon)
            {
                DrawProfileProperty(profileObject, "DamagerSize");
                DrawProfileProperty(profileObject, "DamagerCenter");
                DrawProfileProperty(profileObject, "DamagerSwingSounds");
                DrawProfileProperty(profileObject, "DamagerHitEffects");
            }

            profileObject.ApplyModifiedProperties();
        }

        private SerializedObject GetSerializedProfile()
        {
            if (serializedProfile == null || serializedProfile.targetObject != ActiveProfile)
            {
                serializedProfile = new SerializedObject(ActiveProfile);
            }

            return serializedProfile;
        }

        private static SerializedProperty DrawProfileProperty(SerializedObject profileObject, string propertyPath)
        {
            SerializedProperty property = profileObject.FindProperty(propertyPath);
            if (property != null) EditorGUILayout.PropertyField(property, true, JUWizardStyles.Flexible);

            return property;
        }

        private static void DrawLayerProperty(SerializedProperty layerProperty)
        {
            if (layerProperty == null) return;

            EditorGUI.BeginChangeCheck();
            int layer = EditorGUILayout.LayerField("Item Layer", layerProperty.intValue, JUWizardStyles.Flexible);

            if (EditorGUI.EndChangeCheck()) layerProperty.intValue = layer;
        }

        private void DrawPartPath(string label, SerializedProperty pathProperty, Func<GameObject, string, Transform> findPart)
        {
            if (pathProperty == null) return;

            if (item == null)
            {
                EditorGUILayout.PropertyField(pathProperty, new GUIContent(label + " Path"), JUWizardStyles.Flexible);
                return;
            }

            EditorGUI.BeginChangeCheck();
            Transform part = (Transform)EditorGUILayout.ObjectField(label, findPart(item, pathProperty.stringValue), typeof(Transform), true, JUWizardStyles.Flexible);

            if (EditorGUI.EndChangeCheck()) pathProperty.stringValue = JUHierarchyPathUtility.GetPath(item.transform, part);
        }

        private void DrawProfilePoints(JUItemPoint[] points)
        {
            EditorGUILayout.LabelField("Auto places the point from the item size. Custom uses the values below, which can be saved from the IK Positions tab.", EditorStyles.wordWrappedMiniLabel, JUWizardStyles.Flexible);
            GUILayout.Space(4);

            foreach (JUItemPoint point in points)
            {
                DrawProfilePoint(point);
            }

            EditorGUILayout.BeginHorizontal();
            GUILayout.FlexibleSpace();

            if (GUILayout.Button("Set All To Auto", EditorStyles.miniButton)) RunAndExitGUI(() => EditProfile("Set All Positions To Auto", ActiveProfile.ResetPoints));

            EditorGUILayout.EndHorizontal();
        }

        private void DrawProfilePoint(JUItemPoint point)
        {
            JUItemPointData pointData = ActiveProfile.GetPoint(point);
            Vector3 localPosition = pointData.LocalPosition;
            Vector3 localEulerAngles = pointData.LocalRotation.eulerAngles;

            EditorGUI.BeginChangeCheck();
            JUItemPointMode mode = (JUItemPointMode)EditorGUILayout.EnumPopup(ObjectNames.NicifyVariableName(point.ToString()), pointData.Mode, JUWizardStyles.Flexible);

            if (mode == JUItemPointMode.Custom)
            {
                EditorGUI.indentLevel++;
                localPosition = EditorGUILayout.Vector3Field("Position", localPosition, JUWizardStyles.Flexible);
                if (!JUItemPointUtility.IsTrailPoint(point)) localEulerAngles = EditorGUILayout.Vector3Field("Rotation", localEulerAngles, JUWizardStyles.Flexible);
                EditorGUI.indentLevel--;
            }

            if (!EditorGUI.EndChangeCheck()) return;

            Undo.RecordObject(ActiveProfile, "Edit Item Positions");
            pointData.Mode = mode;
            pointData.LocalPosition = localPosition;
            pointData.LocalRotation = Quaternion.Euler(localEulerAngles);
        }

        private static JUItemPoint[] GetProfilePoints(JUItemType itemType)
        {
            switch (itemType)
            {
                case JUItemType.Weapon: return WeaponPoints;
                case JUItemType.MeleeWeapon: return MeleeWeaponPoints;
                case JUItemType.Armor:
                case JUItemType.Item: return NoPoints;
                default: return HoldablePoints;
            }
        }
        #endregion

        #region IK POSITIONS TAB
        private void DrawIKPositionsTab()
        {
            if (!HasItemScript)
            {
                JUWizardStyles.DrawNotice("Select an item that is already set up to adjust its positions.", MessageType.Info);
                return;
            }

            List<JUItemPoint> points = GetAvailablePoints(IKPoints);

            if (points.Count == 0)
            {
                JUWizardStyles.DrawNotice($"'{item.name}' has no hand, shoot or damager positions.", MessageType.Info);
                return;
            }

            JUWizardStyles.DrawSectionHeader("Positions");
            DrawPointList(points);
            DrawSelectedPoint();

            if (hasItemChanges) DrawItemSaveOptions();
        }

        private void DrawPointList(List<JUItemPoint> points)
        {
            EditorGUILayout.LabelField("Click a hand or a point in the Scene view to move and rotate it with the current Scene tool. Press Esc to release it.", EditorStyles.wordWrappedMiniLabel, JUWizardStyles.Flexible);
            GUILayout.Space(4);

            foreach (JUItemPoint point in points)
            {
                DrawPointRow(point);
            }

            GUILayout.Space(4);
            EditorGUILayout.BeginHorizontal();
            GUILayout.FlexibleSpace();

            if (GUILayout.Button(JUWizardIcons.Content(JUWizardIcons.FrameItem, "Frame Item"), EditorStyles.miniButton)) FrameItem();

            EditorGUILayout.EndHorizontal();
        }

        private void DrawPointRow(JUItemPoint point)
        {
            string pointName = ObjectNames.NicifyVariableName(point.ToString());

            EditorGUILayout.BeginHorizontal();

            if (JUItemPointUtility.TryGetPointPose(item, point, out _))
            {
                bool isSelected = GUILayout.Toggle(selectedPoint == point, pointName, EditorStyles.miniButton, JUWizardStyles.Flexible);
                if (isSelected != (selectedPoint == point)) RunAndExitGUI(() => SelectPoint(isSelected ? point : JUItemPoint.None));
            }
            else
            {
                EditorGUILayout.LabelField(pointName, "Missing", JUWizardStyles.Flexible);

                GUIContent createContent = JUWizardIcons.Content(JUWizardIcons.CreatePoint, "Create", $"Creates the {pointName} from the profile settings.");
                if (GUILayout.Button(createContent, EditorStyles.miniButton, GUILayout.Width(70))) RunAndExitGUI(() => CreatePoint(point));
            }

            EditorGUILayout.EndHorizontal();
        }

        private void DrawSelectedPoint()
        {
            if (selectedPoint == JUItemPoint.None || !JUItemPointUtility.TryGetPointPose(item, selectedPoint, out Pose localPose)) return;

            JUWizardStyles.DrawSectionHeader(ObjectNames.NicifyVariableName(selectedPoint.ToString()));

            EditorGUI.BeginChangeCheck();
            Vector3 localPosition = EditorGUILayout.Vector3Field("Local Position", localPose.position, JUWizardStyles.Flexible);
            Vector3 localEulerAngles = localPose.rotation.eulerAngles;

            if (!JUItemPointUtility.IsTrailPoint(selectedPoint))
            {
                localEulerAngles = EditorGUILayout.Vector3Field("Local Rotation", localEulerAngles, JUWizardStyles.Flexible);
            }

            if (EditorGUI.EndChangeCheck())
            {
                SetPointPose(selectedPoint, new Pose(localPosition, Quaternion.Euler(localEulerAngles)));
            }

            EditorGUILayout.BeginHorizontal();
            GUILayout.FlexibleSpace();

            GUIContent resetContent = JUWizardIcons.Content(JUWizardIcons.ResetToDefaults, "Reset To Auto", "Places the point again from the item size.");
            if (GUILayout.Button(resetContent, EditorStyles.miniButton)) RunAndExitGUI(() => SetPointPose(selectedPoint, JUItemPointUtility.GetAutoPose(item, selectedPoint, ActiveProfile)));

            EditorGUILayout.EndHorizontal();
        }

        private void DrawItemSaveOptions()
        {
            JUWizardStyles.DrawSectionHeader("Save Positions");

            string saveTooltip = "Writes the positions and the reload animation of this item into the selected profile.";
            string saveAsNewTooltip = "Creates a new profile with the positions and the reload animation of this item.";

            DrawSaveButtons("Save in Profile", saveTooltip, saveAsNewTooltip, () => SaveItemToProfile(isNewProfile: false), () => SaveItemToProfile(isNewProfile: true), hasNothingToSave: false);
        }
        #endregion

        #region RELOAD ANIMATION TAB
        private void DrawReloadAnimationTab()
        {
            if (item == null || item.GetComponent<Weapon>() == null)
            {
                JUWizardStyles.DrawNotice("Select a weapon to set up its procedural reload animation.", MessageType.Info);
                return;
            }

            JUWeaponReloadAnimation reloadAnimation = item.GetComponent<JUWeaponReloadAnimation>();

            if (reloadAnimation == null)
            {
                JUWizardStyles.DrawNotice($"'{item.name}' has no Weapon Reload Animation.", MessageType.Info);
                if (GUILayout.Button("Add Reload Animation", JUWizardStyles.Flexible)) RunAndExitGUI(AddReloadAnimation);
                return;
            }

            JUWizardStyles.DrawSectionHeader("Hand Positions");
            DrawReloadHandPositions(reloadAnimation);

            JUWizardStyles.DrawSectionHeader("Preview");
            DrawReloadPreviewSettings(reloadAnimation);

            JUWizardStyles.DrawSectionHeader("Reload Animation");
            DrawReloadSettings(reloadAnimation);

            if (hasItemChanges) DrawItemSaveOptions();
        }

        private void DrawReloadHandPositions(JUWeaponReloadAnimation reloadAnimation)
        {
            if (reloadAnimation.Magazine == null)
            {
                JUWizardStyles.DrawNotice("Set the Magazine below to create the magazine hand position.", MessageType.Info);
            }

            List<JUItemPoint> points = GetAvailablePoints(ReloadPoints);
            if (points.Count == 0) return;

            DrawPointList(points);
            DrawSelectedPoint();
        }

        private void DrawReloadPreviewSettings(JUWeaponReloadAnimation reloadAnimation)
        {
            EditorGUI.BeginChangeCheck();
            isReloadPreviewEnabled = EditorGUILayout.Toggle("Show Preview", isReloadPreviewEnabled, JUWizardStyles.Flexible);

            EditorGUI.BeginDisabledGroup(!isReloadPreviewEnabled);
            reloadPreviewTime = EditorGUILayout.Slider("Reload Time", reloadPreviewTime, 0, 1, JUWizardStyles.Flexible);

            GUIContent lengthContent = new GUIContent("Reload Length", "Length of the character reload animation.");
            reloadPreviewLength = Mathf.Max(0.1f, EditorGUILayout.FloatField(lengthContent, reloadPreviewLength, JUWizardStyles.Flexible));

            EditorGUI.EndDisabledGroup();

            if (EditorGUI.EndChangeCheck()) SceneView.RepaintAll();

            if (isReloadPreviewEnabled)
            {
                EditorGUILayout.LabelField("Step", JUItemSceneHandles.GetReloadStep(reloadAnimation, reloadPreviewTime), JUWizardStyles.Flexible);
            }
        }

        private void DrawReloadSettings(JUWeaponReloadAnimation reloadAnimation)
        {
            if (serializedReloadAnimation == null || serializedReloadAnimation.targetObject != reloadAnimation)
            {
                serializedReloadAnimation = new SerializedObject(reloadAnimation);
            }

            serializedReloadAnimation.Update();
            SerializedProperty property = serializedReloadAnimation.GetIterator();

            for (bool enterChildren = true; property.NextVisible(enterChildren); enterChildren = false)
            {
                if (Array.IndexOf(HiddenReloadProperties, property.propertyPath) >= 0) continue;

                EditorGUILayout.PropertyField(property, true, JUWizardStyles.Flexible);
            }

            if (serializedReloadAnimation.ApplyModifiedProperties())
            {
                hasItemChanges = true;
                SceneView.RepaintAll();
            }
        }

        private void AddReloadAnimation()
        {
            int undoGroup = BeginUndoGroup("Add Reload Animation");
            JUProfileReport report = new JUProfileReport();

            JUItemSetupUtility.AddReloadAnimation(item, ActiveProfile, report);

            Undo.CollapseUndoOperations(undoGroup);
            hasItemChanges = true;
            ShowReport("Reload animation added", report);
        }
        #endregion

        #region BATCH SETUP TAB
        private void DrawBatchSetupTab()
        {
            JUWizardStyles.DrawSectionHeader("Items");
            EditorGUILayout.LabelField(BatchSetupDescription, EditorStyles.wordWrappedMiniLabel, JUWizardStyles.Flexible);
            GUILayout.Space(4);

            List<GameObject> droppedSources = JUItemBatchUtility.DrawDropArea();
            if (droppedSources.Count > 0) RunAndExitGUI(() => AddBatchSources(droppedSources));

            DrawBatchSources();

            JUWizardStyles.DrawSectionHeader("New Prefabs");
            DrawOutputFolder();

            GUIContent forwardAxisContent = new GUIContent("Model Forward Axis", "The model axis that points to the muzzle or to the blade tip.");
            modelForwardAxis = (JUModelForwardAxis)EditorGUILayout.EnumPopup(forwardAxisContent, modelForwardAxis, JUWizardStyles.Flexible);

            GUIContent existingPrefabContent = new GUIContent("Existing Prefabs", "What happens when the output folder already has a prefab with the model name.");
            existingPrefabAction = (JUExistingPrefabAction)EditorGUILayout.EnumPopup(existingPrefabContent, existingPrefabAction, JUWizardStyles.Flexible);

            IsRemovingDisabledScripts = EditorGUILayout.Toggle(RemoveDisabledScriptsContent, IsRemovingDisabledScripts, JUWizardStyles.Flexible);
        }

        private void DrawBatchSources()
        {
            int removeIndex = -1;

            for (int i = 0; i < batchSources.Count; i++)
            {
                GameObject source = batchSources[i];

                EditorGUILayout.BeginHorizontal();

                EditorGUI.BeginDisabledGroup(true);
                EditorGUILayout.ObjectField(source, typeof(GameObject), false, JUWizardStyles.Flexible);
                EditorGUI.EndDisabledGroup();

                EditorGUILayout.LabelField(source != null && JUItemBatchUtility.IsItemPrefab(source) ? "Update" : "New Prefab", EditorStyles.miniLabel, GUILayout.Width(66));
                if (GUILayout.Button("Remove", EditorStyles.miniButton, GUILayout.Width(60))) removeIndex = i;

                EditorGUILayout.EndHorizontal();
            }

            if (removeIndex >= 0) RunAndExitGUI(() => batchSources.RemoveAt(removeIndex));
            if (batchSources.Count == 0) return;

            EditorGUILayout.BeginHorizontal();
            GUILayout.FlexibleSpace();

            if (GUILayout.Button("Clear List", EditorStyles.miniButton)) RunAndExitGUI(batchSources.Clear);

            EditorGUILayout.EndHorizontal();
        }

        private void DrawOutputFolder()
        {
            EditorGUILayout.BeginHorizontal();
            batchOutputFolder = EditorGUILayout.TextField("Output Folder", batchOutputFolder, JUWizardStyles.Flexible);

            if (GUILayout.Button("Browse", EditorStyles.miniButton, GUILayout.Width(60))) RunAndExitGUI(BrowseOutputFolder);

            EditorGUILayout.EndHorizontal();

            if (!AssetDatabase.IsValidFolder(batchOutputFolder))
            {
                JUWizardStyles.DrawNotice("The output folder must be a folder inside the project Assets.", MessageType.Warning);
            }
        }

        private void BrowseOutputFolder()
        {
            string selectedFolder = EditorUtility.OpenFolderPanel("Output Folder", batchOutputFolder, string.Empty);
            if (string.IsNullOrEmpty(selectedFolder)) return;

            string projectFolder = FileUtil.GetProjectRelativePath(selectedFolder);

            if (AssetDatabase.IsValidFolder(projectFolder))
            {
                batchOutputFolder = projectFolder;
            }
            else
            {
                ShowMessage("The output folder must be a folder inside the project Assets.", MessageType.Warning);
            }
        }

        private void AddBatchSources(List<GameObject> droppedSources)
        {
            foreach (GameObject source in droppedSources)
            {
                if (!batchSources.Contains(source)) batchSources.Add(source);
            }
        }

        private void ProcessBatch()
        {
            int prefabsToUpdate = JUItemBatchUtility.CountPrefabsToUpdate(batchSources, batchOutputFolder, existingPrefabAction);

            if (prefabsToUpdate > 0)
            {
                string message = $"{prefabsToUpdate} item prefab(s) will be changed in place with the current profile settings. This can't be undone. Do you want to continue?";
                if (!EditorUtility.DisplayDialog("Batch Item Setup", message, "Continue", "Cancel")) return;
            }

            JUProfileReport report = JUItemBatchUtility.ProcessItems(batchSources, ActiveProfile, batchOutputFolder, modelForwardAxis, existingPrefabAction, IsRemovingDisabledScripts);
            batchSources.Clear();

            ShowReport("Batch setup finished", report);
        }
        #endregion

        #region POINTS
        private List<JUItemPoint> GetAvailablePoints(JUItemPoint[] candidatePoints)
        {
            List<JUItemPoint> points = new List<JUItemPoint>();

            foreach (JUItemPoint point in candidatePoints)
            {
                if (IsPointAvailable(point)) points.Add(point);
            }

            return points;
        }

        private bool IsPointAvailable(JUItemPoint point)
        {
            JUWeaponReloadAnimation reloadAnimation = item.GetComponent<JUWeaponReloadAnimation>();
            bool isWeapon = item.GetComponent<Weapon>() != null;

            switch (point)
            {
                case JUItemPoint.ShootPosition:
                    return isWeapon;
                case JUItemPoint.OppositeHand:
                    return item.GetComponent<JUHoldableItem>() != null;
                case JUItemPoint.BulletShell:
                    GameObject bulletShellPrefab = ActiveProfile.BulletShellPrefab;
                    return JUItemPointUtility.GetBulletShell(item) != null || (isWeapon && bulletShellPrefab != null && bulletShellPrefab.GetComponent<ParticleSystem>() != null);
                case JUItemPoint.MagazineHand:
                    return reloadAnimation != null && reloadAnimation.Magazine != null;
                case JUItemPoint.SlideHand:
                    return reloadAnimation != null && reloadAnimation.Slide != null;
                case JUItemPoint.Damager:
                    return item.GetComponent<MeleeWeapon>() != null;
                case JUItemPoint.SwordTrailStart:
                case JUItemPoint.SwordTrailEnd:
                    return JUItemPointUtility.GetSwordTrail(item) != null;
                default:
                    return false;
            }
        }

        private void SelectPoint(JUItemPoint point)
        {
            selectedPoint = point;
            Tools.hidden = point != JUItemPoint.None;
            SceneView.RepaintAll();
        }

        private void ReleasePoint()
        {
            if (selectedPoint != JUItemPoint.None) SelectPoint(JUItemPoint.None);
        }

        private void CreatePoint(JUItemPoint point)
        {
            int undoGroup = BeginUndoGroup("Create Item Point");
            JUProfileReport report = JUItemSetupUtility.CreatePoint(item, point, ActiveProfile);
            Undo.CollapseUndoOperations(undoGroup);

            hasItemChanges = true;
            if (JUItemPointUtility.TryGetPointPose(item, point, out _)) SelectPoint(point);
            if (report.Warnings.Count > 0) ShowReport("Point created", report);
        }

        private void SetPointPose(JUItemPoint point, Pose localPose)
        {
            if (JUItemPointUtility.IsTrailPoint(point))
            {
                JUSwordTrail swordTrail = JUItemPointUtility.GetSwordTrail(item);
                if (swordTrail != null) JUItemPointUtility.SetTrailPoint(item, swordTrail, point, localPose.position);
            }
            else
            {
                Transform pointTransform = JUItemPointUtility.GetPointTransform(item, point);
                if (pointTransform == null) return;

                Undo.RecordObject(pointTransform, "Move Item Point");
                JUItemPointUtility.SetLocalPose(item.transform, pointTransform, localPose);
                PrefabUtility.RecordPrefabInstancePropertyModifications(pointTransform);
            }

            hasItemChanges = true;
            SceneView.RepaintAll();
        }

        private void FrameItem()
        {
            SceneView sceneView = SceneView.lastActiveSceneView;
            if (sceneView == null) return;

            Bounds localBounds = JUItemPointUtility.GetLocalBounds(item);
            Vector3 worldCenter = item.transform.TransformPoint(localBounds.center);
            float worldSize = item.transform.TransformVector(localBounds.size).magnitude;

            sceneView.Frame(new Bounds(worldCenter, Vector3.one * worldSize), false);
        }
        #endregion

        #region PROFILE MANAGEMENT
        protected override ScriptableObject CreateDefaultProfile()
        {
            JUItemSetupProfile profile = CreateInstance<JUItemSetupProfile>();
            profile.ResetToDefaults();

            return profile;
        }

        protected override int UpdateDefaultVariables()
        {
            return ProfileSession.GetWorkingProfile<JUItemSetupProfile>().UpdateDefaultVariables();
        }

        private void ApplyPreset(int presetIndex)
        {
            JUProfileReport report = null;
            EditProfile("Apply Preset", () => report = JUItemSetupUtility.ApplyPreset(ActiveProfile, presetIndex));

            ShowReport($"{JUItemPresets.Names[presetIndex]} preset loaded", report);
        }

        private void ResetActiveProfile()
        {
            if (!EditorUtility.DisplayDialog("Reset To Defaults", "Reset every script, value and position of this profile?", "Reset", "Cancel")) return;

            EditProfile("Reset Item Setup Profile", ActiveProfile.ResetToDefaults);
        }

        private void ReadSettingsFromItem()
        {
            JUProfileReport report = null;
            EditProfile("Read Settings From Item", () => report = JUItemSetupUtility.CaptureItem(item, ActiveProfile, includeItemPoints: true));

            ShowReport("Settings read from item", report);
        }

        private void SaveItemToProfile(bool isNewProfile)
        {
            ReleasePoint();

            JUProfileReport report = null;
            EditProfile("Save Item Positions", () => report = JUItemSetupUtility.CapturePositions(item, ActiveProfile));

            bool isSaved = isNewProfile ? SaveProfileAsNew() : SaveProfile();
            if (isSaved) hasItemChanges = false;

            if (report.Warnings.Count > 0) ShowReport("Positions saved", report);
        }
        #endregion

        #region ITEM ACTIONS
        private void SetupItem()
        {
            bool hadItemScript = HasItemScript;
            int undoGroup = BeginUndoGroup(hadItemScript ? "Apply Item Setup Profile" : "Setup Item");
            List<string> forwardAxisWarnings = new List<string>();

            if (!hadItemScript) item = JUItemSetupUtility.ApplyModelForwardAxis(item, modelForwardAxis, forwardAxisWarnings);

            JUProfileReport report = JUItemSetupUtility.SetupItem(item, ActiveProfile, IsRemovingDisabledScripts);
            report.Warnings.InsertRange(0, forwardAxisWarnings);

            Undo.CollapseUndoOperations(undoGroup);
            Selection.activeGameObject = item;

            ShowReport(report.ItemCount > 0 ? "Item set up" : "Item not set up", report);
        }
        #endregion

        #region SCENE VIEW
        protected override void OnWindowHidden()
        {
            ReleasePoint();
        }

        protected override void OnSceneGUI(SceneView sceneView)
        {
            if (item == null || !IsEditingPoints)
            {
                ReleasePoint();
                return;
            }

            if (SelectedTab == Tab.ReloadAnimation) DrawReloadPreview();

            List<JUItemPoint> points = GetAvailablePoints(CurrentPoints);
            if (!points.Contains(selectedPoint)) ReleasePoint();

            JUItemPoint clickedPoint = selectedPoint;
            bool hasMovedPoint = JUItemSceneHandles.DrawPoints(item, points, ref clickedPoint);

            if (clickedPoint != selectedPoint)
            {
                SelectPoint(clickedPoint);
                Repaint();
            }

            if (hasMovedPoint)
            {
                hasItemChanges = true;
                Repaint();
            }
        }

        private void DrawReloadPreview()
        {
            JUWeaponReloadAnimation reloadAnimation = item.GetComponent<JUWeaponReloadAnimation>();
            if (!isReloadPreviewEnabled || reloadAnimation == null) return;

            JUItemSceneHandles.DrawReloadPreview(item, reloadAnimation, reloadPreviewTime, reloadPreviewLength);
        }
        #endregion
    }
}

#endif

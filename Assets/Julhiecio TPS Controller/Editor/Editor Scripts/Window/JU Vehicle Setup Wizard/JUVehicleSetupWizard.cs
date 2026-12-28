#if UNITY_EDITOR

using System;
using System.Collections.Generic;
using JUTPS.VehicleSystem;
using UnityEditor;
using UnityEngine;

namespace JUTPSEditor
{
#if UNITY_6000_5_OR_NEWER
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
#endif
    public partial class JUVehicleSetupWizard : JUSetupWizardCore
    {
        private enum Tab { VehicleSetup, Wheels, DriverIK, Abilities, AIVehicleSetup }

        private const string VehicleAreaUndoName = "Edit Vehicle Area";
        private const float MaxForkAngle = 80;

        private static readonly string[] VehicleTabNames = { "Vehicle Setup", "Wheels", "Driver IK", "Abilities", "AI Vehicle Setup" };
        private static readonly string[] VehicleTabIcons = { JUWizardIcons.VehicleSetupTab, JUWizardIcons.WheelsTab, JUWizardIcons.DriverIKTab, JUWizardIcons.AbilitiesTab, JUWizardIcons.AIVehicleSetupTab };

        [SerializeField] private GameObject vehicle;

        [SerializeField] private bool isBodyExpanded;
        [SerializeField] private bool isPartsExpanded;
        [SerializeField] private bool isInteractionAreaExpanded;
        [SerializeField] private bool isEngineSoundLayersExpanded;
        [SerializeField] private bool hasVehicleChanges;
        [SerializeField] private float steeringPreview;
        [SerializeField] private float suspensionPreview;

        private JUVehicleScenePoint selectedPoint;
        private SerializedObject serializedProfile;

        protected override string WizardTitle => "Vehicle Setup Wizard";
        protected override string WizardDescription => "Set up JU TPS cars, motorcycles, bicycles and hover vehicles, generate their wheel colliders and save every setting in reusable profiles.";
        protected override string[] TabNames => VehicleTabNames;
        protected override string[] TabIcons => VehicleTabIcons;
        protected override string DefaultProfileName => vehicle != null ? vehicle.name + " Vehicle Profile" : "Vehicle Setup Profile";
        protected override string ProfilesFolderName => "Vehicle Default Profiles";

        private Tab SelectedTab => (Tab)CurrentTab;
        private JUVehicleSetupProfile ActiveProfile => (JUVehicleSetupProfile)WorkingProfile;
        private JUVehicle VehicleController => vehicle != null ? vehicle.GetComponent<JUVehicle>() : null;
        private bool HasController => VehicleController != null;

        private SerializedObject SerializedProfile
        {
            get
            {
                if (serializedProfile == null || serializedProfile.targetObject != ActiveProfile)
                {
                    serializedProfile = new SerializedObject(ActiveProfile);
                }

                return serializedProfile;
            }
        }

        [MenuItem("Window/JUTPS Tools/Vehicle Setup Wizard")]
        public static void Open()
        {
            JUVehicleSetupWizard window = GetWindow<JUVehicleSetupWizard>("Vehicle Wizard");
            window.minSize = new Vector2(460, 520);
        }

        protected override void OnDisable()
        {
            base.OnDisable();
            ReleasePoint();
        }

        private void OnSelectionChange()
        {
            Repaint();
        }

        #region LAYOUT
        protected override void DrawSelection()
        {
            EditorGUI.BeginChangeCheck();
            GameObject selectedVehicle = (GameObject)EditorGUILayout.ObjectField("Vehicle", vehicle, typeof(GameObject), true, JUWizardStyles.Flexible);

            if (EditorGUI.EndChangeCheck()) RunAndExitGUI(() => SelectVehicle(selectedVehicle));

            DrawProfileField<JUVehicleSetupProfile>();
        }

        private void SelectVehicle(GameObject selectedVehicle)
        {
            ReleasePoint();
            hasVehicleChanges = false;
            ClearMessage();

            vehicle = OpenSelectedObject(selectedVehicle, modelHint: string.Empty);
        }

        protected override void DrawCurrentTab()
        {
            switch (SelectedTab)
            {
                case Tab.VehicleSetup:
                    DrawVehicleSetupTab();
                    break;
                case Tab.Wheels:
                    DrawWheelsTab();
                    break;
                case Tab.DriverIK:
                    DrawDriverIKTab();
                    break;
                case Tab.Abilities:
                    DrawAbilitiesTab();
                    break;
                case Tab.AIVehicleSetup:
                    DrawAIVehicleSetupTab();
                    break;
            }
        }

        protected override void DrawFooterContent()
        {
            DrawControllerNotice();

            switch (SelectedTab)
            {
                case Tab.VehicleSetup:
                    DrawFooterButton(HasController ? "Apply Profile To Vehicle" : "Setup Vehicle", GetVehicleWaitingLabel(), SetupVehicle);
                    break;
                case Tab.Wheels:
                    DrawFooterButton("Generate Wheel Colliders", GetVehicleWaitingLabel() ?? GetWheelsWaitingLabel(), GenerateWheelColliders);
                    break;
                case Tab.DriverIK:
                    DrawFooterButton("Apply Driver IK To Vehicle", GetControllerWaitingLabel(), () => ApplyCategory(JUModuleCategory.VehicleDriver, "Apply Driver IK", "Driver IK applied"));
                    break;
                case Tab.Abilities:
                    DrawFooterButton("Apply Abilities To Vehicle", GetControllerWaitingLabel(), () => ApplyCategory(JUModuleCategory.VehicleAbility, "Apply Vehicle Abilities", "Abilities applied"));
                    break;
                case Tab.AIVehicleSetup:
                    DrawFooterButton("Apply AI To Vehicle", GetControllerWaitingLabel(), () => ApplyCategory(JUModuleCategory.VehicleAI, "Apply Vehicle AI", "AI applied"));
                    break;
            }
        }

        protected override void OnTabChanged()
        {
            ReleasePoint();
        }

        protected override void OnWorkingProfileChanged()
        {
            serializedProfile = null;
        }

        private void DrawControllerNotice()
        {
            JUVehicle vehicleController = VehicleController;
            if (vehicleController == null || vehicleController.GetType().FullName == ActiveProfile.ControllerTypeName) return;

            string controllerName = JUVehicleModuleCatalog.GetDisplayName(ActiveProfile.ControllerTypeName);
            JUWizardStyles.DrawNotice($"'{vehicle.name}' uses {vehicleController.GetType().Name}. Setting it up with this profile replaces it with {controllerName}.", MessageType.Warning);
        }

        private string GetVehicleWaitingLabel()
        {
            return vehicle == null ? "Select a Vehicle" : null;
        }

        private string GetControllerWaitingLabel()
        {
            return GetVehicleWaitingLabel() ?? (HasController ? null : "Set Up the Vehicle First");
        }

        private string GetWheelsWaitingLabel()
        {
            if (!ActiveProfile.HasWheels) return "Hover Vehicles Have No Wheels";
            if (ActiveProfile.Wheels.Count == 0) return "No Wheels In The Profile";

            return null;
        }

        private void DrawVehicleModuleList(JUModuleCategory category)
        {
            DrawModuleList(ActiveProfile, ActiveProfile.Modules, category, () => JUVehicleSetupProfileEditor.DrawMissingDefaultScripts(ActiveProfile, category));
        }

        private void DrawProblems(List<string> problems)
        {
            if (problems.Count > 0) JUWizardStyles.DrawNotice(string.Join("\n", problems), MessageType.Warning);
        }
        #endregion

        #region VEHICLE SETUP TAB
        private void DrawVehicleSetupTab()
        {
            GUIContent readContent = JUWizardIcons.Content(JUWizardIcons.ReadSettingsFromVehicle, "Read Settings From Vehicle", "Copies the vehicle type, scripts, wheels, parts, steering pivot, visual suspension and driver points of the selected vehicle into the profile.");
            DrawProfileOptions(readContent, HasController, ReadSettingsFromVehicle, "Restores the default scripts and values and removes the saved wheels, parts, steering pivot, visual suspension and driver points.", ResetActiveProfile);

            if (vehicle != null) DrawProblems(JUVehicleSetupValidation.FindProblems(new JUVehicleParts(vehicle, ActiveProfile), ActiveProfile));

            JUWizardStyles.DrawSectionHeader("Vehicle Type");
            DrawVehicleType();

            isBodyExpanded = JUWizardStyles.DrawFoldoutSection("Rigidbody", isBodyExpanded);
            if (isBodyExpanded) DrawProfileProperty("Body");

            isPartsExpanded = JUWizardStyles.DrawFoldoutSection("Vehicle Parts", isPartsExpanded);
            if (isPartsExpanded) DrawVehicleParts();

            isInteractionAreaExpanded = JUWizardStyles.DrawFoldoutSection("Interaction Area", isInteractionAreaExpanded);
            if (isInteractionAreaExpanded) DrawInteractionArea();

            JUWizardStyles.DrawSectionHeader("Vehicle Settings");
            DrawVehicleModuleList(JUModuleCategory.Vehicle);

            if (ActiveProfile.IsModuleEnabled(JUVehicleModuleCatalog.EngineSoundType))
            {
                isEngineSoundLayersExpanded = JUWizardStyles.DrawFoldoutSection("Engine Sound Layers", isEngineSoundLayersExpanded);
                if (isEngineSoundLayersExpanded) DrawProfileProperty("EngineSoundLayers");
            }

            if (hasVehicleChanges) DrawVehicleSaveOptions();
        }

        private void DrawVehicleType()
        {
            EditorGUI.BeginChangeCheck();
            JUVehicleType vehicleType = (JUVehicleType)EditorGUILayout.Popup("Vehicle Type", (int)ActiveProfile.VehicleType, JUVehicleModuleCatalog.VehicleTypeNames, JUWizardStyles.Flexible);

            if (EditorGUI.EndChangeCheck()) RunAndExitGUI(() => ChangeVehicleType(vehicleType));

            EditorGUILayout.LabelField(JUVehicleModuleCatalog.VehicleTypeDescriptions[(int)ActiveProfile.VehicleType], EditorStyles.wordWrappedMiniLabel, JUWizardStyles.Flexible);
        }

        private void DrawVehicleParts()
        {
            JUVehiclePartPaths parts = ActiveProfile.Parts;

            DrawPartField(ActiveProfile.IsTwoWheeler ? "Handlebar" : "Steering Wheel", parts.SteeringWheel, partPath => parts.SteeringWheel = partPath);

            if (ActiveProfile.VehicleType == JUVehicleType.Bicycle)
            {
                DrawPartField("Pedal Bar", parts.PedalBar, partPath => parts.PedalBar = partPath);
                DrawPartField("Left Pedal", parts.LeftPedal, partPath => parts.LeftPedal = partPath);
                DrawPartField("Right Pedal", parts.RightPedal, partPath => parts.RightPedal = partPath);
            }

            if (ActiveProfile.IsTwoWheeler)
            {
                DrawPartField("Tail Strike", parts.TailStrike, partPath => parts.TailStrike = partPath);
                DrawPartField("Wheelie Visual Pivot", parts.WheelieVisualPivot, partPath => parts.WheelieVisualPivot = partPath);
            }

            EditorGUI.BeginDisabledGroup(vehicle == null);
            if (GUILayout.Button("Detect Parts By Name", JUWizardStyles.Flexible)) RunAndExitGUI(DetectParts);
            EditorGUI.EndDisabledGroup();
        }

        private void DrawPartField(string label, string partPath, Action<string> setPartPath, string tooltip = null)
        {
            GUIContent labelContent = new GUIContent(label, tooltip);

            if (vehicle == null)
            {
                EditorGUILayout.LabelField(labelContent, new GUIContent(string.IsNullOrEmpty(partPath) ? "None" : partPath), JUWizardStyles.Flexible);
                return;
            }

            Transform part = JUVehicleStructureUtility.FindPart(vehicle.transform, partPath);

            EditorGUI.BeginChangeCheck();
            Transform selectedPart = (Transform)EditorGUILayout.ObjectField(labelContent, part, typeof(Transform), true, JUWizardStyles.Flexible);

            if (EditorGUI.EndChangeCheck() && TryGetPartPath(selectedPart, partPath, out string selectedPath))
            {
                EditProfile("Change Vehicle Part", () => setPartPath(selectedPath));
            }

            DrawMissingPathLabel(part, partPath);
        }

        private bool TryGetPartPath(Transform part, string currentPath, out string partPath)
        {
            partPath = string.Empty;
            if (part == null) return true;

            if (!JUHierarchyPathUtility.IsChildPart(vehicle.transform, part))
            {
                ShowMessage($"'{part.name}' is not a child of '{vehicle.name}'.", MessageType.Warning);
                return false;
            }

            Transform pivotContent = JUVehicleStructureUtility.GetPivotContent(part);
            partPath = JUVehicleStructureUtility.GetSavedPartPath(vehicle.transform, pivotContent != null ? pivotContent : part, new[] { currentPath });

            return true;
        }

        private static void DrawMissingPathLabel(Transform part, string partPath)
        {
            if (part != null || string.IsNullOrEmpty(partPath)) return;

            EditorGUILayout.LabelField($"'{partPath}' was not found on this vehicle.", EditorStyles.miniLabel, JUWizardStyles.Flexible);
        }

        private void DrawInteractionArea()
        {
            JUInteractionAreaData interactionArea = ActiveProfile.InteractionArea;

            if (interactionArea.HasData)
            {
                EditorGUI.BeginChangeCheck();
                Vector3 center = EditorGUILayout.Vector3Field("Center", interactionArea.Center, JUWizardStyles.Flexible);
                Vector3 size = EditorGUILayout.Vector3Field("Size", interactionArea.Size, JUWizardStyles.Flexible);

                if (EditorGUI.EndChangeCheck()) EditProfile(VehicleAreaUndoName, () => SetInteractionArea(interactionArea, center, size));
            }
            else
            {
                EditorGUILayout.LabelField("The area that lets characters enter the vehicle fits the vehicle size when it is created.", EditorStyles.wordWrappedMiniLabel, JUWizardStyles.Flexible);
            }

            EditorGUILayout.LabelField("Resize the area with the box handles in the Scene view.", EditorStyles.wordWrappedMiniLabel, JUWizardStyles.Flexible);

            EditorGUI.BeginDisabledGroup(vehicle == null);
            if (GUILayout.Button("Fit To Vehicle", JUWizardStyles.Flexible)) RunAndExitGUI(FitInteractionArea);
            EditorGUI.EndDisabledGroup();
        }

        private static void SetInteractionArea(JUInteractionAreaData interactionArea, Vector3 center, Vector3 size)
        {
            interactionArea.Center = center;
            interactionArea.Size = size;
            interactionArea.HasData = true;
        }
        #endregion

        #region WHEELS TAB
        private void DrawWheelsTab()
        {
            if (!ActiveProfile.HasWheels)
            {
                JUWizardStyles.DrawNotice("Hover vehicles have no wheels. Change the vehicle type in the Vehicle Setup tab to set up wheels.", MessageType.Info);
                return;
            }

            if (vehicle != null) DrawProblems(JUVehicleSetupValidation.FindWheelProblems(new JUVehicleParts(vehicle, ActiveProfile), ActiveProfile));

            JUWizardStyles.DrawSectionHeader("Wheels");
            DrawWheelDetection();
            DrawWheelList();

            if (ActiveProfile.IsTwoWheeler)
            {
                JUWizardStyles.DrawSectionHeader("Front Wheel Steering");
                DrawFrontWheelSteering();

                JUWizardStyles.DrawSectionHeader("Visual Suspension");
                DrawVisualSuspension();
            }

            JUWizardStyles.DrawSectionHeader(ActiveProfile.IsTwoWheeler ? "Front And Back Wheel" : "Axles");
            DrawAxles();

            JUWizardStyles.DrawSectionHeader("Wheel Colliders");
            DrawProfileProperty("WheelColliders");
        }

        private void DrawWheelDetection()
        {
            EditorGUILayout.BeginHorizontal();
            EditorGUI.BeginDisabledGroup(vehicle == null);

            GUIContent detectContent = new GUIContent("Detect Wheels By Name", "Finds the wheels by common wheel names and sorts them into axles by their positions.");
            if (GUILayout.Button(detectContent, JUWizardStyles.Flexible)) RunAndExitGUI(DetectWheels);

            EditorGUI.BeginDisabledGroup(Selection.transforms.Length == 0);

            GUIContent selectedContent = new GUIContent($"Use Selected Objects [{Selection.transforms.Length}]", "Uses the objects selected in the Hierarchy as the wheels.");
            if (GUILayout.Button(selectedContent, JUWizardStyles.Flexible)) RunAndExitGUI(UseSelectedWheels);

            EditorGUI.EndDisabledGroup();
            EditorGUI.EndDisabledGroup();
            EditorGUILayout.EndHorizontal();
        }

        private void DrawWheelList()
        {
            List<JUWheelEntry> wheels = ActiveProfile.Wheels;
            bool isTwoWheeler = ActiveProfile.IsTwoWheeler;
            int axleCount = ActiveProfile.AxleCount;
            JUWheelEntry wheelToRemove = null;

            string[] axleNames = new string[axleCount + 1];
            int[] axleIndexes = new int[axleCount + 1];

            for (int i = 0; i <= axleCount; i++)
            {
                axleNames[i] = i == axleCount ? "New Axle" : JUVehicleWheelUtility.GetAxleName(i, axleCount, isTwoWheeler);
                axleIndexes[i] = i;
            }

            GUILayout.Space(4);

            foreach (JUWheelEntry wheel in wheels)
            {
                EditorGUILayout.BeginHorizontal();

                Transform wheelMesh = DrawWheelMeshField(wheel);

                EditorGUI.BeginChangeCheck();
                int axleIndex = EditorGUILayout.IntPopup(wheel.AxleIndex, axleNames, axleIndexes, GUILayout.Width(80));
                JUWheelSide side = isTwoWheeler ? wheel.Side : (JUWheelSide)EditorGUILayout.EnumPopup(wheel.Side, GUILayout.Width(62));

                if (EditorGUI.EndChangeCheck()) EditProfile("Edit Wheel", () => SetWheelPlace(wheel, axleIndex, side));

                if (GUILayout.Button(JUWizardIcons.Content(JUWizardIcons.RemoveWheel, string.Empty, "Remove this wheel."), EditorStyles.miniButton, GUILayout.Width(24)))
                {
                    wheelToRemove = wheel;
                }

                EditorGUILayout.EndHorizontal();
                DrawMissingPathLabel(wheelMesh, wheel.Path);
            }

            if (wheels.Count == 0)
            {
                EditorGUILayout.LabelField("No wheels yet. Detect them by name, use the selected objects or add them one by one.", EditorStyles.wordWrappedMiniLabel, JUWizardStyles.Flexible);
            }

            if (wheelToRemove != null) RunAndExitGUI(() => EditProfile("Remove Wheel", () => wheels.Remove(wheelToRemove)));

            EditorGUILayout.BeginHorizontal();
            GUILayout.FlexibleSpace();

            if (GUILayout.Button("Add Wheel", EditorStyles.miniButton))
            {
                JUWheelEntry newWheel = new JUWheelEntry { Path = string.Empty, AxleIndex = Mathf.Max(axleCount - 1, 0), Side = isTwoWheeler ? JUWheelSide.Center : JUWheelSide.Left };
                RunAndExitGUI(() => EditProfile("Add Wheel", () => wheels.Add(newWheel)));
            }

            EditorGUILayout.EndHorizontal();
        }

        private void DrawFrontWheelSteering()
        {
            EditorGUILayout.LabelField("The motorcycle controller turns the front wheel only through its parent, so the front wheel has to be inside the handlebar pivot. Setup Vehicle also does this.", EditorStyles.wordWrappedMiniLabel, JUWizardStyles.Flexible);

            string waitingLabel = GetFrontWheelWaitingLabel();

            EditorGUI.BeginDisabledGroup(waitingLabel != null);

            GUIContent putContent = new GUIContent(waitingLabel ?? "Put Front Wheel In Handlebar", "Moves the front wheel, the hand IKs and the rev pivot inside the handlebar pivot, creating the pivot when it is missing.");
            if (GUILayout.Button(putContent, JUWizardStyles.Flexible)) RunAndExitGUI(PutFrontWheelInHandlebar);

            EditorGUI.EndDisabledGroup();
        }

        private string GetFrontWheelWaitingLabel()
        {
            if (vehicle == null) return "Select a Vehicle";
            if (!JUVehicleSteeringUtility.UsesSteeringPivot(ActiveProfile)) return "Enable JU Vehicle Steer Wheel First";

            JUVehicleParts parts = new JUVehicleParts(vehicle, ActiveProfile);

            if (parts.SteeringWheel == null) return "Assign the Handlebar In Vehicle Parts";
            if (parts.FrontWheel == null) return "No Front Wheel In The Profile";

            bool hasHandsOutside = JUVehicleStructureUtility.FindHandsOutsideSteering(vehicle.GetComponent<JUVehicleCharacterIK>(), ActiveProfile, parts).Count > 0;
            if (JUVehicleSteeringUtility.IsFrontWheelInPivot(parts) && !hasHandsOutside) return "Front Wheel Is Inside The Handlebar";

            return null;
        }

        private void DrawVisualSuspension()
        {
            JUVisualSuspensionData suspensionData = ActiveProfile.VisualSuspension;

            EditorGUILayout.LabelField("Visual Suspension Controller only moves the meshes: the front wheel and the fork slide along the fork axis, and the swingarm turns to follow the back wheel. The physics still come from the wheel colliders. The fork goes inside the handlebar pivot with the front wheel, so both turn with it.", EditorStyles.wordWrappedMiniLabel, JUWizardStyles.Flexible);

            EditorGUI.BeginChangeCheck();
            bool isEnabled = EditorGUILayout.Toggle("Enable Visual Suspension", suspensionData.EnableVisualSuspension, JUWizardStyles.Flexible);

            if (EditorGUI.EndChangeCheck()) EditProfile("Enable Visual Suspension", () => suspensionData.EnableVisualSuspension = isEnabled);

            if (!suspensionData.EnableVisualSuspension) return;

            JUVehiclePartPaths partPaths = ActiveProfile.Parts;

            DrawPartField("Front Fork", partPaths.FrontFork, partPath => partPaths.FrontFork = partPath, "The lower part of the fork, the one that slides with the front wheel. Without it, only the wheel slides.");
            DrawPartField("Swingarm", partPaths.Swingarm, partPath => partPaths.Swingarm = partPath, "Turns around its pivot to follow the back wheel. Without it, the back suspension is skipped.");

            EditorGUI.BeginChangeCheck();
            float maxCompression = EditorGUILayout.FloatField("Max Compression", suspensionData.MaxCompression, JUWizardStyles.Flexible);
            float maxExtension = EditorGUILayout.FloatField("Max Extension", suspensionData.MaxExtension, JUWizardStyles.Flexible);

            if (EditorGUI.EndChangeCheck()) EditProfile("Edit Visual Suspension", () => SetForkTravel(suspensionData, maxCompression, maxExtension));

            if (vehicle == null) return;

            JUVehicleParts parts = new JUVehicleParts(vehicle, ActiveProfile);
            DrawProblems(JUVehicleSetupValidation.FindSuspensionProblems(parts, ActiveProfile));

            GUILayout.Space(4);
            EditorGUILayout.LabelField("Click the fork direction or the swingarm pivot in the Scene view. The fork turns on its red ring and the pivot moves with the move handle. Press Esc to release it.", EditorStyles.wordWrappedMiniLabel, JUWizardStyles.Flexible);

            string setupTooltip = "Puts the fork, the front wheel, the hand IKs and the rev pivot inside the handlebar pivot, creates the fork direction and the swingarm pivot, and sets up the Visual Suspension Controllers.";

            DrawScenePointRow(parts, JUVehicleScenePoint.ForkDirection, SetupVisualSuspension, setupTooltip);
            if (parts.Swingarm != null) DrawScenePointRow(parts, JUVehicleScenePoint.SwingarmPivot, SetupVisualSuspension, setupTooltip);

            EditorGUI.BeginChangeCheck();
            GUIContent previewContent = new GUIContent("Suspension Preview", "Moves a copy of the wheels, the fork and the swingarm like in game. -1 is fully extended and 1 is fully compressed.");
            suspensionPreview = EditorGUILayout.Slider(previewContent, suspensionPreview, -1, 1, JUWizardStyles.Flexible);

            if (EditorGUI.EndChangeCheck()) SceneView.RepaintAll();

            DrawSelectedSuspensionPoint(parts);

            string waitingLabel = GetSuspensionWaitingLabel(parts);

            EditorGUI.BeginDisabledGroup(waitingLabel != null);
            if (GUILayout.Button(new GUIContent(waitingLabel ?? "Setup Visual Suspension", setupTooltip), JUWizardStyles.Flexible)) RunAndExitGUI(SetupVisualSuspension);
            EditorGUI.EndDisabledGroup();

            if (hasVehicleChanges) DrawVehicleSaveOptions();
        }

        private static void SetForkTravel(JUVisualSuspensionData suspensionData, float maxCompression, float maxExtension)
        {
            suspensionData.MaxCompression = Mathf.Max(0, maxCompression);
            suspensionData.MaxExtension = Mathf.Max(0, maxExtension);
        }

        private static string GetSuspensionWaitingLabel(JUVehicleParts parts)
        {
            if (parts.FrontWheel == null) return "No Front Wheel In The Profile";

            return parts.FrontWheel.Collider == null ? "Generate the Wheel Colliders First" : null;
        }

        private void DrawSelectedSuspensionPoint(JUVehicleParts parts)
        {
            Transform target = JUVehicleSceneHandles.IsSuspensionPoint(selectedPoint) ? JUVehicleSceneHandles.GetSceneTarget(parts, selectedPoint) : null;
            if (target == null) return;

            JUWizardStyles.DrawSectionHeader(JUVehicleSceneHandles.GetScenePointName(selectedPoint));

            if (selectedPoint == JUVehicleScenePoint.ForkDirection)
            {
                DrawForkDirectionFields(parts, target);
            }
            else
            {
                DrawSwingarmPivotFields(parts, target);
            }
        }

        private void DrawForkDirectionFields(JUVehicleParts parts, Transform forkDirection)
        {
            EditorGUI.BeginChangeCheck();
            GUIContent angleContent = new GUIContent("Fork Angle", "Tilt of the fork from the vehicle up axis. Positive tilts the top of the fork back, to the rider.");
            float forkAngle = EditorGUILayout.Slider(angleContent, JUVehicleSuspensionUtility.GetForkAngle(parts, forkDirection), -MaxForkAngle, MaxForkAngle, JUWizardStyles.Flexible);

            if (EditorGUI.EndChangeCheck()) EditScenePoint(() => JUVehicleSuspensionUtility.SetForkAngle(parts, forkDirection, forkAngle));

            EditorGUILayout.BeginHorizontal();
            GUILayout.FlexibleSpace();

            GUIContent steeringAxisContent = JUWizardIcons.Content(JUWizardIcons.DetectSteeringAxis, "Use Steering Axis", "Turns the fork to the axis of the handlebar pivot, like on most motorcycles.");
            if (GUILayout.Button(steeringAxisContent, EditorStyles.miniButton)) RunAndExitGUI(() => UseSteeringAxisOnFork(parts, forkDirection));

            EditorGUILayout.EndHorizontal();
        }

        private void DrawSwingarmPivotFields(JUVehicleParts parts, Transform swingarmPivot)
        {
            EditorGUI.BeginChangeCheck();
            Vector3 localPosition = EditorGUILayout.Vector3Field("Local Position", swingarmPivot.localPosition, JUWizardStyles.Flexible);

            if (EditorGUI.EndChangeCheck()) EditScenePoint(() => JUVehicleSuspensionUtility.MoveSwingarmPivot(parts, swingarmPivot.parent.TransformPoint(localPosition)));

            EditorGUILayout.BeginHorizontal();
            GUILayout.FlexibleSpace();

            GUIContent resetContent = JUWizardIcons.Content(JUWizardIcons.ResetToDefaults, "Reset To Auto", "Places the pivot again at the end of the swingarm far from the back wheel.");
            if (GUILayout.Button(resetContent, EditorStyles.miniButton)) RunAndExitGUI(() => ResetSwingarmPivot(parts));

            EditorGUILayout.EndHorizontal();
        }

        private void UseSteeringAxisOnFork(JUVehicleParts parts, Transform forkDirection)
        {
            EditScenePoint(() => JUVehicleSuspensionUtility.SetForkAxis(parts, forkDirection, JUVehicleSuspensionUtility.GetAutoForkAxis(parts, ActiveProfile)));
        }

        private void ResetSwingarmPivot(JUVehicleParts parts)
        {
            EditScenePoint(() => JUVehicleSuspensionUtility.MoveSwingarmPivot(parts, JUVehicleSuspensionUtility.GetAutoSwingarmPivotPosition(parts)));
        }

        private void SetWheelPlace(JUWheelEntry wheel, int axleIndex, JUWheelSide side)
        {
            wheel.AxleIndex = axleIndex;
            wheel.Side = side;
            ActiveProfile.GetAxle(axleIndex);
        }

        private Transform DrawWheelMeshField(JUWheelEntry wheel)
        {
            if (vehicle == null)
            {
                EditorGUILayout.LabelField(string.IsNullOrEmpty(wheel.Path) ? "None" : wheel.Path, JUWizardStyles.Flexible);
                return null;
            }

            Transform wheelMesh = JUVehicleStructureUtility.FindPart(vehicle.transform, wheel.Path);

            EditorGUI.BeginChangeCheck();
            Transform selectedMesh = (Transform)EditorGUILayout.ObjectField(wheelMesh, typeof(Transform), true, JUWizardStyles.Flexible);

            if (EditorGUI.EndChangeCheck() && TryGetPartPath(selectedMesh, wheel.Path, out string selectedPath))
            {
                EditProfile("Change Wheel", () => wheel.Path = selectedPath);
            }

            return wheelMesh;
        }

        private void DrawAxles()
        {
            int axleCount = ActiveProfile.Wheels.Count > 0 ? ActiveProfile.AxleCount : ActiveProfile.Axles.Count;

            SerializedObject serializedObject = SerializedProfile;
            serializedObject.Update();

            SerializedProperty axles = serializedObject.FindProperty("Axles");

            for (int i = 0; i < axleCount && i < axles.arraySize; i++)
            {
                EditorGUILayout.LabelField(JUVehicleWheelUtility.GetAxleName(i, axleCount, ActiveProfile.IsTwoWheeler), EditorStyles.boldLabel);
                DrawChildProperties(axles.GetArrayElementAtIndex(i));
            }

            serializedObject.ApplyModifiedProperties();
        }
        #endregion

        #region DRIVER IK TAB
        private void DrawDriverIKTab()
        {
            if (vehicle == null)
            {
                JUWizardStyles.DrawNotice("Select a vehicle to edit its steering pivot and driver points in the Scene view.", MessageType.Info);
            }
            else
            {
                JUVehicleParts parts = new JUVehicleParts(vehicle, ActiveProfile);

                JUWizardStyles.DrawSectionHeader(ActiveProfile.IsTwoWheeler ? "Handlebar Pivot" : "Steering Wheel Pivot");
                DrawSteeringPivot(parts);

                JUWizardStyles.DrawSectionHeader("Driver Points");
                DrawDriverPoints(parts);

                DrawSelectedPoint(parts);
                DrawVehicleSaveOptions();
            }

            JUWizardStyles.DrawSectionHeader("Driver Settings");
            DrawVehicleModuleList(JUModuleCategory.VehicleDriver);
        }

        private void DrawSteeringPivot(JUVehicleParts parts)
        {
            if (!ActiveProfile.HasWheels)
            {
                EditorGUILayout.LabelField("Hover vehicles have no steering wheel.", EditorStyles.wordWrappedMiniLabel, JUWizardStyles.Flexible);
                return;
            }

            if (!JUVehicleSteeringUtility.UsesSteeringPivot(ActiveProfile))
            {
                EditorGUILayout.LabelField("The pivot is used by JU Vehicle Steer Wheel. Enable it in the Vehicle Settings of the Vehicle Setup tab.", EditorStyles.wordWrappedMiniLabel, JUWizardStyles.Flexible);
                return;
            }

            if (parts.SteeringWheel == null)
            {
                string steeringName = ActiveProfile.IsTwoWheeler ? "handlebar" : "steering wheel";
                JUWizardStyles.DrawNotice($"Assign the {steeringName} in Vehicle Setup > Vehicle Parts to create its pivot.", MessageType.Info);
                return;
            }

            EditorGUILayout.LabelField("The steering wheel, its mesh and the hands turn around the green axis. The orange arrow shows the right turn, as the driver sees it. Rotate the pivot to fix the axis, the mesh and the hands stay in place.", EditorStyles.wordWrappedMiniLabel, JUWizardStyles.Flexible);
            GUILayout.Space(4);

            DrawScenePointRow(parts, JUVehicleScenePoint.SteeringPivot, CreateSteeringPivot, "Creates the pivot from the steering wheel mesh, and moves the mesh and the hands inside it.");

            EditorGUI.BeginChangeCheck();
            steeringPreview = EditorGUILayout.Slider(new GUIContent("Steering Preview", "Turns a copy of the steering wheel and the hands like in game. -1 is a full left turn and 1 is a full right turn."), steeringPreview, -1, 1, JUWizardStyles.Flexible);

            if (EditorGUI.EndChangeCheck()) SceneView.RepaintAll();
        }

        private void DrawDriverPoints(JUVehicleParts parts)
        {
            JUVehicleCharacterIK characterIK = vehicle.GetComponent<JUVehicleCharacterIK>();

            if (characterIK == null)
            {
                JUWizardStyles.DrawNotice($"'{vehicle.name}' has no JU Vehicle Character IK. Apply the Driver IK to create the driver points.", MessageType.Info);
                return;
            }

            EditorGUILayout.LabelField("Click a point in the Scene view to move and rotate it with the current Scene tool. Press Esc to release it.", EditorStyles.wordWrappedMiniLabel, JUWizardStyles.Flexible);
            GUILayout.Space(4);

            foreach (JUDriverPoint point in Enum.GetValues(typeof(JUDriverPoint)))
            {
                string createTooltip = $"Creates the {JUVehicleStructureUtility.GetDriverPointName(point)} at its saved or guessed place.";
                DrawScenePointRow(parts, JUVehicleSceneHandles.ToScenePoint(point), () => CreateDriverPoint(characterIK, point), createTooltip);
            }

            GUILayout.Space(4);
            EditorGUILayout.BeginHorizontal();

            GUIContent readContent = new GUIContent("Read Points From Vehicle", "Writes the places of the driver points into the profile, without saving it.");
            if (GUILayout.Button(readContent, JUWizardStyles.Flexible)) RunAndExitGUI(ReadDriverPoints);

            EditorGUI.BeginDisabledGroup(ActiveProfile.DriverPoints.Count == 0);

            GUIContent clearContent = new GUIContent("Clear Saved Points", "New points go back to the places guessed from the vehicle size.");
            if (GUILayout.Button(clearContent, JUWizardStyles.Flexible)) RunAndExitGUI(ClearDriverPoints);

            EditorGUI.EndDisabledGroup();
            EditorGUILayout.EndHorizontal();
        }

        private void DrawScenePointRow(JUVehicleParts parts, JUVehicleScenePoint point, Action createPoint, string createTooltip)
        {
            string pointName = JUVehicleSceneHandles.GetScenePointName(point);

            EditorGUILayout.BeginHorizontal();

            if (JUVehicleSceneHandles.GetSceneTarget(parts, point) != null)
            {
                bool isSelected = GUILayout.Toggle(selectedPoint == point, pointName, EditorStyles.miniButton, JUWizardStyles.Flexible);
                if (isSelected != (selectedPoint == point)) RunAndExitGUI(() => SelectPoint(isSelected ? point : JUVehicleScenePoint.None));

                if (JUVehicleSceneHandles.IsDriverPoint(point))
                {
                    bool isSaved = ActiveProfile.FindDriverPoint(JUVehicleSceneHandles.ToDriverPoint(point)) != null;
                    EditorGUILayout.LabelField(isSaved ? "Saved In Profile" : "Not Saved", EditorStyles.miniLabel, GUILayout.Width(90));
                }
            }
            else
            {
                bool isOptional = JUVehicleSceneHandles.IsDriverPoint(point) && JUVehicleStructureUtility.IsOptionalPoint(JUVehicleSceneHandles.ToDriverPoint(point), ActiveProfile);
                EditorGUILayout.LabelField(pointName, isOptional ? "Optional" : "Missing", JUWizardStyles.Flexible);

                GUIContent createContent = JUWizardIcons.Content(JUWizardIcons.CreatePoint, "Create", createTooltip);
                if (GUILayout.Button(createContent, EditorStyles.miniButton, GUILayout.Width(70))) RunAndExitGUI(createPoint);
            }

            EditorGUILayout.EndHorizontal();
        }

        private void DrawSelectedPoint(JUVehicleParts parts)
        {
            Transform target = JUVehicleSceneHandles.GetSceneTarget(parts, selectedPoint);
            if (target == null) return;

            JUWizardStyles.DrawSectionHeader(JUVehicleSceneHandles.GetScenePointName(selectedPoint));

            EditorGUI.BeginChangeCheck();
            Vector3 localPosition = EditorGUILayout.Vector3Field("Local Position", target.localPosition, JUWizardStyles.Flexible);
            Vector3 localEulerAngles = EditorGUILayout.Vector3Field("Local Rotation", target.localEulerAngles, JUWizardStyles.Flexible);

            if (EditorGUI.EndChangeCheck())
            {
                Matrix4x4 parentMatrix = target.parent != null ? target.parent.localToWorldMatrix : Matrix4x4.identity;
                Quaternion parentRotation = target.parent != null ? target.parent.rotation : Quaternion.identity;

                SetSelectedPointPose(target, new Pose(parentMatrix.MultiplyPoint3x4(localPosition), parentRotation * Quaternion.Euler(localEulerAngles)));
            }

            EditorGUILayout.BeginHorizontal();
            GUILayout.FlexibleSpace();

            if (selectedPoint == JUVehicleScenePoint.SteeringPivot)
            {
                GUIContent detectContent = JUWizardIcons.Content(JUWizardIcons.DetectSteeringAxis, "Detect Axis", "Turns the pivot to the axis found from the steering wheel mesh, keeping its position.");
                if (GUILayout.Button(detectContent, EditorStyles.miniButton)) RunAndExitGUI(() => SetSelectedPointPose(target, new Pose(target.position, JUVehicleSteeringUtility.GetAutoPivotPose(parts, ActiveProfile).rotation)));
            }

            GUIContent resetContent = JUWizardIcons.Content(JUWizardIcons.ResetToDefaults, "Reset To Auto", "Places the point again from the vehicle model.");
            if (GUILayout.Button(resetContent, EditorStyles.miniButton)) RunAndExitGUI(() => SetSelectedPointPose(target, GetAutoPose(parts, selectedPoint)));

            EditorGUILayout.EndHorizontal();
        }

        private Pose GetAutoPose(JUVehicleParts parts, JUVehicleScenePoint point)
        {
            if (point == JUVehicleScenePoint.SteeringPivot) return JUVehicleSteeringUtility.GetAutoPivotPose(parts, ActiveProfile);

            return JUVehicleStructureUtility.GetDefaultDriverPose(JUVehicleSceneHandles.ToDriverPoint(point), ActiveProfile, parts);
        }

        private void DrawVehicleSaveOptions()
        {
            JUWizardStyles.DrawSectionHeader(hasVehicleChanges ? "Save Positions  (changed in the Scene view)" : "Save Positions");

            string saveTooltip = "Writes the steering pivot, the fork direction, the swingarm pivot, the driver points and the vehicle area of this vehicle into the selected profile.";
            string saveAsNewTooltip = "Creates a new profile with the steering pivot, the fork direction, the swingarm pivot, the driver points and the vehicle area of this vehicle.";

            DrawSaveButtons("Save in Profile", saveTooltip, saveAsNewTooltip, () => SaveVehicleToProfile(isNewProfile: false), () => SaveVehicleToProfile(isNewProfile: true), hasNothingToSave: false);
        }
        #endregion

        #region ABILITIES TAB
        private void DrawAbilitiesTab()
        {
            JUWizardStyles.DrawSectionHeader("Vehicle Abilities");
            DrawVehicleModuleList(JUModuleCategory.VehicleAbility);
        }
        #endregion

        #region AI VEHICLE SETUP TAB
        private void DrawAIVehicleSetupTab()
        {
            JUWizardStyles.DrawSectionHeader("AI Settings");
            EditorGUILayout.LabelField("Applying this tab turns the vehicle on and makes it ignore the player inputs. The other tabs never change that. Scene references, like a waypoint path, are assigned on the vehicle after applying.", EditorStyles.wordWrappedMiniLabel, JUWizardStyles.Flexible);

            DrawVehicleModuleList(JUModuleCategory.VehicleAI);
        }
        #endregion

        #region PROFILE PROPERTIES
        private void DrawProfileProperty(string propertyPath)
        {
            SerializedObject serializedObject = SerializedProfile;
            serializedObject.Update();

            SerializedProperty property = serializedObject.FindProperty(propertyPath);
            if (property != null) DrawChildProperties(property);

            serializedObject.ApplyModifiedProperties();
        }

        private void DrawChildProperties(SerializedProperty property)
        {
            SerializedProperty child = property.Copy();
            SerializedProperty end = property.GetEndProperty();
            bool enterChildren = true;

            while (child.NextVisible(enterChildren) && !SerializedProperty.EqualContents(child, end))
            {
                DrawProfileField(child);
                enterChildren = false;
            }
        }

        private void DrawProfileField(SerializedProperty property)
        {
            switch (property.name)
            {
                case "VehicleLayer":
                    EditorGUI.BeginChangeCheck();
                    int vehicleLayer = EditorGUILayout.LayerField(property.displayName, property.intValue, JUWizardStyles.Flexible);

                    if (EditorGUI.EndChangeCheck()) property.intValue = vehicleLayer;
                    break;
                case "VehicleTag":
                    EditorGUI.BeginChangeCheck();
                    string vehicleTag = EditorGUILayout.TagField(property.displayName, property.stringValue, JUWizardStyles.Flexible);

                    if (EditorGUI.EndChangeCheck()) property.stringValue = vehicleTag;
                    break;
                case "Radius":
                    EditorGUILayout.BeginHorizontal();
                    EditorGUILayout.PropertyField(property, JUWizardStyles.Flexible);
                    EditorGUI.BeginDisabledGroup(vehicle == null || ActiveProfile.Wheels.Count == 0);

                    GUIContent detectContent = new GUIContent("Detect", "Measures the wheel meshes.");
                    if (GUILayout.Button(detectContent, EditorStyles.miniButton, GUILayout.Width(50))) RunAndExitGUI(DetectWheelRadius);

                    EditorGUI.EndDisabledGroup();
                    EditorGUILayout.EndHorizontal();
                    break;
                default:
                    EditorGUILayout.PropertyField(property, true, JUWizardStyles.Flexible);
                    break;
            }
        }
        #endregion

        #region PROFILE MANAGEMENT
        protected override ScriptableObject CreateDefaultProfile()
        {
            JUVehicleSetupProfile profile = CreateInstance<JUVehicleSetupProfile>();
            profile.ResetToDefaults(JUVehicleType.Car);

            return profile;
        }

        protected override int UpdateDefaultVariables()
        {
            return ProfileSession.GetWorkingProfile<JUVehicleSetupProfile>().UpdateDefaultVariables();
        }

        private void ChangeVehicleType(JUVehicleType vehicleType)
        {
            string typeName = JUVehicleModuleCatalog.VehicleTypeNames[(int)vehicleType];
            string message = $"Change the vehicle type to {typeName}? The controller, the rigidbody and the wheel collider settings go back to the {typeName} defaults.";

            if (!EditorUtility.DisplayDialog("Change Vehicle Type", message, "Change", "Cancel")) return;

            EditProfile("Change Vehicle Type", () => ActiveProfile.ChangeVehicleType(vehicleType));
        }

        private void ResetActiveProfile()
        {
            if (!EditorUtility.DisplayDialog("Reset To Defaults", "Reset every script and value and remove the saved wheels, parts, steering pivot, visual suspension and driver points from this profile?", "Reset", "Cancel")) return;

            EditProfile("Reset Vehicle Setup Profile", () => ActiveProfile.ResetToDefaults(ActiveProfile.VehicleType));
        }

        private void ReadSettingsFromVehicle()
        {
            JUProfileReport report = null;
            EditProfile("Read Settings From Vehicle", () => report = JUVehicleProfileSerializer.CaptureVehicle(vehicle, ActiveProfile));

            hasVehicleChanges = false;
            ShowReport("Settings read from vehicle", report);
        }

        private void SaveVehicleToProfile(bool isNewProfile)
        {
            ReleasePoint();

            JUProfileReport report = new JUProfileReport();
            EditProfile("Save Vehicle Positions", () => JUVehicleProfileSerializer.CapturePositions(vehicle, ActiveProfile, report.Warnings));

            bool isSaved = isNewProfile ? SaveProfileAsNew() : SaveProfile();
            if (isSaved) hasVehicleChanges = false;

            if (report.Warnings.Count > 0) ShowReport("Positions saved", report);
        }

        private void DetectParts()
        {
            int detectedPartCount = 0;
            EditProfile("Detect Vehicle Parts", () => detectedPartCount = JUVehicleStructureUtility.DetectParts(vehicle, ActiveProfile));

            ShowMessage(detectedPartCount > 0 ? $"{detectedPartCount} part(s) found by name." : "No new parts were found by name. Assign them manually.", MessageType.Info);
        }

        private void FitInteractionArea()
        {
            EditProfile("Fit Interaction Area", () => JUVehicleStructureUtility.FitInteractionArea(vehicle, ActiveProfile.InteractionArea));
            SceneView.RepaintAll();
        }

        private void DetectWheels()
        {
            JUProfileReport report = new JUProfileReport();
            int wheelCount = 0;

            EditProfile("Detect Wheels", () => wheelCount = JUVehicleWheelUtility.DetectWheels(vehicle, ActiveProfile, report.Warnings));

            if (wheelCount == 0)
            {
                report.Warnings.Add("No wheels were found by name. Select the wheels in the Hierarchy and use Use Selected Objects, or add them one by one.");
            }

            ShowReport($"{wheelCount} wheel(s) found", report);
        }

        private void UseSelectedWheels()
        {
            JUProfileReport report = new JUProfileReport();
            int wheelCount = 0;

            EditProfile("Use Selected Wheels", () => wheelCount = JUVehicleWheelUtility.UseSelectedWheels(vehicle, ActiveProfile, Selection.transforms, report.Warnings));

            ShowReport($"{wheelCount} wheel(s) assigned", report);
        }

        private void DetectWheelRadius()
        {
            if (!JUVehicleWheelUtility.TryDetectRadius(vehicle, ActiveProfile, out float radius))
            {
                ShowMessage("The wheel meshes were not found on this vehicle.", MessageType.Warning);
                return;
            }

            EditProfile("Detect Wheel Radius", () => ActiveProfile.WheelColliders.Radius = radius);
            ShowMessage($"Wheel radius set to {radius:0.###}.", MessageType.Info);
        }

        private void ReadDriverPoints()
        {
            JUProfileReport report = new JUProfileReport();
            EditProfile("Read Driver Points", () => JUVehicleStructureUtility.CaptureDriverPoints(vehicle, ActiveProfile, report.Warnings));

            ShowReport("Driver points read from vehicle", report);
        }

        private void ClearDriverPoints()
        {
            EditProfile("Clear Driver Points", ActiveProfile.DriverPoints.Clear);
        }
        #endregion

        #region VEHICLE ACTIONS
        private void SetupVehicle()
        {
            List<string> problems = JUVehicleSetupValidation.FindProblems(new JUVehicleParts(vehicle, ActiveProfile), ActiveProfile);
            if (!ConfirmProblems(problems, "Set up the vehicle anyway?")) return;

            bool hadController = HasController;
            int undoGroup = BeginUndoGroup(hadController ? "Apply Vehicle Setup Profile" : "Setup Vehicle");

            if (!ConfirmPivotsBlockedByPrefab(FindPartsBlockedByPrefab(isIncludingWheels: true))) return;

            ReleasePoint();
            JUProfileReport report = JUVehicleProfileSerializer.SetupVehicle(vehicle, ActiveProfile, IsRemovingDisabledScripts);

            Undo.CollapseUndoOperations(undoGroup);
            Selection.activeGameObject = vehicle;
            hasVehicleChanges = false;

            ShowReport(hadController ? "Profile applied" : "Vehicle set up", report);
        }

        private void GenerateWheelColliders()
        {
            JUVehicleParts parts = new JUVehicleParts(vehicle, ActiveProfile);
            if (!ConfirmProblems(JUVehicleSetupValidation.FindWheelProblems(parts, ActiveProfile), "Generate the wheel colliders anyway?")) return;

            int undoGroup = BeginUndoGroup("Generate Wheel Colliders");

            if (!ConfirmPivotsBlockedByPrefab(JUVehicleStructureUtility.FindWheelsBlockedByPrefab(parts, ActiveProfile))) return;

            JUProfileReport report = JUVehicleProfileSerializer.GenerateWheelColliders(vehicle, ActiveProfile);

            Undo.CollapseUndoOperations(undoGroup);
            ShowReport("Wheel colliders generated", report);
        }

        private void ApplyCategory(JUModuleCategory category, string undoName, string action)
        {
            int undoGroup = BeginUndoGroup(undoName);

            if (category == JUModuleCategory.VehicleDriver && !ConfirmPivotsBlockedByPrefab(FindPartsBlockedByPrefab(isIncludingWheels: false))) return;

            ReleasePoint();
            JUProfileReport report = JUVehicleProfileSerializer.ApplyCategory(vehicle, ActiveProfile, category, IsRemovingDisabledScripts);

            Undo.CollapseUndoOperations(undoGroup);
            Selection.activeGameObject = vehicle;

            ShowReport(action, report);
        }

        private void CreateSteeringPivot()
        {
            int undoGroup = BeginUndoGroup(JUVehicleSteeringUtility.UndoName);

            if (!ConfirmPivotsBlockedByPrefab(FindPartsBlockedByPrefab(isIncludingWheels: false))) return;

            JUProfileReport report = JUVehicleProfileSerializer.CreateSteeringPivot(vehicle, ActiveProfile);

            Undo.CollapseUndoOperations(undoGroup);
            hasVehicleChanges = true;

            if (new JUVehicleParts(vehicle, ActiveProfile).SteeringPivot != null) SelectPoint(JUVehicleScenePoint.SteeringPivot);
            ShowReport("Steering pivot created", report);
        }

        private void PutFrontWheelInHandlebar()
        {
            int undoGroup = BeginUndoGroup(JUVehicleSteeringUtility.FrontWheelUndoName);

            List<Transform> blockedParts = FindPartsBlockedByPrefab(isIncludingWheels: false);
            AddFrontWheelBlockedByPrefab(new JUVehicleParts(vehicle, ActiveProfile), blockedParts);

            if (!ConfirmPivotsBlockedByPrefab(blockedParts)) return;

            ReleasePoint();
            JUProfileReport report = JUVehicleProfileSerializer.PutFrontWheelInHandlebar(vehicle, ActiveProfile);

            Undo.CollapseUndoOperations(undoGroup);
            ShowReport("Front wheel put inside the handlebar pivot", report);
        }

        private void SetupVisualSuspension()
        {
            int undoGroup = BeginUndoGroup(JUVehicleSuspensionUtility.UndoName);

            JUVehicleParts parts = new JUVehicleParts(vehicle, ActiveProfile);
            List<Transform> blockedParts = new List<Transform>();

            if (JUVehicleSuspensionUtility.NeedsForkInPivot(parts, ActiveProfile))
            {
                blockedParts = FindPartsBlockedByPrefab(isIncludingWheels: false);
                AddFrontWheelBlockedByPrefab(parts, blockedParts);
            }

            AddSuspensionBlockedByPrefab(parts, blockedParts);

            if (!ConfirmPivotsBlockedByPrefab(blockedParts)) return;

            ReleasePoint();
            JUProfileReport report = JUVehicleProfileSerializer.SetupVisualSuspension(vehicle, ActiveProfile);

            Undo.CollapseUndoOperations(undoGroup);
            hasVehicleChanges = true;

            ShowReport("Visual suspension set up", report);
        }

        private void CreateDriverPoint(JUVehicleCharacterIK characterIK, JUDriverPoint point)
        {
            int undoGroup = BeginUndoGroup("Create Driver Point");
            JUProfileReport report = new JUProfileReport();

            JUVehicleStructureUtility.CreateMissingDriverPoint(characterIK, point, ActiveProfile, new JUVehicleParts(vehicle, ActiveProfile), report);

            Undo.CollapseUndoOperations(undoGroup);
            hasVehicleChanges = true;

            SelectPoint(JUVehicleSceneHandles.ToScenePoint(point));
            if (report.Warnings.Count > 0) ShowReport("Driver point created", report);
        }

        private bool ConfirmProblems(List<string> problems, string question)
        {
            if (problems.Count == 0) return true;

            return EditorUtility.DisplayDialog(WizardTitle, string.Join("\n", problems) + "\n\n" + question, "Continue", "Cancel");
        }

        private List<Transform> FindPartsBlockedByPrefab(bool isIncludingWheels)
        {
            JUVehicleParts parts = new JUVehicleParts(vehicle, ActiveProfile);
            List<Transform> blockedParts = isIncludingWheels ? JUVehicleStructureUtility.FindWheelsBlockedByPrefab(parts, ActiveProfile) : new List<Transform>();

            if (JUVehicleSteeringUtility.IsBlockedByPrefab(parts, ActiveProfile)) blockedParts.Add(parts.SteeringWheel);

            if (isIncludingWheels)
            {
                AddFrontWheelBlockedByPrefab(parts, blockedParts);
                AddSuspensionBlockedByPrefab(parts, blockedParts);
            }

            return blockedParts;
        }

        private void AddFrontWheelBlockedByPrefab(JUVehicleParts parts, List<Transform> blockedParts)
        {
            if (!JUVehicleSteeringUtility.IsFrontWheelBlockedByPrefab(parts, ActiveProfile)) return;

            Transform frontWheel = parts.FrontWheel.Visual;
            if (!blockedParts.Contains(frontWheel)) blockedParts.Add(frontWheel);
        }

        private void AddSuspensionBlockedByPrefab(JUVehicleParts parts, List<Transform> blockedParts)
        {
            if (JUVehicleSuspensionUtility.IsForkBlockedByPrefab(parts, ActiveProfile) && !blockedParts.Contains(parts.FrontFork)) blockedParts.Add(parts.FrontFork);
            if (JUVehicleSuspensionUtility.IsSwingarmBlockedByPrefab(parts, ActiveProfile) && !blockedParts.Contains(parts.Swingarm)) blockedParts.Add(parts.Swingarm);
        }

        private bool ConfirmPivotsBlockedByPrefab(List<Transform> blockedParts)
        {
            if (blockedParts.Count == 0) return true;

            GameObject prefabRoot = PrefabUtility.GetOutermostPrefabInstanceRoot(blockedParts[0]);
            string prefabName = prefabRoot != null ? prefabRoot.name : blockedParts[0].name;
            string partNames = string.Join(", ", blockedParts.ConvertAll(part => $"'{part.name}'"));

            string message = $"{partNames} need a pivot, but they belong to the prefab '{prefabName}' and can't be moved. Unpack the prefab to create the pivots?";
            int option = EditorUtility.DisplayDialogComplex("Prefab Parts", message, "Unpack Prefab", "Cancel", "Keep Prefab");

            if (option == 1) return false;
            if (option == 0) JUVehicleStructureUtility.UnpackPrefabsOf(blockedParts);

            return true;
        }
        #endregion

        #region SCENE VIEW
        private void SelectPoint(JUVehicleScenePoint point)
        {
            selectedPoint = point;
            Tools.hidden = point != JUVehicleScenePoint.None;
            SceneView.RepaintAll();
        }

        private void ReleasePoint()
        {
            if (selectedPoint != JUVehicleScenePoint.None) SelectPoint(JUVehicleScenePoint.None);
        }

        private void SetSelectedPointPose(Transform target, Pose worldPose)
        {
            EditScenePoint(() => JUVehicleSceneHandles.SetScenePointPose(selectedPoint, target, worldPose));
        }

        private void EditScenePoint(Action editPoint)
        {
            editPoint();

            hasVehicleChanges = true;
            SceneView.RepaintAll();
        }

        private bool IsPointInCurrentTab(JUVehicleScenePoint point)
        {
            if (point == JUVehicleScenePoint.None) return true;

            return SelectedTab == (JUVehicleSceneHandles.IsSuspensionPoint(point) ? Tab.Wheels : Tab.DriverIK);
        }

        protected override void OnWindowHidden()
        {
            ReleasePoint();
        }

        protected override void OnSceneGUI(SceneView sceneView)
        {
            if (vehicle == null || !IsPointInCurrentTab(selectedPoint)) ReleasePoint();
            if (vehicle == null) return;

            switch (SelectedTab)
            {
                case Tab.VehicleSetup:
                    DrawVehicleAreaHandle();
                    break;
                case Tab.Wheels:
                    if (ActiveProfile.HasWheels) DrawWheelHandles();
                    break;
                case Tab.DriverIK:
                    DrawDriverIKHandles();
                    break;
            }
        }

        private void DrawWheelHandles()
        {
            JUVehicleParts parts = new JUVehicleParts(vehicle, ActiveProfile);
            JUVehicleSceneHandles.DrawWheels(parts, ActiveProfile);

            if (!JUVehicleSuspensionUtility.UsesVisualSuspension(ActiveProfile))
            {
                ReleasePoint();
                return;
            }

            if (JUVehicleSceneHandles.GetSceneTarget(parts, selectedPoint) == null) ReleasePoint();

            JUVehicleScenePoint clickedPoint = selectedPoint;
            bool hasMovedPoint = JUVehicleSceneHandles.DrawVisualSuspension(parts, ActiveProfile, ref clickedPoint, suspensionPreview);

            ApplySceneClick(clickedPoint, hasMovedPoint);
        }

        private void DrawDriverIKHandles()
        {
            JUVehicleParts parts = new JUVehicleParts(vehicle, ActiveProfile);
            if (JUVehicleSceneHandles.GetSceneTarget(parts, selectedPoint) == null) ReleasePoint();

            JUVehicleScenePoint clickedPoint = selectedPoint;
            bool hasMovedPoint = JUVehicleSceneHandles.DrawDriverIK(parts, ActiveProfile, ref clickedPoint, steeringPreview);

            ApplySceneClick(clickedPoint, hasMovedPoint);
        }

        private void ApplySceneClick(JUVehicleScenePoint clickedPoint, bool hasMovedPoint)
        {
            if (clickedPoint != selectedPoint)
            {
                SelectPoint(clickedPoint);
                Repaint();
            }

            if (hasMovedPoint)
            {
                hasVehicleChanges = true;
                Repaint();
            }
        }

        private void DrawVehicleAreaHandle()
        {
            Transform areaTransform = JUVehicleStructureUtility.FindInteractionArea(vehicle);
            BoxCollider trigger = areaTransform != null ? areaTransform.GetComponent<BoxCollider>() : null;

            if (trigger != null)
            {
                Vector3 triggerCenter = trigger.center;
                Vector3 triggerSize = trigger.size;

                if (!JUVehicleSceneHandles.DrawVehicleArea(areaTransform.localToWorldMatrix, ref triggerCenter, ref triggerSize, "Vehicle Area")) return;

                Undo.RecordObject(trigger, VehicleAreaUndoName);
                trigger.center = triggerCenter;
                trigger.size = triggerSize;
                PrefabUtility.RecordPrefabInstancePropertyModifications(trigger);

                hasVehicleChanges = true;
                Repaint();
                return;
            }

            JUInteractionAreaData interactionArea = ActiveProfile.InteractionArea;
            if (!interactionArea.HasData) return;

            Vector3 center = interactionArea.Center;
            Vector3 size = interactionArea.Size;

            if (!JUVehicleSceneHandles.DrawVehicleArea(vehicle.transform.localToWorldMatrix, ref center, ref size, "Vehicle Area (created on setup)")) return;

            EditProfile(VehicleAreaUndoName, () => SetInteractionArea(interactionArea, center, size));
            Repaint();
        }
        #endregion
    }
}

#endif

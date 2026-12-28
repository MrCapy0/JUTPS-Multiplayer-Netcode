#if UNITY_EDITOR

using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using JUTPS.FPSAnimation;
using JUTPS.ItemSystem;
using UnityEditor;
using UnityEditor.EditorTools;
using UnityEngine;

namespace JUTPSEditor
{
    public class JUFPSAnimationWindow : EditorWindow
    {
        private const string WindowTitle = "FPS Animation Editor";
        private const string WindowDescription = "Create first person animations, adjust the hands on the Scene view and store hand poses.";
        private const string KeyframeIcon = "Animation.Record";
        private const string SettingsIcon = "AnimationClip Icon";
        private const string HandPoseIcon = "AvatarMask Icon";
        private const string ImportIcon = "Import";
        private const string PreviousKeyframeIcon = "Animation.PrevKey";
        private const string NextKeyframeIcon = "Animation.NextKey";
        private const string PlayIcon = "Animation.Play";
        private const string StopIcon = "PreMatQuad";
        private const string HandCurveIcon = "EditCollider";
        private const string AddKeyframeIcon = "Animation.AddEvent";
        private const string DeleteKeyframeIcon = "TreeEditor.Trash";
        private const string CopyKeyframeIcon = "TreeEditor.Duplicate";
        private const string PasteKeyframeIcon = "Clipboard";
        private const string MirrorKeyframeIcon = "Mirror";
        private const string MoveIcon = "MoveTool";
        private const string RotateIcon = "RotateTool";
        private const float PreviewAspect = 1.78f;
        private const float MaxPreviewHeight = 320;
        private const float HandsFrameSize = 0.6f;

        private readonly Vector2 IconSize = new Vector2(16, 16);
        private readonly string[] HandNames = { "Right Hand", "Left Hand" };
        private readonly Color UnsavedChangesColor = new Color(0.35f, 0.62f, 0.95f);
        private readonly GUILayoutOption[] IconButtonOptions = { GUILayout.MinWidth(32), GUILayout.Height(22), GUILayout.ExpandWidth(false) };

        private readonly string[] PlaybackFields =
        {
            nameof(JUFPSAnimation.Duration),
            nameof(JUFPSAnimation.Speed),
            nameof(JUFPSAnimation.Loop),
            nameof(JUFPSAnimation.SyncWithSteps),
            nameof(JUFPSAnimation.BlendTime),
            nameof(JUFPSAnimation.UseItemWieldPosition),
            nameof(JUFPSAnimation.SupportHand),
            nameof(JUFPSAnimation.PositionOffset),
            nameof(JUFPSAnimation.RotationOffset),
            nameof(JUFPSAnimation.Motion)
        };

        private readonly string[] AttackFields =
        {
            nameof(JUFPSAnimation.DamageStart),
            nameof(JUFPSAnimation.DamageEnd),
            nameof(JUFPSAnimation.NextAttackTime),
            nameof(JUFPSAnimation.UseRightHandDamage),
            nameof(JUFPSAnimation.UseLeftHandDamage)
        };

        private enum Tab { Keyframes, Settings, HandPoses, Import }

        [SerializeField] private GameObject Character;
        [SerializeField] private JUFPSAnimation Animation;
        // The changes stay in this copy until the user saves them in the file.
        [SerializeField] private JUFPSAnimation EditedAnimation;
        [SerializeField] private int RightItemIndex;
        [SerializeField] private int LeftItemIndex;
        [SerializeField] private bool IsRightHandSelected = true;
        [SerializeField] private JUHandPose EditedPose;
        [SerializeField] private Vector3 CameraOffset = new Vector3(0.1f, 0.37f, 0.15f);
        [SerializeField] private float CameraFieldOfView = 80;
        [SerializeField] private bool ShowCameraSettings;
        [SerializeField] private bool ShowHandCurve;
        [SerializeField] private Tab CurrentTab;

        [SerializeField] private AnimationClip ImportedClip;
        [SerializeField] private float ImportStart;
        [SerializeField] private float ImportEnd = 1;
        [SerializeField] private int ImportKeyframeCount = 8;
        [SerializeField] private Vector3 ImportOffset;

        private readonly JUFPSAnimationTimeline Timeline = new JUFPSAnimationTimeline();
        private readonly JUFPSHandCurve HandCurve = new JUFPSHandCurve();
        private JUFPSAnimationPreview Preview;
        private RenderTexture PreviewTexture;
        private Editor PoseEditor;
        private Vector2 Scroll;
        private bool IsPlaying;
        private double LastPlayTime;
        private bool IsSceneCurveFocused;
        private readonly List<JUFPSKeyframe> CopiedKeyframes = new List<JUFPSKeyframe>();

        private bool HasPreview => Preview != null && Preview.IsValid;
        private bool HasFPSAnimation => JUFPSAnimationPreview.IsValidCharacter(Character) && Character.GetComponent<JUFPSProceduralAnimation>();
        private bool CanPreview => !EditorApplication.isPlayingOrWillChangePlaymode && HasFPSAnimation;
        private bool CanDeleteKeyframes => Timeline.SelectionCount > 0 && Timeline.SelectionCount < EditedAnimation.Keyframes.Count;

        [MenuItem("Window/JUTPS Tools/FPS Animation Editor")]
        public static void ShowWindow()
        {
            JUFPSAnimationWindow window = GetWindow<JUFPSAnimationWindow>(WindowTitle);
            window.minSize = new Vector2(380, 560);
        }

        private void OnEnable()
        {
            SceneView.duringSceneGui += DrawSceneHandles;
            Undo.undoRedoPerformed += RefreshAfterUndo;
            EditorApplication.playModeStateChanged += RefreshPlayMode;
            ToolManager.activeToolChanged += Repaint;

            saveChangesMessage = "The FPS animation has changes that were not saved.";
            if (Animation && !EditedAnimation) LoadAnimation(Animation);

            CreatePreview();
            if (!Character) SelectCharacter();
        }

        private void OnDisable()
        {
            SceneView.duringSceneGui -= DrawSceneHandles;
            Undo.undoRedoPerformed -= RefreshAfterUndo;
            EditorApplication.playModeStateChanged -= RefreshPlayMode;
            ToolManager.activeToolChanged -= Repaint;

            DisposePreview();
            DestroyImmediate(PoseEditor);
        }

        private void OnSelectionChange()
        {
            IsSceneCurveFocused = false;
            SelectCharacter();
        }

        private void OnHierarchyChange()
        {
            RefreshCharacter();
        }

        private void OnDestroy()
        {
            DestroyEditedAnimation();
        }

        private void Update()
        {
            PlayAnimation();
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

        #region CHARACTER
        private void SelectCharacter()
        {
            GameObject selectedObject = Selection.activeGameObject;

            // The preview copy is hidden in the Hierarchy, but it is still visible on the Scene view.
            if (!selectedObject || selectedObject.hideFlags.HasFlag(HideFlags.HideInHierarchy)) return;

            GameObject selectedCharacter = JUFPSAnimationPreview.FindCharacter(selectedObject);
            if (selectedCharacter == Character) return;

            Character = selectedCharacter;
            CreatePreview();
            Repaint();
        }

        // The component can be added or removed outside of this window.
        private void RefreshCharacter()
        {
            if (HasPreview != CanPreview) CreatePreview();
            Repaint();
        }

        private void AddFPSAnimation()
        {
            JUFPSProceduralAnimation proceduralAnimation = Undo.AddComponent<JUFPSProceduralAnimation>(Character);
            proceduralAnimation.UnarmedAnimations = JUFPSAnimationAssetUtility.LoadDefaultUnarmedSet();
            EditorUtility.SetDirty(proceduralAnimation);

            CreatePreview();
        }
        #endregion

        #region PREVIEW
        private void CreatePreview()
        {
            DisposePreview();

            if (!CanPreview) return;

            // A character from the scene stays visible beside the preview.
            bool isInScene = Character.scene.IsValid();
            Vector3 position = isInScene ? Character.transform.position + Character.transform.right * 1.5f : Vector3.zero;
            Quaternion rotation = isInScene ? Character.transform.rotation : Quaternion.identity;

            Preview = new JUFPSAnimationPreview(Character, position, rotation);
            RefreshItems();
        }

        private void DisposePreview()
        {
            Preview?.Dispose();
            Preview = null;

            if (PreviewTexture) DestroyImmediate(PreviewTexture);
        }

        private void RefreshItems()
        {
            RightItemIndex = Mathf.Clamp(RightItemIndex, 0, Preview.RightItems.Length);
            LeftItemIndex = Mathf.Clamp(LeftItemIndex, 0, Preview.LeftItems.Length);

            JUHoldableItem rightItem = RightItemIndex > 0 ? Preview.RightItems[RightItemIndex - 1] : null;
            JUHoldableItem leftItem = LeftItemIndex > 0 ? Preview.LeftItems[LeftItemIndex - 1] : null;

            Preview.SetItems(rightItem, leftItem);
            RefreshPreview();
        }

        private void RefreshPreview(bool isAnimationChanged = true)
        {
            Repaint();
            if (isAnimationChanged) hasUnsavedChanges = JUFPSAnimationAssetUtility.HasChanges(EditedAnimation, Animation);
            if (!HasPreview || !EditedAnimation) return;

            bool isEditingPose = CurrentTab == Tab.HandPoses && EditedPose;
            Preview.RightPoseOverride = isEditingPose && IsRightHandSelected ? EditedPose : null;
            Preview.LeftPoseOverride = isEditingPose && !IsRightHandSelected ? EditedPose : null;

            if (ShowHandCurve && isAnimationChanged) HandCurve.Refresh(Preview, EditedAnimation, IsRightHandSelected);

            Preview.Sample(EditedAnimation, Timeline.Time);
            RenderPreview();
            SceneView.RepaintAll();
        }

        private void RenderPreview()
        {
            int height = Mathf.RoundToInt(MaxPreviewHeight * EditorGUIUtility.pixelsPerPoint);

            if (!PreviewTexture || PreviewTexture.height != height)
            {
                if (PreviewTexture) DestroyImmediate(PreviewTexture);
                PreviewTexture = new RenderTexture(Mathf.RoundToInt(height * PreviewAspect), height, 24) { hideFlags = HideFlags.HideAndDontSave };
            }

            Preview.Render(PreviewTexture, CameraOffset, CameraFieldOfView);
        }

        private void PlayAnimation()
        {
            if (!IsPlaying || !EditedAnimation || !HasPreview) return;

            float deltaTime = (float)(EditorApplication.timeSinceStartup - LastPlayTime);
            LastPlayTime = EditorApplication.timeSinceStartup;

            Timeline.SetTime(Mathf.Repeat(Timeline.Time + deltaTime / EditedAnimation.PlayDuration, 1));
            RefreshPreview(isAnimationChanged: false);
        }

        private void RefreshAfterUndo()
        {
            if (EditedAnimation) Timeline.RemoveMissingKeyframes(EditedAnimation);
            RefreshCharacter();
            RefreshPreview();
        }

        private void RefreshPlayMode(PlayModeStateChange state)
        {
            IsPlaying = false;

            if (state == PlayModeStateChange.ExitingEditMode) DisposePreview();
            if (state == PlayModeStateChange.EnteredEditMode) CreatePreview();
        }
        #endregion

        #region LAYOUT
        private void DrawWindow()
        {
            EditorGUIUtility.labelWidth = Mathf.Clamp(position.width * 0.38f, 120, 180);

            JUWizardStyles.DrawHeader(WindowTitle, WindowDescription);
            Scroll = EditorGUILayout.BeginScrollView(Scroll);
            EditorGUILayout.BeginVertical(JUWizardStyles.Panel);

            if (!JUFPSAnimationPreview.IsValidCharacter(Character))
            {
                JUWizardStyles.DrawNotice("Select a humanoid character.", MessageType.Warning);
            }
            else if (!HasFPSAnimation)
            {
                DrawAddFPSAnimation();
            }
            else
            {
                DrawAnimationEditor();
            }

            EditorGUILayout.EndVertical();
            EditorGUILayout.EndScrollView();
        }

        private void DrawAddFPSAnimation()
        {
            JUWizardStyles.DrawNotice(Character.name + " does not have the FPS Procedural Animation component.", MessageType.Info);

            // Unity does not allow new components in model files.
            bool isModelFile = EditorUtility.IsPersistent(Character) && PrefabUtility.IsPartOfModelPrefab(Character);

            using (new EditorGUI.DisabledScope(isModelFile))
            {
                if (GUILayout.Button("Add FPS Animation To Selected"))
                {
                    AddFPSAnimation();
                    GUIUtility.ExitGUI();
                }
            }
        }

        private void DrawAnimationEditor()
        {
            DrawCharacter();
            DrawAnimationSelector();

            if (EditedAnimation)
            {
                DrawCameraPreview();
                DrawTimeline();
                DrawTabs();
                HandleShortcuts();
            }
            else
            {
                JUWizardStyles.DrawNotice("Select an animation to edit, or create a new one.", MessageType.Info);
            }
        }

        private void DrawCharacter()
        {
            JUWizardStyles.DrawSectionHeader("Character");

            EditorGUI.BeginChangeCheck();
            Character = (GameObject)EditorGUILayout.ObjectField("FPS Character", Character, typeof(GameObject), true);
            if (EditorGUI.EndChangeCheck()) CreatePreview();

            if (EditorApplication.isPlaying)
            {
                JUWizardStyles.DrawNotice("The preview stops in Play Mode, but the saved changes in the animation appear on the character of the game.", MessageType.Info);
                return;
            }

            if (!HasPreview) return;

            EditorGUI.BeginChangeCheck();
            RightItemIndex = DrawItemPopup("Right Hand Item", RightItemIndex, Preview.RightItems);
            LeftItemIndex = DrawItemPopup("Left Hand Item", LeftItemIndex, Preview.LeftItems);
            if (EditorGUI.EndChangeCheck()) RefreshItems();
        }

        private int DrawItemPopup(string label, int index, JUHoldableItem[] items)
        {
            string[] names = new[] { "None" }.Concat(items.Select((item, itemIndex) => itemIndex + " - " + item.name)).ToArray();
            return EditorGUILayout.Popup(label, index, names);
        }

        private void DrawAnimationSelector()
        {
            JUWizardStyles.DrawSectionHeader("Animation");
            DrawAnimationSetButtons();

            JUFPSAnimation selectedAnimation = (JUFPSAnimation)EditorGUILayout.ObjectField("FPS Animation", Animation, typeof(JUFPSAnimation), false);
            if (selectedAnimation != Animation) SelectAnimation(selectedAnimation);

            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button("New Animation")) CreateAnimation(null);

            using (new EditorGUI.DisabledScope(!Animation))
            {
                if (GUILayout.Button("Duplicate Animation")) CreateAnimation(Animation);
            }
            EditorGUILayout.EndHorizontal();
        }

        // Shortcuts for the animations of the selected item.
        private void DrawAnimationSetButtons()
        {
            if (!HasPreview) return;

            var animations = JUFPSAnimationAssetUtility.GetAnimations(GetCurrentAnimationSet());
            if (animations.Count == 0) return;

            int selectedIndex = animations.FindIndex(option => option.Animation == Animation);
            int newIndex = GUILayout.Toolbar(selectedIndex, animations.Select(option => option.Name).ToArray());
            if (newIndex != selectedIndex) SelectAnimation(animations[newIndex].Animation);
        }

        private JUFPSAnimationSet GetCurrentAnimationSet()
        {
            JUHoldableItem item = Preview.RightItem ? Preview.RightItem : Preview.LeftItem;
            if (item) return item.FPSAnimations ? item.FPSAnimations.GetSet(Preview.LeftItem) : null;

            JUFPSProceduralAnimation proceduralAnimation = Character ? Character.GetComponent<JUFPSProceduralAnimation>() : null;
            return proceduralAnimation ? proceduralAnimation.UnarmedAnimations : null;
        }

        private void SelectAnimation(JUFPSAnimation animation)
        {
            if (ConfirmUnsavedChanges()) LoadAnimation(animation);

            GUIUtility.ExitGUI();
        }

        private void DrawCameraPreview()
        {
            GUILayout.Space(4);
            BeginControlsArea();

            if (HasPreview && PreviewTexture) DrawPreviewTexture();
            DrawTimeBar();
            DrawPreviewControls();

            EditorGUILayout.EndVertical();

            if (HasPreview) DrawPreviewOptions();
        }

        private void DrawPreviewTexture()
        {
            float width = Mathf.Min(position.width - 32, MaxPreviewHeight * PreviewAspect);
            Rect rect = GUILayoutUtility.GetRect(0, width / PreviewAspect, GUILayout.ExpandWidth(true));

            float textureWidth = Mathf.Min(rect.width, rect.height * PreviewAspect);
            Rect textureRect = new Rect(rect.center.x - textureWidth * 0.5f, rect.y + 1, textureWidth, textureWidth / PreviewAspect);

            GUI.DrawTexture(textureRect, PreviewTexture, ScaleMode.StretchToFill, false);
            if (!ShowHandCurve) return;

            int clickedKeyframe = HandCurve.DrawOnPreview(Preview, textureRect, Timeline);
            if (clickedKeyframe >= 0) SelectCurveKeyframe(clickedKeyframe);
        }

        private void DrawTimeBar()
        {
            GUILayout.Space(6);
            EditorGUILayout.BeginHorizontal();
            GUILayout.Space(8);

            EditorGUI.BeginChangeCheck();
            float time = GUILayout.HorizontalSlider(Timeline.Time, 0, 1, GUILayout.Height(16));

            if (EditorGUI.EndChangeCheck())
            {
                IsPlaying = false;
                Timeline.SetTime(time);
                RefreshPreview(isAnimationChanged: false);
            }

            GUILayout.Space(8);
            EditorGUILayout.EndHorizontal();
        }

        private void DrawPreviewControls()
        {
            BeginControlsRow();
            DrawSelectKeyframeButton(PreviousKeyframeIcon, "Previous Keyframe", Timeline.GetPreviousIndex(EditedAnimation));

            using (new EditorGUI.DisabledScope(!HasPreview))
            {
                if (DrawIconButton(IsPlaying ? StopIcon : PlayIcon, IsPlaying ? "Stop" : "Play")) TogglePlay();
            }

            DrawSelectKeyframeButton(NextKeyframeIcon, "Next Keyframe", Timeline.GetNextIndex(EditedAnimation));
            GUILayout.Space(8);

            using (new EditorGUI.DisabledScope(!HasPreview))
            {
                EditorGUI.BeginChangeCheck();
                ShowHandCurve = GUILayout.Toggle(ShowHandCurve, GetIconContent(HandCurveIcon, "Show Hand Curve"), GUI.skin.button, IconButtonOptions);
                if (EditorGUI.EndChangeCheck()) RefreshPreview();
            }

            string time = (Timeline.Time * EditedAnimation.PlayDuration).ToString("0.00", CultureInfo.InvariantCulture) + " of " + EditedAnimation.PlayDuration.ToString("0.00", CultureInfo.InvariantCulture) + " seconds";
            EndControlsRow(time);
        }

        private void DrawPreviewOptions()
        {
            ShowCameraSettings = EditorGUILayout.Foldout(ShowCameraSettings, "Preview Options", true);
            if (!ShowCameraSettings) return;

            EditorGUI.BeginChangeCheck();
            CameraOffset = EditorGUILayout.Vector3Field("Offset From Spine", CameraOffset);
            CameraFieldOfView = EditorGUILayout.Slider("Field Of View", CameraFieldOfView, 30, 120);

            if (Preview.BodyClips.Length > 0)
            {
                int clipIndex = EditorGUILayout.Popup("Body Animation", System.Array.IndexOf(Preview.BodyClips, Preview.BodyClip), Preview.BodyClips.Select(clip => clip.name).ToArray());
                if (clipIndex >= 0) Preview.BodyClip = Preview.BodyClips[clipIndex];
            }

            Preview.BodyClipTime = EditorGUILayout.Slider("Body Animation Time", Preview.BodyClipTime, 0, 1);
            if (EditorGUI.EndChangeCheck()) RefreshPreview();
        }

        private void DrawTimeline()
        {
            JUWizardStyles.DrawSectionHeader("Timeline");
            bool isAttack = !EditedAnimation.Loop && JUFPSAnimationAssetUtility.IsAttack(HasPreview ? GetCurrentAnimationSet() : null, Animation);

            JUFPSTimelineAction action = Timeline.Draw(EditedAnimation, isAttack);

            if (action == JUFPSTimelineAction.AddKeyframe)
            {
                AddKeyframe();
            }
            else if (action != JUFPSTimelineAction.None)
            {
                IsPlaying = false;
                RefreshPreview(isAnimationChanged: action == JUFPSTimelineAction.MoveKeyframes);
            }

            DrawEditControls();
        }

        private void DrawEditControls()
        {
            bool hasSelection = Timeline.SelectionCount > 0;

            BeginControlsArea();
            BeginControlsRow();
            if (DrawIconButton(AddKeyframeIcon, "Add Keyframe")) AddKeyframe();

            using (new EditorGUI.DisabledScope(!CanDeleteKeyframes))
            {
                if (DrawIconButton(DeleteKeyframeIcon, "Delete Selected Keyframes (Delete)")) DeleteKeyframes();
            }

            GUILayout.Space(8);

            using (new EditorGUI.DisabledScope(!hasSelection))
            {
                if (DrawIconButton(CopyKeyframeIcon, "Copy Selected Keyframes (Ctrl+C)")) CopyKeyframes();
            }

            using (new EditorGUI.DisabledScope(CopiedKeyframes.Count == 0))
            {
                if (DrawIconButton(PasteKeyframeIcon, "Paste Keyframes At Current Time (Ctrl+V)")) PasteKeyframes();
            }

            GUILayout.Space(8);
            if (DrawIconButton(MirrorKeyframeIcon, "Mirror Keyframes")) ShowMirrorMenu();

            GUILayout.Space(8);
            DrawSaveButtons();

            EndControlsRow(GetSelectionStatus());
            EditorGUILayout.EndVertical();
        }

        private string GetSelectionStatus()
        {
            if (Timeline.SelectionCount == 0) return "No keyframe selected";
            if (Timeline.SelectionCount > 1) return Timeline.SelectionCount + " keyframes selected";

            return "Keyframe " + (Timeline.SelectedIndex + 1) + " of " + EditedAnimation.Keyframes.Count;
        }

        private void DrawSaveButtons()
        {
            using (new EditorGUI.DisabledScope(!hasUnsavedChanges))
            {
                Color backgroundColor = GUI.backgroundColor;
                if (hasUnsavedChanges) GUI.backgroundColor = UnsavedChangesColor;

                bool isSaving = DrawIconButton(JUWizardIcons.SaveProfile, "Save Animation");
                GUI.backgroundColor = backgroundColor;

                if (hasUnsavedChanges && Event.current.type == EventType.Repaint) JUWizardStyles.DrawOutline(GUILayoutUtility.GetLastRect(), UnsavedChangesColor);

                if (isSaving)
                {
                    SaveAnimation();
                    GUIUtility.ExitGUI();
                }
            }

            if (DrawIconButton(JUWizardIcons.SaveAsNewProfile, "Save As New Animation"))
            {
                SaveAnimationAs();
                GUIUtility.ExitGUI();
            }
        }

        private void BeginControlsArea()
        {
            Rect areaRect = EditorGUILayout.BeginVertical();
            if (Event.current.type == EventType.Repaint) JUWindowElements.DrawArea(areaRect);
        }

        private void BeginControlsRow()
        {
            GUILayout.Space(4);
            EditorGUILayout.BeginHorizontal();
            GUILayout.Space(4);
        }

        private void EndControlsRow(string status)
        {
            GUILayout.FlexibleSpace();
            GUILayout.Label(status, EditorStyles.miniLabel, GUILayout.MinWidth(0), GUILayout.Height(22));
            GUILayout.Space(4);
            EditorGUILayout.EndHorizontal();
            GUILayout.Space(4);
        }

        private bool DrawIconButton(string iconName, string label)
        {
            return GUILayout.Button(GetIconContent(iconName, label), IconButtonOptions);
        }

        private GUIContent GetIconContent(string iconName, string label)
        {
            Texture icon = JUWizardIcons.Load(iconName);
            return new GUIContent(icon ? "" : label, icon, label);
        }

        private void DrawSelectKeyframeButton(string iconName, string label, int index)
        {
            using (new EditorGUI.DisabledScope(index < 0))
            {
                if (!DrawIconButton(iconName, label)) return;

                IsPlaying = false;
                Timeline.Select(EditedAnimation, index);
                RefreshPreview(isAnimationChanged: false);
            }
        }

        private void DrawTabs()
        {
            GUILayout.Space(8);

            GUIContent[] tabs =
            {
                JUWizardIcons.Content(KeyframeIcon, "Keyframe"),
                JUWizardIcons.Content(SettingsIcon, "Settings"),
                JUWizardIcons.Content(HandPoseIcon, "Hand Poses"),
                JUWizardIcons.Content(ImportIcon, "Import Clip")
            };

            Tab selectedTab = (Tab)GUILayout.Toolbar((int)CurrentTab, tabs, CustomEditorStyles.Toolbar());

            if (selectedTab != CurrentTab)
            {
                CurrentTab = selectedTab;
                RefreshPreview();
            }

            switch (CurrentTab)
            {
                case Tab.Keyframes: DrawKeyframeTab(); break;
                case Tab.Settings: DrawSettingsTab(); break;
                case Tab.HandPoses: DrawHandPosesTab(); break;
                case Tab.Import: DrawImportTab(); break;
            }
        }
        #endregion

        #region KEYFRAMES
        private void DrawKeyframeTab()
        {
            DrawHandSelector();
            if (HasPreview) DrawHandTools();

            JUFPSKeyframe keyframe = Timeline.GetSelectedKeyframe(EditedAnimation);

            if (keyframe == null)
            {
                JUWizardStyles.DrawNotice("Select a keyframe on the timeline to edit its values. Moving a hand on the Scene view creates a keyframe at the current time.", MessageType.Info);
                return;
            }

            JUWizardStyles.DrawSectionHeader("Keyframe " + (Timeline.SelectedIndex + 1));

            bool isKeyframeUsed = EditedAnimation.IsKeyframeUsed(keyframe);

            EditorGUI.BeginChangeCheck();
            float time = EditorGUILayout.Slider("Time", keyframe.Time, 0, 1);

            if (EditorGUI.EndChangeCheck())
            {
                Timeline.MoveSelectedKeyframes(EditedAnimation, time);
                RefreshPreview();
            }

            if (!isKeyframeUsed)
            {
                JUWizardStyles.DrawNotice("This keyframe is not used because there is another one at the same time. In a loop, 1 is the same time as 0. Move or delete it.", MessageType.Warning);
            }

            SerializedObject serializedAnimation = new SerializedObject(EditedAnimation);
            SerializedProperty property = serializedAnimation.FindProperty(nameof(JUFPSAnimation.Keyframes)).GetArrayElementAtIndex(Timeline.SelectedIndex);
            SerializedProperty hand = property.FindPropertyRelative(IsRightHandSelected ? nameof(JUFPSKeyframe.RightHand) : nameof(JUFPSKeyframe.LeftHand));

            EditorGUILayout.PropertyField(property.FindPropertyRelative(nameof(JUFPSKeyframe.StopOnKeyframe)));
            JUWizardStyles.DrawSectionHeader(GetHandName(IsRightHandSelected));

            if (HasPreview && !Preview.CanEditHand(EditedAnimation, IsRightHandSelected))
            {
                JUWizardStyles.DrawNotice("This hand follows the Opposite Hand Position of the item. Change the Support Hand option of the animation to move it.", MessageType.Info);
            }

            EditorGUILayout.PropertyField(hand.FindPropertyRelative(nameof(JUHandKeyframe.Position)));
            EditorGUILayout.PropertyField(hand.FindPropertyRelative(nameof(JUHandKeyframe.Rotation)));
            EditorGUILayout.PropertyField(hand.FindPropertyRelative(nameof(JUHandKeyframe.ElbowAngle)));
            EditorGUILayout.PropertyField(hand.FindPropertyRelative(nameof(JUHandKeyframe.ShoulderOffset)));
            EditorGUILayout.PropertyField(hand.FindPropertyRelative(nameof(JUHandKeyframe.HandPose)));

            if (serializedAnimation.ApplyModifiedProperties()) RefreshPreview();

            if (GUILayout.Button("Mirror To " + GetHandName(!IsRightHandSelected))) MirrorHand();
        }

        private void DrawHandSelector()
        {
            GUILayout.Space(6);

            EditorGUI.BeginChangeCheck();
            int selectedHand = GUILayout.Toolbar(IsRightHandSelected ? 0 : 1, HandNames);
            if (EditorGUI.EndChangeCheck()) SelectHand(selectedHand == 0);
        }

        private void DrawHandTools()
        {
            EditorGUILayout.BeginHorizontal();

            GUIContent[] handTools = { GetIconContent(MoveIcon, "Move"), GetIconContent(RotateIcon, "Rotate") };

            EditorGUI.BeginChangeCheck();
            int selectedTool = GUILayout.Toolbar(Tools.current == Tool.Rotate ? 1 : 0, handTools, GUILayout.Width(72), GUILayout.Height(22));
            if (EditorGUI.EndChangeCheck()) Tools.current = selectedTool == 1 ? Tool.Rotate : Tool.Move;

            if (GUILayout.Button("Find On Scene View", GUILayout.Height(22))) FrameHands();

            EditorGUILayout.EndHorizontal();
        }

        private void FrameHands()
        {
            SceneView sceneView = SceneView.lastActiveSceneView;
            if (!sceneView) return;

            Vector3 handsCenter = (Preview.GetArm(true).HandPosition + Preview.GetArm(false).HandPosition) * 0.5f;
            sceneView.Frame(new Bounds(handsCenter, Vector3.one * HandsFrameSize), false);
        }

        private void SelectHand(bool isRightHand)
        {
            IsRightHandSelected = isRightHand;
            GUIUtility.keyboardControl = 0;
            RefreshPreview();
        }

        private string GetHandName(bool isRightHand)
        {
            return isRightHand ? HandNames[0] : HandNames[1];
        }

        private void TogglePlay()
        {
            IsPlaying = !IsPlaying;
            LastPlayTime = EditorApplication.timeSinceStartup;
        }

        private void AddKeyframe()
        {
            int closeIndex = Timeline.GetCloseIndex(EditedAnimation);

            if (closeIndex >= 0)
            {
                IsPlaying = false;
                Timeline.Select(EditedAnimation, closeIndex);
                RefreshPreview(isAnimationChanged: false);
                return;
            }

            JUFPSKeyframe keyframe = new JUFPSKeyframe
            {
                Time = Timeline.Time,
                RightHand = GetHandAtCurrentTime(true),
                LeftHand = GetHandAtCurrentTime(false)
            };

            InsertKeyframe(keyframe, "Add FPS Keyframe");
        }

        private void CopyKeyframes()
        {
            if (Timeline.SelectionCount == 0) return;

            CopiedKeyframes.Clear();
            CopiedKeyframes.AddRange(Timeline.GetSelectedKeyframes(EditedAnimation).Select(keyframe => keyframe.Clone()));
        }

        // The first keyframe goes to the current time and the others keep the distance from it.
        private void PasteKeyframes()
        {
            if (CopiedKeyframes.Count == 0) return;

            List<JUFPSKeyframe> keyframes = CopiedKeyframes.Select(keyframe => keyframe.Clone()).ToList();
            float firstTime = keyframes[0].Time;
            float duration = keyframes[keyframes.Count - 1].Time - firstTime;
            float startTime = Mathf.Min(Timeline.Time, 1 - duration);

            foreach (JUFPSKeyframe keyframe in keyframes)
            {
                keyframe.Time = Mathf.Clamp01(startTime + keyframe.Time - firstTime);
            }

            IsPlaying = false;
            Undo.IncrementCurrentGroup();
            Undo.RecordObject(EditedAnimation, "Paste FPS Keyframes");

            EditedAnimation.Keyframes.RemoveAll(other => keyframes.Any(keyframe => Mathf.Abs(other.Time - keyframe.Time) < JUFPSAnimation.MinKeyframeInterval));
            EditedAnimation.Keyframes.AddRange(keyframes);
            EditedAnimation.SortKeyframes();
            EditorUtility.SetDirty(EditedAnimation);

            Timeline.SelectKeyframes(EditedAnimation, keyframes, keyframes[0]);
            RefreshPreview();
        }

        private void InsertKeyframe(JUFPSKeyframe keyframe, string undoName)
        {
            IsPlaying = false;

            Undo.IncrementCurrentGroup();
            Undo.RecordObject(EditedAnimation, undoName);
            EditedAnimation.Keyframes.Add(keyframe);
            EditedAnimation.SortKeyframes();
            EditorUtility.SetDirty(EditedAnimation);

            Timeline.Select(EditedAnimation, EditedAnimation.Keyframes.IndexOf(keyframe));
            RefreshPreview();
        }

        private JUHandKeyframe GetHandAtCurrentTime(bool isRightHand)
        {
            JUHandSample sample = EditedAnimation.Sample(isRightHand, Timeline.Time);
            JUHandPose handPose = sample.HandPoseBlend < 0.5f ? sample.HandPose : sample.NextHandPose;

            return new JUHandKeyframe(sample.Position, JUFPSAnimationPreview.ToSignedAngles(sample.Rotation), sample.ElbowAngle, handPose, sample.ShoulderOffset);
        }

        private void DeleteKeyframes()
        {
            if (!CanDeleteKeyframes) return;

            List<JUFPSKeyframe> keyframes = Timeline.GetSelectedKeyframes(EditedAnimation);

            IsPlaying = false;
            Undo.IncrementCurrentGroup();
            Undo.RecordObject(EditedAnimation, "Delete FPS Keyframes");
            EditedAnimation.Keyframes.RemoveAll(keyframes.Contains);
            EditorUtility.SetDirty(EditedAnimation);

            Timeline.SetTime(Timeline.Time);
            RefreshPreview();
        }

        private void MirrorHand()
        {
            JUFPSKeyframe keyframe = Timeline.GetSelectedKeyframe(EditedAnimation);
            JUHandKeyframe hand = IsRightHandSelected ? keyframe.RightHand : keyframe.LeftHand;

            SetHand(keyframe, !IsRightHandSelected, JUFPSKeyframeUtility.GetMirroredHand(hand), "Mirror FPS Hand");
        }

        private void ShowMirrorMenu()
        {
            GenericMenu menu = new GenericMenu();
            GUIContent selectedOption = new GUIContent("Selected Keyframes");

            if (Timeline.SelectionCount > 0)
            {
                menu.AddItem(selectedOption, false, MirrorSelectedKeyframes);
            }
            else
            {
                menu.AddDisabledItem(selectedOption);
            }

            menu.AddItem(new GUIContent("All Keyframes"), false, MirrorAllKeyframes);
            menu.ShowAsContext();
        }

        private void MirrorSelectedKeyframes()
        {
            Undo.RecordObject(EditedAnimation, "Mirror FPS Keyframes");

            foreach (JUFPSKeyframe keyframe in Timeline.GetSelectedKeyframes(EditedAnimation))
            {
                JUFPSKeyframeUtility.Mirror(keyframe, HasItem(true), HasItem(false));
            }

            EditorUtility.SetDirty(EditedAnimation);
            RefreshPreview();
        }

        private void MirrorAllKeyframes()
        {
            Undo.RecordObject(EditedAnimation, "Mirror FPS Animation");

            foreach (JUFPSKeyframe keyframe in EditedAnimation.Keyframes)
            {
                JUFPSKeyframeUtility.Mirror(keyframe, HasItem(true), HasItem(false));
            }

            // The damage and the offset follow the hands that changed sides.
            if (HasItem(true) == HasItem(false))
            {
                EditedAnimation.PositionOffset.x = -EditedAnimation.PositionOffset.x;
                EditedAnimation.RotationOffset.y = -EditedAnimation.RotationOffset.y;
                EditedAnimation.RotationOffset.z = -EditedAnimation.RotationOffset.z;

                bool useRightHandDamage = EditedAnimation.UseRightHandDamage;
                EditedAnimation.UseRightHandDamage = EditedAnimation.UseLeftHandDamage;
                EditedAnimation.UseLeftHandDamage = useRightHandDamage;
            }

            EditorUtility.SetDirty(EditedAnimation);
            RefreshPreview();
        }

        private bool HasItem(bool isRightHand)
        {
            return HasPreview && (isRightHand ? Preview.RightItem : Preview.LeftItem);
        }

        private void SetHand(JUFPSKeyframe keyframe, bool isRightHand, JUHandKeyframe hand, string undoName)
        {
            Undo.RecordObject(EditedAnimation, undoName);

            if (isRightHand)
            {
                keyframe.RightHand = hand;
            }
            else
            {
                keyframe.LeftHand = hand;
            }

            EditorUtility.SetDirty(EditedAnimation);
            RefreshPreview();
        }
        #endregion

        #region SHORTCUTS
        private void HandleShortcuts()
        {
            if (EditorGUIUtility.editingTextField) return;

            Event currentEvent = Event.current;

            if (currentEvent.type == EventType.KeyDown && currentEvent.keyCode == KeyCode.Delete)
            {
                currentEvent.Use();
                DeleteKeyframes();
                return;
            }

            bool isExecuting = currentEvent.type == EventType.ExecuteCommand;
            if (!isExecuting && currentEvent.type != EventType.ValidateCommand) return;

            string command = currentEvent.commandName;
            if (command != "Copy" && command != "Paste" && command != "Delete" && command != "SoftDelete") return;

            currentEvent.Use();
            if (!isExecuting) return;

            switch (command)
            {
                case "Copy": CopyKeyframes(); break;
                case "Paste": PasteKeyframes(); break;
                default: DeleteKeyframes(); break;
            }
        }
        #endregion

        #region ANIMATION
        private void DrawSettingsTab()
        {
            SerializedObject serializedAnimation = new SerializedObject(EditedAnimation);

            DrawFields(serializedAnimation, PlaybackFields);
            if (!EditedAnimation.Loop) DrawFields(serializedAnimation, AttackFields);

            if (serializedAnimation.ApplyModifiedProperties()) RefreshPreview();

            JUWizardStyles.DrawNotice("Motion adds breathing and steps while the game is running, it does not appear in the preview.", MessageType.Info);
        }

        private void DrawFields(SerializedObject serializedAnimation, string[] fieldNames)
        {
            foreach (string fieldName in fieldNames)
            {
                EditorGUILayout.PropertyField(serializedAnimation.FindProperty(fieldName), true);
            }
        }

        private void CreateAnimation(JUFPSAnimation original)
        {
            if (!ConfirmUnsavedChanges()) GUIUtility.ExitGUI();

            JUFPSAnimation animation = original ? Instantiate(original) : CreateInstance<JUFPSAnimation>();
            if (!original) animation.Keyframes.Add(GetFirstKeyframe());

            animation = JUFPSAnimationAssetUtility.SaveNewAsset(animation, "New FPS Animation", original ? original.name + " Copy" : "FPS Animation", "Animations");
            if (animation) LoadAnimation(animation);

            GUIUtility.ExitGUI();
        }

        // The hands with an item start on the wield position, the others start where the body animation leaves them.
        private JUFPSKeyframe GetFirstKeyframe()
        {
            JUFPSKeyframe keyframe = new JUFPSKeyframe
            {
                RightHand = new JUHandKeyframe(Vector3.zero, Vector3.zero),
                LeftHand = new JUHandKeyframe(Vector3.zero, Vector3.zero)
            };

            if (!HasPreview) return keyframe;

            Preview.SampleBody(Preview.BodyClip, Preview.BodyClipTime);
            if (!Preview.RightItem) keyframe.RightHand = Preview.GetHandKeyframe(true);
            if (!Preview.LeftItem) keyframe.LeftHand = Preview.GetHandKeyframe(false);

            return keyframe;
        }
        #endregion

        #region SAVE
        public override void SaveChanges()
        {
            SaveAnimation();
            base.SaveChanges();
        }

        private void LoadAnimation(JUFPSAnimation animation)
        {
            DestroyEditedAnimation();
            Animation = animation;
            EditedPose = null;

            if (Animation)
            {
                EditedAnimation = JUFPSAnimationAssetUtility.CreateEditableCopy(Animation);
                Timeline.Select(EditedAnimation, 0);
            }

            RefreshPreview();
        }

        private void DestroyEditedAnimation()
        {
            if (!EditedAnimation) return;

            Undo.ClearUndo(EditedAnimation);
            DestroyImmediate(EditedAnimation);
        }

        private void SaveAnimation()
        {
            // The file was deleted while the animation was open.
            if (!Animation)
            {
                SaveAnimationAs();
                return;
            }

            JUFPSAnimationAssetUtility.SaveChanges(EditedAnimation, Animation);
            RefreshPreview();
        }

        private void SaveAnimationAs()
        {
            JUFPSAnimation animation = Instantiate(EditedAnimation);
            animation.hideFlags = HideFlags.None;

            animation = JUFPSAnimationAssetUtility.SaveNewAsset(animation, "Save FPS Animation As", EditedAnimation.name + " Copy", "Animations");
            if (animation) LoadAnimation(animation);
        }

        // Returns false when the user cancels.
        private bool ConfirmUnsavedChanges()
        {
            if (!hasUnsavedChanges) return true;

            int option = EditorUtility.DisplayDialogComplex(WindowTitle, "Save the changes in " + EditedAnimation.name + "?", "Save", "Cancel", "Don't Save");
            if (option == 0) SaveAnimation();

            return option != 1;
        }
        #endregion

        #region HAND POSES
        private void DrawHandPosesTab()
        {
            DrawHandSelector();
            GUILayout.Space(4);

            EditorGUI.BeginChangeCheck();
            EditedPose = (JUHandPose)EditorGUILayout.ObjectField("Hand Pose", EditedPose, typeof(JUHandPose), false);
            if (EditorGUI.EndChangeCheck()) RefreshPreview();

            using (new EditorGUI.DisabledScope(!HasPreview))
            {
                if (GUILayout.Button("Store Current Hand As New Pose")) StoreCurrentHand();
            }

            if (!EditedPose)
            {
                JUWizardStyles.DrawNotice("Select a hand pose to adjust the fingers, or store the current hand of the preview.", MessageType.Info);
                return;
            }

            EditorGUILayout.BeginHorizontal();
            DrawUseOnKeyframeButton();
            DrawUseOnItemButton();
            EditorGUILayout.EndHorizontal();

            Editor.CreateCachedEditor(EditedPose, null, ref PoseEditor);

            EditorGUI.BeginChangeCheck();
            PoseEditor.OnInspectorGUI();
            if (EditorGUI.EndChangeCheck()) RefreshPreview();
        }

        private void DrawUseOnKeyframeButton()
        {
            JUFPSKeyframe keyframe = Timeline.GetSelectedKeyframe(EditedAnimation);

            using (new EditorGUI.DisabledScope(keyframe == null))
            {
                if (!GUILayout.Button("Use On Keyframe")) return;

                JUHandKeyframe hand = IsRightHandSelected ? keyframe.RightHand : keyframe.LeftHand;
                hand.HandPose = EditedPose;
                SetHand(keyframe, IsRightHandSelected, hand, "Set FPS Hand Pose");
            }
        }

        private void DrawUseOnItemButton()
        {
            JUHoldableItem item = HasPreview ? Preview.GetHandItem(EditedAnimation, IsRightHandSelected) : null;

            using (new EditorGUI.DisabledScope(!item))
            {
                if (GUILayout.Button(item ? "Use On " + item.name : "Use On Item")) SetItemPose(item);
            }
        }

        private void SetItemPose(JUHoldableItem previewItem)
        {
            JUHoldableItem item = Preview.GetOriginalItem(Character, previewItem);
            if (!item) return;

            Undo.RecordObject(item, "Set Item Hand Pose");

            if (IsRightHandSelected)
            {
                item.RightHandPose = EditedPose;
                previewItem.RightHandPose = EditedPose;
            }
            else
            {
                item.LeftHandPose = EditedPose;
                previewItem.LeftHandPose = EditedPose;
            }

            PrefabUtility.RecordPrefabInstancePropertyModifications(item);
            EditorUtility.SetDirty(item);
            RefreshPreview();
        }

        private void StoreCurrentHand()
        {
            JUHandPose pose = CreateInstance<JUHandPose>();
            Preview.ReadHandPose(pose, IsRightHandSelected);

            pose = JUFPSAnimationAssetUtility.SaveNewAsset(pose, "New Hand Pose", "Hand Pose", "Hand Poses");
            if (pose) EditedPose = pose;

            RefreshPreview();
            GUIUtility.ExitGUI();
        }
        #endregion

        #region IMPORT
        private void DrawImportTab()
        {
            GUILayout.Space(6);
            JUWizardStyles.DrawNotice("Replaces the keyframes with the hands of a humanoid animation clip.", MessageType.Info);

            ImportedClip = (AnimationClip)EditorGUILayout.ObjectField("Animation Clip", ImportedClip, typeof(AnimationClip), false);
            EditorGUILayout.MinMaxSlider("Range", ref ImportStart, ref ImportEnd, 0, 1);
            ImportKeyframeCount = EditorGUILayout.IntSlider("Keyframes", ImportKeyframeCount, 2, 24);
            ImportOffset = EditorGUILayout.Vector3Field("Offset", ImportOffset);

            using (new EditorGUI.DisabledScope(!ImportedClip || !ImportedClip.isHumanMotion || !HasPreview || ImportEnd <= ImportStart))
            {
                if (GUILayout.Button("Import Keyframes", GUILayout.Height(28))) ImportClip();
            }
        }

        private void ImportClip()
        {
            Undo.RecordObject(EditedAnimation, "Import FPS Keyframes");
            JUFPSAnimationImporter.Import(Preview, EditedAnimation, ImportedClip, ImportStart, ImportEnd, ImportKeyframeCount, ImportOffset);
            EditorUtility.SetDirty(EditedAnimation);

            Timeline.Select(EditedAnimation, 0);
            RefreshPreview();
        }
        #endregion

        #region SCENE VIEW
        private void DrawSceneHandles(SceneView sceneView)
        {
            if (!HasPreview || !EditedAnimation) return;
            if (ShowHandCurve) DrawSceneCurve();
            if (IsSceneCurveFocused) HandleShortcuts();
            if (IsPlaying) return;

            JUFPSAnimationHandles.DrawHandName(Preview, true, GetHandName(true));
            JUFPSAnimationHandles.DrawHandName(Preview, false, GetHandName(false));

            if (JUFPSAnimationHandles.DrawSelectHandButton(Preview, !IsRightHandSelected)) SelectHand(!IsRightHandSelected);
            if (!Preview.CanEditHand(EditedAnimation, IsRightHandSelected)) return;

            if (JUFPSAnimationHandles.DrawHand(Preview, IsRightHandSelected, out Vector3 handPosition, out Quaternion handRotation))
            {
                MoveHand(handPosition, handRotation);
            }
        }

        private void DrawSceneCurve()
        {
            int clickedKeyframe = HandCurve.DrawOnScene(Timeline);
            if (clickedKeyframe < 0) return;

            SelectCurveKeyframe(clickedKeyframe);
            IsSceneCurveFocused = true;
        }

        private void SelectCurveKeyframe(int index)
        {
            IsPlaying = false;
            GUIUtility.keyboardControl = 0;

            if (Event.current.shift)
            {
                Timeline.ToggleSelection(EditedAnimation, index);
            }
            else
            {
                Timeline.Select(EditedAnimation, index);
            }

            RefreshPreview(isAnimationChanged: false);
        }

        private void MoveHand(Vector3 handPosition, Quaternion handRotation)
        {
            if (Timeline.GetSelectedKeyframe(EditedAnimation) == null) AddKeyframe();

            JUFPSKeyframe keyframe = Timeline.GetSelectedKeyframe(EditedAnimation);
            JUHandKeyframe hand = IsRightHandSelected ? keyframe.RightHand : keyframe.LeftHand;

            Preview.SetHandPosition(EditedAnimation, IsRightHandSelected, handPosition, handRotation, ref hand);
            SetHand(keyframe, IsRightHandSelected, hand, "Move FPS Hand");
        }
        #endregion
    }
}

#endif

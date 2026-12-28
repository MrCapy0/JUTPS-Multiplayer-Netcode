
#if UNITY_EDITOR

using UnityEngine;
using UnityEditor;
using JUTPSEditor.Utility;

namespace JUTPSEditor
{
    public class JUItemAlignmentTool : EditorWindow
    {
        private enum Tab
        {
            Tool,
            Help
        }

        private Tab CurrentTab;
        private bool IsAimMode;

        private Transform SelectedTransform => Selection.activeTransform;


        [MenuItem("Window/JUTPS Tools/Item Alignment Tool")]
        public static void ShowWindow()
        {
            GetWindow<JUItemAlignmentTool>("JU Item Alignment Tool");
        }

        private void OnEnable()
        {
            Selection.selectionChanged += Repaint;
        }

        private void OnDisable()
        {
            Selection.selectionChanged -= Repaint;
        }

        private void OnGUI()
        {
            DrawTitle();

            if (SelectedTransform == null)
            {
                EditorGUILayout.HelpBox("Select an object to adjust.", MessageType.Warning);
            }

            EditorGUILayout.Space(8);

            CurrentTab = (Tab)GUILayout.Toolbar((int)CurrentTab, new[] { "Tool", "Help" }, JUTPSEditor.CustomEditorStyles.Toolbar());

            EditorGUILayout.Space(10);

            switch (CurrentTab)
            {
                case Tab.Tool:
                    DrawToolTab();
                    break;

                case Tab.Help:
                    DrawHelpTab();
                    break;
            }
        }

        private void DrawTitle()
        {
            EditorGUILayout.Space(8);

            JUTPSEditor.CustomEditorUtilities.JUTPSTitle("Item Alignment Tool");
            EditorGUILayout.LabelField("Adjust item transforms, align weapon sight with camera and save changes in play mode");

            EditorGUILayout.Space(8);
            EditorGUILayout.LabelField("", GUI.skin.horizontalSlider);
        }

        private void DrawToolTab()
        {
            if (GUILayout.Button("Select Current Player Item", GUILayout.Height(30)))
                SelectCurrentPlayerItem();

            EditorGUILayout.Space(5);

            using (new EditorGUI.DisabledScope(SelectedTransform == null))
            {
                bool newAimMode = GUILayout.Toggle(IsAimMode, "Force Player Aim Mode", "Button", GUILayout.Height(30));

                if (newAimMode)
                {
                    GameObject player = GameObject.FindGameObjectWithTag("Player");
                    if(player != null)
                    {
                        JUTPS.JUCharacterController player_controller = player.GetComponent<JUTPS.JUCharacterController>();
                        if (player_controller != null)
                        {
                            player_controller.AimMode = JUTPS.CharacterBrain.JUCharacterBrain.PressAimMode.OnePressToAim;
                            if (player_controller.IsAiming == false)
                            {
                                player_controller.FiringMode = true;
                                player_controller.FiringModeIK = true;
                                player_controller.BlockFireModeOnCursorVisible = false;
                                player_controller._AimScope();
                            }
                        }
                        else
                        {
                            EditorGUILayout.HelpBox("Could not find a player with JU Character Controller", MessageType.Warning);
                        }
                    }
                }

                IsAimMode = newAimMode;

                EditorGUILayout.Space(5);

                if (GUILayout.Button("Align with current camera rotation", GUILayout.Height(30)))
                    AlignWithCameraRotation();

                EditorGUILayout.Space(5);

                if (GUILayout.Button("Save Transform Changes", GUILayout.Height(30)))
                    SaveTransformAlterations();
            }
        }

        private void DrawHelpTab()
        {
            EditorGUILayout.LabelField("About", EditorStyles.boldLabel);

            EditorGUILayout.HelpBox(
                "JU Item Alignment Tool helps you align and save item transforms inside Play Mode, it helps align weapons sights and item positions",
                MessageType.Info
            );

            EditorGUILayout.Space(8);

            EditorGUILayout.LabelField("How to use", EditorStyles.boldLabel);

            EditorGUILayout.HelpBox(
                "1. Click Select Current Player Item or select the item you want to adjust in the Hierarchy.\n\n" +
                "2. Enable Force Player Aim Mode if your selected item is a weapon\n\n" +
                "3. Click Align with current camera rotation to match the selected weapon's rotation.\n\n" +
                "4. Click Save Transform Changes to preserve the current local position, rotation and scale after exiting Play Mode.",
                MessageType.None
            );
        }

        private void SelectCurrentPlayerItem()
        {
            GameObject player = GameObject.FindGameObjectWithTag("Player");
            if (player == null) return;

            JUTPS.JUCharacterController playerController = player.GetComponent<JUTPS.JUCharacterController>();
            if (playerController == null) return;

            JUTPS.ItemSystem.JUHoldableItem currentItem = playerController.HoldableItemInUseRightHand;

            if (currentItem == null)
            {
                currentItem = playerController.HoldableItemInUseLeftHand;
            }

            if (currentItem == null)
            {
                ShowNotification(new GUIContent("The player is not holding an item"));
                return;
            }

            Selection.activeGameObject = currentItem.gameObject;
            EditorGUIUtility.PingObject(currentItem.gameObject);
        }

        private void AlignWithCameraRotation()
        {
            if (SelectedTransform == null) return;

            Camera mainCamera = Camera.main;

            if (mainCamera == null)
            {
                Debug.LogWarning("JU Item Alignment Tool: Main Camera not found.");
                return;
            }

            Undo.RecordObject(SelectedTransform, "Align Item With Camera");
            SelectedTransform.rotation = mainCamera.transform.rotation;

            EditorUtility.SetDirty(SelectedTransform);
        }

        private void SaveTransformAlterations()
        {
            if (SelectedTransform == null) return;

            JU_SaveTransformInRuntime.SaveTransform(SelectedTransform);
        }
    }
}

#endif

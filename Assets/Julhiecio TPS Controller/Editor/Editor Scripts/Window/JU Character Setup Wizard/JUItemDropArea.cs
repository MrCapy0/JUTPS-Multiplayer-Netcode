#if UNITY_EDITOR

using System.Collections.Generic;
using JUTPS.ItemSystem;
using UnityEditor;
using UnityEngine;

namespace JUTPSEditor
{
    public static class JUItemDropArea
    {
        private const float DropAreaHeight = 48;

        private static GUIStyle dropAreaStyle;

        public static List<GameObject> Draw(GameObject character, List<string> warnings)
        {
            List<GameObject> addedItems = new List<GameObject>();
            bool isCharacterValid = character != null && JUItemProfileUtility.IsHumanoid(character.GetComponent<Animator>());

            if (dropAreaStyle == null)
            {
                dropAreaStyle = new GUIStyle(EditorStyles.helpBox) { alignment = TextAnchor.MiddleCenter, fontSize = 11 };
            }

            Rect dropRect = GUILayoutUtility.GetRect(0, DropAreaHeight, GUILayout.ExpandWidth(true));
            string message = isCharacterValid ? "Drop item prefabs here" : "Select a humanoid character to drop items";

            EditorGUI.BeginDisabledGroup(!isCharacterValid);
            GUI.Box(dropRect, message, dropAreaStyle);
            EditorGUI.EndDisabledGroup();

            Event currentEvent = Event.current;
            if (!isCharacterValid || !dropRect.Contains(currentEvent.mousePosition)) return addedItems;

            switch (currentEvent.type)
            {
                case EventType.DragUpdated:
                    DragAndDrop.visualMode = HasItemPrefab(DragAndDrop.objectReferences) ? DragAndDropVisualMode.Copy : DragAndDropVisualMode.Rejected;
                    currentEvent.Use();
                    break;
                case EventType.DragPerform:
                    DragAndDrop.AcceptDrag();
                    AddDroppedItems(character, DragAndDrop.objectReferences, addedItems, warnings);
                    currentEvent.Use();
                    break;
            }

            return addedItems;
        }

        public static bool IsItemPrefab(GameObject prefab)
        {
            return prefab != null && PrefabUtility.IsPartOfPrefabAsset(prefab) && prefab.GetComponentInChildren<JUItem>(true) != null;
        }

        private static void AddDroppedItems(GameObject character, Object[] droppedObjects, List<GameObject> addedItems, List<string> warnings)
        {
            int undoGroup = Undo.GetCurrentGroup();

            foreach (Object droppedObject in droppedObjects)
            {
                GameObject prefab = droppedObject as GameObject;

                if (!IsItemPrefab(prefab))
                {
                    warnings.Add($"'{droppedObject.name}' is not an item prefab.");
                    continue;
                }

                GameObject itemInstance = JUItemProfileUtility.InstantiateItemOnCharacter(character, prefab, warnings);
                if (itemInstance != null) addedItems.Add(itemInstance);
            }

            Undo.CollapseUndoOperations(undoGroup);
        }

        private static bool HasItemPrefab(Object[] droppedObjects)
        {
            foreach (Object droppedObject in droppedObjects)
            {
                if (IsItemPrefab(droppedObject as GameObject)) return true;
            }

            return false;
        }
    }
}

#endif

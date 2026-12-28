#if UNITY_EDITOR

using System.Collections.Generic;
using JUTPS.ItemSystem;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace JUTPSEditor
{
    public enum JUModelForwardAxis { PositiveZ, NegativeZ, PositiveX, NegativeX, PositiveY, NegativeY }

    public enum JUExistingPrefabAction { Update, Skip, CreateCopy }

#if UNITY_6000_5_OR_NEWER
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
#endif
    public static partial class JUItemBatchUtility
    {
        private const float DropAreaHeight = 48;
        private const string UndoName = "Batch Item Setup";

        private static readonly Quaternion[] ModelRotations =
        {
            Quaternion.identity,
            Quaternion.Euler(0, 180, 0),
            Quaternion.Euler(0, -90, 0),
            Quaternion.Euler(0, 90, 0),
            Quaternion.Euler(90, 0, 0),
            Quaternion.Euler(-90, 0, 0)
        };

        private static GUIStyle dropAreaStyle;

        #region DROP AREA
        public static List<GameObject> DrawDropArea()
        {
            List<GameObject> droppedSources = new List<GameObject>();

            if (dropAreaStyle == null)
            {
                dropAreaStyle = new GUIStyle(EditorStyles.helpBox) { alignment = TextAnchor.MiddleCenter, fontSize = 11 };
            }

            Rect dropRect = GUILayoutUtility.GetRect(0, DropAreaHeight, GUILayout.ExpandWidth(true));
            GUI.Box(dropRect, "Drop models, item prefabs or folders here", dropAreaStyle);

            Event currentEvent = Event.current;
            if (!dropRect.Contains(currentEvent.mousePosition)) return droppedSources;

            switch (currentEvent.type)
            {
                case EventType.DragUpdated:
                    DragAndDrop.visualMode = HasSource(DragAndDrop.objectReferences) ? DragAndDropVisualMode.Copy : DragAndDropVisualMode.Rejected;
                    currentEvent.Use();
                    break;
                case EventType.DragPerform:
                    DragAndDrop.AcceptDrag();
                    CollectSources(DragAndDrop.objectReferences, droppedSources);
                    currentEvent.Use();
                    break;
            }

            return droppedSources;
        }

        private static void CollectSources(Object[] droppedObjects, List<GameObject> sources)
        {
            foreach (Object droppedObject in droppedObjects)
            {
                string assetPath = AssetDatabase.GetAssetPath(droppedObject);

                if (!AssetDatabase.IsValidFolder(assetPath))
                {
                    if (IsSource(droppedObject as GameObject)) sources.Add((GameObject)droppedObject);
                    continue;
                }

                foreach (string guid in AssetDatabase.FindAssets("t:GameObject", new[] { assetPath }))
                {
                    GameObject source = AssetDatabase.LoadAssetAtPath<GameObject>(AssetDatabase.GUIDToAssetPath(guid));
                    if (IsSource(source)) sources.Add(source);
                }
            }
        }

        private static bool HasSource(Object[] droppedObjects)
        {
            foreach (Object droppedObject in droppedObjects)
            {
                if (AssetDatabase.IsValidFolder(AssetDatabase.GetAssetPath(droppedObject)) || IsSource(droppedObject as GameObject)) return true;
            }

            return false;
        }

        public static bool IsSource(GameObject source)
        {
            return source != null && EditorUtility.IsPersistent(source) && source.GetComponentInChildren<Renderer>(true) != null;
        }

        public static bool IsItemPrefab(GameObject source)
        {
            return source.GetComponent<JUItem>() != null;
        }

        public static Quaternion GetModelRotation(JUModelForwardAxis forwardAxis)
        {
            return ModelRotations[(int)forwardAxis];
        }
        #endregion

        #region BATCH
        public static int CountPrefabsToUpdate(List<GameObject> sources, string outputFolder, JUExistingPrefabAction existingPrefabAction)
        {
            int prefabCount = 0;

            foreach (GameObject source in sources)
            {
                if (source == null) continue;

                if (IsItemPrefab(source) || (existingPrefabAction == JUExistingPrefabAction.Update && FindExistingItemPrefab(source, outputFolder) != null))
                {
                    prefabCount++;
                }
            }

            return prefabCount;
        }

        public static JUProfileReport ProcessItems(List<GameObject> sources, JUItemSetupProfile profile, string outputFolder, JUModelForwardAxis forwardAxis, JUExistingPrefabAction existingPrefabAction, bool isRemovingDisabledScripts)
        {
            JUProfileReport report = new JUProfileReport();

            try
            {
                for (int i = 0; i < sources.Count; i++)
                {
                    GameObject source = sources[i];
                    if (source == null) continue;

                    EditorUtility.DisplayProgressBar("Batch Item Setup", source.name, (float)i / sources.Count);
                    ProcessItem(source, profile, outputFolder, forwardAxis, existingPrefabAction, isRemovingDisabledScripts, report);
                }
            }
            finally
            {
                EditorUtility.ClearProgressBar();
                AssetDatabase.SaveAssets();
            }

            return report;
        }

        private static void ProcessItem(GameObject source, JUItemSetupProfile profile, string outputFolder, JUModelForwardAxis forwardAxis, JUExistingPrefabAction existingPrefabAction, bool isRemovingDisabledScripts, JUProfileReport report)
        {
            if (IsItemPrefab(source))
            {
                UpdateItemPrefab(source, profile, isRemovingDisabledScripts, report);
            }
            else if (source.GetComponentInChildren<JUItem>(true) != null)
            {
                report.Warnings.Add($"'{source.name}' has items inside it and was skipped. Drop the item prefabs instead.");
            }
            else if (!AssetDatabase.IsValidFolder(outputFolder))
            {
                report.Warnings.Add($"'{source.name}' was skipped because the output folder '{outputFolder}' does not exist.");
            }
            else
            {
                CreateOrUpdateItemPrefab(source, profile, outputFolder, forwardAxis, existingPrefabAction, isRemovingDisabledScripts, report);
            }
        }

        private static void CreateOrUpdateItemPrefab(GameObject source, JUItemSetupProfile profile, string outputFolder, JUModelForwardAxis forwardAxis, JUExistingPrefabAction existingPrefabAction, bool isRemovingDisabledScripts, JUProfileReport report)
        {
            string prefabPath = GetOutputPath(source, outputFolder);
            GameObject existingPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);

            if (existingPrefab == null)
            {
                CreateItemPrefab(source, profile, prefabPath, forwardAxis, isRemovingDisabledScripts, report);
                return;
            }

            switch (existingPrefabAction)
            {
                case JUExistingPrefabAction.Skip:
                    report.Warnings.Add($"'{source.name}' was skipped because '{prefabPath}' already exists.");
                    break;
                case JUExistingPrefabAction.Update when IsItemPrefab(existingPrefab):
                    UpdateItemPrefab(existingPrefab, profile, isRemovingDisabledScripts, report);
                    break;
                default:
                    CreateItemPrefab(source, profile, AssetDatabase.GenerateUniqueAssetPath(prefabPath), forwardAxis, isRemovingDisabledScripts, report);
                    break;
            }
        }

        private static GameObject FindExistingItemPrefab(GameObject source, string outputFolder)
        {
            GameObject existingPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(GetOutputPath(source, outputFolder));
            return existingPrefab != null && IsItemPrefab(existingPrefab) ? existingPrefab : null;
        }

        private static string GetOutputPath(GameObject source, string outputFolder)
        {
            return $"{outputFolder}/{source.name}.prefab";
        }

        private static void CreateItemPrefab(GameObject source, JUItemSetupProfile profile, string prefabPath, JUModelForwardAxis forwardAxis, bool isRemovingDisabledScripts, JUProfileReport report)
        {
            int undoGroup = BeginUndoGroup();

            GameObject itemObject = new GameObject(source.name);
            Undo.RegisterCreatedObjectUndo(itemObject, UndoName);

            try
            {
                GameObject model = (GameObject)PrefabUtility.InstantiatePrefab(source, itemObject.transform);
                model.transform.localRotation = GetModelRotation(forwardAxis);

                if (!AddItemReport(report, JUItemSetupUtility.SetupItem(itemObject, profile, isRemovingDisabledScripts))) return;

                PrefabUtility.SaveAsPrefabAsset(itemObject, prefabPath, out bool isSaved);

                if (!isSaved) report.Warnings.Add($"'{source.name}' could not be saved to '{prefabPath}'.");
            }
            finally
            {
                Undo.RevertAllDownToGroup(undoGroup);
                if (itemObject != null) Object.DestroyImmediate(itemObject);
            }
        }

        private static void UpdateItemPrefab(GameObject prefab, JUItemSetupProfile profile, bool isRemovingDisabledScripts, JUProfileReport report)
        {
            string prefabPath = AssetDatabase.GetAssetPath(prefab);
            GameObject prefabContents = PrefabUtility.LoadPrefabContents(prefabPath);
            int undoGroup = BeginUndoGroup();

            try
            {
                if (!AddItemReport(report, JUItemSetupUtility.SetupItem(prefabContents, profile, isRemovingDisabledScripts))) return;

                PrefabUtility.SaveAsPrefabAsset(prefabContents, prefabPath, out bool isSaved);
                if (!isSaved) report.Warnings.Add($"'{prefab.name}' could not be saved.");
            }
            finally
            {
                Undo.RevertAllDownToGroup(undoGroup);
                PrefabUtility.UnloadPrefabContents(prefabContents);
            }
        }

        private static bool AddItemReport(JUProfileReport report, JUProfileReport itemReport)
        {
            report.AppliedComponentCount += itemReport.AppliedComponentCount;
            report.AddedComponentCount += itemReport.AddedComponentCount;
            report.ItemCount += itemReport.ItemCount;
            report.Warnings.AddRange(itemReport.Warnings);

            return itemReport.ItemCount > 0;
        }

        private static int BeginUndoGroup()
        {
            Undo.IncrementCurrentGroup();
            Undo.SetCurrentGroupName(UndoName);
            return Undo.GetCurrentGroup();
        }
        #endregion
    }
}

#endif

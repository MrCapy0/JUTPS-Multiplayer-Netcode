#if UNITY_EDITOR

using System;
using System.Collections.Generic;
using JUTPS.ItemSystem;
using UnityEditor;
using UnityEngine;

namespace JUTPSEditor
{
    [Serializable]
    public class JUItemAdjustSession
    {
        [SerializeField] private JUItem adjustingItem;
        [SerializeField] private bool wasAdjustingItemActive;
        [SerializeField] private HideFlags adjustingItemHideFlags;
        [SerializeField] private List<GameObject> hiddenObjects = new List<GameObject>();
        [SerializeField] private List<bool> hiddenObjectsActiveStates = new List<bool>();
        [SerializeField] private List<GameObject> activatedParents = new List<GameObject>();
        [SerializeField] private bool wasHiddenInScene;
        [SerializeField] private bool wasPickingDisabled;
        [SerializeField] private Vector3 startLocalPosition;
        [SerializeField] private Quaternion startLocalRotation;
        [SerializeField] private Vector3 startLocalScale;

        public JUItem AdjustingItem => adjustingItem;
        public bool IsAdjusting => adjustingItem != null;
        public bool IsItemMissing => adjustingItem == null && (hiddenObjects.Count > 0 || activatedParents.Count > 0);

        public void Begin(GameObject character, JUItem item)
        {
            Finish();

            adjustingItem = item;
            wasAdjustingItemActive = item.gameObject.activeSelf;
            adjustingItemHideFlags = item.gameObject.hideFlags;
            startLocalPosition = item.transform.localPosition;
            startLocalRotation = item.transform.localRotation;
            startLocalScale = item.transform.localScale;

            HideOtherItems(character, item);
            ForceItemVisible(character, item);

            Selection.activeGameObject = item.gameObject;
            EditorGUIUtility.PingObject(item.gameObject);

            if (SceneView.lastActiveSceneView != null)
            {
                SceneView.lastActiveSceneView.FrameSelected();
            }
        }

        public void Cancel()
        {
            if (!IsAdjusting) return;

            Transform itemTransform = adjustingItem.transform;
            Undo.RecordObject(itemTransform, "Cancel Item Adjust");

            itemTransform.localPosition = startLocalPosition;
            itemTransform.localRotation = startLocalRotation;
            itemTransform.localScale = startLocalScale;

            Finish();
        }

        public bool Finish()
        {
            bool hasPoseChanged = HasPoseChanged();

            for (int i = 0; i < hiddenObjects.Count; i++)
            {
                if (hiddenObjects[i] != null) hiddenObjects[i].SetActive(hiddenObjectsActiveStates[i]);
            }

            if (adjustingItem != null)
            {
                RestoreSceneVisibility(adjustingItem.gameObject);
                adjustingItem.gameObject.SetActive(wasAdjustingItemActive);
                adjustingItem.gameObject.hideFlags = adjustingItemHideFlags;
            }

            foreach (GameObject activatedParent in activatedParents)
            {
                if (activatedParent != null) activatedParent.SetActive(false);
            }

            hiddenObjects.Clear();
            hiddenObjectsActiveStates.Clear();
            activatedParents.Clear();
            adjustingItem = null;

            EditorApplication.RepaintHierarchyWindow();
            return hasPoseChanged;
        }

        private void HideOtherItems(GameObject character, JUItem item)
        {
            foreach (JUItem otherItem in character.GetComponentsInChildren<JUItem>(true))
            {
                bool isRelatedToAdjustingItem = otherItem.transform.IsChildOf(item.transform) || item.transform.IsChildOf(otherItem.transform);
                if (isRelatedToAdjustingItem) continue;

                hiddenObjects.Add(otherItem.gameObject);
                hiddenObjectsActiveStates.Add(otherItem.gameObject.activeSelf);
                otherItem.gameObject.SetActive(false);
            }
        }

        private void ForceItemVisible(GameObject character, JUItem item)
        {
            for (Transform current = item.transform.parent; current != null && current != character.transform; current = current.parent)
            {
                if (current.gameObject.activeSelf) continue;

                activatedParents.Add(current.gameObject);
                current.gameObject.SetActive(true);
            }

            item.gameObject.SetActive(true);
            item.gameObject.hideFlags &= ~(HideFlags.HideInHierarchy | HideFlags.HideInInspector);
            ForceSceneVisibility(item.gameObject);
            EditorApplication.RepaintHierarchyWindow();
        }

        private void ForceSceneVisibility(GameObject itemObject)
        {
            SceneVisibilityManager sceneVisibility = SceneVisibilityManager.instance;

            wasHiddenInScene = !sceneVisibility.AreAllDescendantsVisible(itemObject);
            wasPickingDisabled = sceneVisibility.IsPickingDisabled(itemObject);

            if (wasHiddenInScene) sceneVisibility.Show(itemObject, true);
            if (wasPickingDisabled) sceneVisibility.EnablePicking(itemObject, true);
        }

        private void RestoreSceneVisibility(GameObject itemObject)
        {
            SceneVisibilityManager sceneVisibility = SceneVisibilityManager.instance;

            if (wasHiddenInScene) sceneVisibility.Hide(itemObject, true);
            if (wasPickingDisabled) sceneVisibility.DisablePicking(itemObject, true);

            wasHiddenInScene = false;
            wasPickingDisabled = false;
        }

        private bool HasPoseChanged()
        {
            if (adjustingItem == null) return false;

            Transform itemTransform = adjustingItem.transform;
            return itemTransform.localPosition != startLocalPosition || itemTransform.localRotation != startLocalRotation || itemTransform.localScale != startLocalScale;
        }
    }

    [Serializable]
    public class JUHandItemsEditSession
    {
        private const string PivotName = "Hand Items Pivot";
        private const string UndoName = "Edit Hand Items";

        [SerializeField] private GameObject pivotObject;
        [SerializeField] private int undoGroup;
        [SerializeField] private List<Transform> items = new List<Transform>();
        [SerializeField] private List<Vector3> pivotSpacePositions = new List<Vector3>();
        [SerializeField] private List<Quaternion> pivotSpaceRotations = new List<Quaternion>();
        [SerializeField] private List<Vector3> pivotSpaceScales = new List<Vector3>();
        [SerializeField] private List<Vector3> originalLocalPositions = new List<Vector3>();
        [SerializeField] private List<Quaternion> originalLocalRotations = new List<Quaternion>();
        [SerializeField] private List<Vector3> originalLocalScales = new List<Vector3>();

        public bool IsEditing => pivotObject != null;
        public Transform Pivot => pivotObject != null ? pivotObject.transform : null;

        public void Begin(Transform hand, List<JUHoldableItem> handItems)
        {
            Apply();

            Undo.IncrementCurrentGroup();
            Undo.SetCurrentGroupName(UndoName);
            undoGroup = Undo.GetCurrentGroup();

            pivotObject = new GameObject(PivotName) { hideFlags = HideFlags.DontSave };
            pivotObject.transform.SetParent(hand, false);
            Undo.RegisterCreatedObjectUndo(pivotObject, UndoName);

            foreach (JUHoldableItem item in handItems)
            {
                Transform itemTransform = item.transform;

                items.Add(itemTransform);
                pivotSpacePositions.Add(Vector3.zero);
                pivotSpaceRotations.Add(Quaternion.identity);
                pivotSpaceScales.Add(Vector3.one);
                originalLocalPositions.Add(itemTransform.localPosition);
                originalLocalRotations.Add(itemTransform.localRotation);
                originalLocalScales.Add(itemTransform.localScale);

                CaptureItemOffset(items.Count - 1);
            }

            pivotObject.transform.hasChanged = false;
            Selection.activeGameObject = pivotObject;
        }

        public void SetPivotLocalPose(Vector3 localPosition, Vector3 localEulerAngles, Vector3 localScale)
        {
            if (!IsEditing) return;

            Transform pivot = Pivot;
            Undo.RecordObject(pivot, UndoName);

            pivot.localPosition = localPosition;
            pivot.localEulerAngles = localEulerAngles;
            pivot.localScale = localScale;

            SyncItemsWithPivot();
        }

        public void SyncItemsWithPivot()
        {
            if (!IsEditing) return;

            Transform pivot = Pivot;

            for (int i = 0; i < items.Count; i++)
            {
                if (items[i] != null && items[i].hasChanged) CaptureItemOffset(i);
            }

            if (!pivot.hasChanged) return;

            for (int i = 0; i < items.Count; i++)
            {
                Transform itemTransform = items[i];
                if (itemTransform == null) continue;

                Undo.RecordObject(itemTransform, UndoName);
                itemTransform.SetPositionAndRotation(pivot.TransformPoint(pivotSpacePositions[i]), pivot.rotation * pivotSpaceRotations[i]);
                itemTransform.localScale = Vector3.Scale(pivotSpaceScales[i], pivot.localScale);
                itemTransform.hasChanged = false;
            }

            pivot.hasChanged = false;
        }

        public void AlignItems(int axisIndex)
        {
            if (!IsEditing) return;

            Transform pivot = Pivot;
            Vector3 axisDirection = axisIndex == 0 ? pivot.right : axisIndex == 1 ? pivot.up : pivot.forward;

            for (int i = 0; i < items.Count; i++)
            {
                Transform itemTransform = items[i];
                if (itemTransform == null) continue;

                Undo.RecordObject(itemTransform, UndoName);
                itemTransform.rotation = Quaternion.FromToRotation(itemTransform.forward, axisDirection) * itemTransform.rotation;
                CaptureItemOffset(i);
            }
        }

        public bool Apply()
        {
            if (!IsEditing)
            {
                ClearState();
                return false;
            }

            SyncItemsWithPivot();

            bool hasChanges = false;

            for (int i = 0; i < items.Count; i++)
            {
                Transform itemTransform = items[i];
                if (itemTransform == null) continue;

                hasChanges |= itemTransform.localPosition != originalLocalPositions[i] || itemTransform.localRotation != originalLocalRotations[i] || itemTransform.localScale != originalLocalScales[i];
            }

            Undo.DestroyObjectImmediate(pivotObject);
            Undo.CollapseUndoOperations(undoGroup);

            ClearState();
            return hasChanges;
        }

        public void Cancel()
        {
            if (IsEditing)
            {
                for (int i = 0; i < items.Count; i++)
                {
                    Transform itemTransform = items[i];
                    if (itemTransform == null) continue;

                    Undo.RecordObject(itemTransform, UndoName);
                    itemTransform.localPosition = originalLocalPositions[i];
                    itemTransform.localRotation = originalLocalRotations[i];
                    itemTransform.localScale = originalLocalScales[i];
                }

                Undo.DestroyObjectImmediate(pivotObject);
                Undo.CollapseUndoOperations(undoGroup);
            }

            ClearState();
        }

        private void CaptureItemOffset(int itemIndex)
        {
            Transform pivot = Pivot;
            Transform itemTransform = items[itemIndex];

            pivotSpacePositions[itemIndex] = pivot.InverseTransformPoint(itemTransform.position);
            pivotSpaceRotations[itemIndex] = Quaternion.Inverse(pivot.rotation) * itemTransform.rotation;
            pivotSpaceScales[itemIndex] = DivideScale(itemTransform.localScale, pivot.localScale);
            itemTransform.hasChanged = false;
        }

        private static Vector3 DivideScale(Vector3 scale, Vector3 divisor)
        {
            return new Vector3(
                divisor.x != 0 ? scale.x / divisor.x : scale.x,
                divisor.y != 0 ? scale.y / divisor.y : scale.y,
                divisor.z != 0 ? scale.z / divisor.z : scale.z);
        }

        private void ClearState()
        {
            pivotObject = null;
            items.Clear();
            pivotSpacePositions.Clear();
            pivotSpaceRotations.Clear();
            pivotSpaceScales.Clear();
            originalLocalPositions.Clear();
            originalLocalRotations.Clear();
            originalLocalScales.Clear();
        }
    }

    public static class JUItemAdjustUtility
    {
        public static List<JUHoldableItem> GetHandItems(Animator animator, bool isRightHand)
        {
            Transform hand = GetHand(animator, isRightHand);
            return hand != null ? new List<JUHoldableItem>(hand.GetComponentsInChildren<JUHoldableItem>(true)) : new List<JUHoldableItem>();
        }

        public static Transform GetHand(Animator animator, bool isRightHand)
        {
            return animator.GetBoneTransform(isRightHand ? HumanBodyBones.RightHand : HumanBodyBones.LeftHand);
        }
    }
}

#endif

#if UNITY_EDITOR

using System.Collections.Generic;
using JUTPS.ItemSystem;
using UnityEditor;
using UnityEngine;

namespace JUTPS.CustomEditors
{
    [CustomEditor(typeof(JUItem), true)]
    public class JUItemEditor : JUTabEditor
    {
        private const float MaxCellSize = 40;
        private const float MaxGridHeight = 160;
        private const float InspectorMargin = 40;

        private static readonly string[] ItemProperties =
        {
            nameof(JUItem.ItemFilterTag),
            nameof(JUItem.ItemIcon),
            nameof(JUItem.Unlocked),
            nameof(JUItem.ItemQuantity),
            nameof(JUItem.MaxItemQuantity),
            nameof(JUItem.ItemName),
            nameof(JUItem.ItemSwitchID),
            nameof(JUItem.CanUseItem),
            nameof(JUItem.DropEntireStack)
        };

        private static readonly string[] InventoryGridProperties =
        {
            nameof(JUItem.CanBeRotated),
            nameof(JUItem.SlotWidth),
            nameof(JUItem.SlotHeight)
        };

        private static readonly string[] UseProperties =
        {
            nameof(JUHoldableItem.SingleUseItem),
            nameof(JUHoldableItem.ContinuousUseItem),
            nameof(JUHoldableItem.BlockFireMode),
            nameof(JUHoldableItem.ItemModelInBody),
            nameof(JUHoldableItem.TimeToUse),
            nameof(JUHoldableItem.IsUsingItem)
        };

        private static readonly string[] WieldingProperties =
        {
            nameof(JUHoldableItem.ItemWieldPositionID),
            nameof(JUHoldableItem.IsLeftHandItem),
            nameof(JUHoldableItem.ForceDualWielding),
            nameof(JUHoldableItem.DualItemToWielding),
            nameof(JUHoldableItem.HoldPose),
            nameof(JUHoldableItem.PushItemFrom)
        };

        private static readonly string[] HandsProperties =
        {
            nameof(JUHoldableItem.OppositeHandPosition),
            nameof(JUHoldableItem.RightHandPose),
            nameof(JUHoldableItem.LeftHandPose),
            nameof(JUHoldableItem.FPSAnimations)
        };

        private bool isItemOpen;
        private bool isInventoryGridOpen;
        private bool isUseOpen;
        private bool isWieldingOpen;
        private bool isHandsOpen;

        private JUItemIconDrawer itemIconDrawer = new JUItemIconDrawer();

        private JUHoldableItem HoldableItem => target as JUHoldableItem;

        protected bool IsItemOpen => isItemOpen;
        protected bool IsHandsOpen => isHandsOpen;
        protected override bool HasStates => HoldableItem != null;
        protected virtual bool UseMaxItemQuantity => true;

        protected override void OnEnable()
        {
            base.OnEnable();
            isItemOpen = LoadTabState(nameof(isItemOpen), true);
            isInventoryGridOpen = LoadTabState(nameof(isInventoryGridOpen));
            isUseOpen = LoadTabState(nameof(isUseOpen));
            isWieldingOpen = LoadTabState(nameof(isWieldingOpen));
            isHandsOpen = LoadTabState(nameof(isHandsOpen));
        }

        protected override void OnDisable()
        {
            SaveTabState(nameof(isItemOpen), isItemOpen);
            SaveTabState(nameof(isInventoryGridOpen), isInventoryGridOpen);
            SaveTabState(nameof(isUseOpen), isUseOpen);
            SaveTabState(nameof(isWieldingOpen), isWieldingOpen);
            SaveTabState(nameof(isHandsOpen), isHandsOpen);

            itemIconDrawer.Clear();
            base.OnDisable();
        }

        protected override void DrawTabs()
        {
            isItemOpen = DrawTab(isItemOpen, "Prefab Icon", "Item");
            DrawItem();

            isInventoryGridOpen = DrawTab(isInventoryGridOpen, "Grid Icon", "Inventory Grid");
            DrawInventoryGrid();

            if (HoldableItem != null)
            {
                isUseOpen = DrawTab(isUseOpen, "EventSystem Icon", "Use");
                DrawUse();

                isWieldingOpen = DrawTab(isWieldingOpen, "Transform Icon", "Wielding");
                DrawWielding();

                isHandsOpen = DrawTab(isHandsOpen, "AvatarMask Icon", "Hands");
                DrawHands();
            }

            DrawExtraTabs();
        }

        #region ITEM
        private void DrawItem()
        {
            if (!isItemOpen) return;

            foreach (string propertyName in ItemProperties)
            {
                EditorGUI.BeginDisabledGroup(propertyName == nameof(JUItem.MaxItemQuantity) && !UseMaxItemQuantity);
                DrawProperty(propertyName);
                EditorGUI.EndDisabledGroup();
            }

            GUILayout.Space(SectionSpace);
        }
        #endregion

        #region INVENTORY GRID
        private void DrawInventoryGrid()
        {
            if (!isInventoryGridOpen) return;

            DrawProperties(InventoryGridProperties);
            GUILayout.Space(SectionSpace);

            int columns = Mathf.Max(1, serializedObject.FindProperty(nameof(JUItem.SlotWidth)).intValue);
            int rows = Mathf.Max(1, serializedObject.FindProperty(nameof(JUItem.SlotHeight)).intValue);

            DrawGridPreview(columns, rows);

            string sizeText = $"Size: {columns} x {rows}";

            if (serializedObject.FindProperty(nameof(JUItem.CanBeRotated)).boolValue)
            {
                sizeText += $"   Rotated: {rows} x {columns}";
            }

            EditorGUILayout.LabelField(sizeText, EditorStyles.centeredGreyMiniLabel);
            GUILayout.Space(SectionSpace);
        }

        private void DrawGridPreview(int columns, int rows)
        {
            float availableWidth = EditorGUIUtility.currentViewWidth - InspectorMargin;
            float cellSize = Mathf.Min(MaxCellSize, availableWidth / columns, MaxGridHeight / rows);

            EditorGUILayout.BeginHorizontal();
            GUILayout.FlexibleSpace();
            Rect gridRect = GUILayoutUtility.GetRect(columns * cellSize, rows * cellSize, GUILayout.ExpandWidth(false));
            GUILayout.FlexibleSpace();
            EditorGUILayout.EndHorizontal();

            for (int column = 0; column < columns; column++)
            {
                for (int row = 0; row < rows; row++)
                {
                    Rect cellRect = new Rect(gridRect.x + column * cellSize, gridRect.y + row * cellSize, cellSize, cellSize);
                    itemIconDrawer.Draw(cellRect, null);
                }
            }

            itemIconDrawer.DrawIcon(gridRect, serializedObject.FindProperty(nameof(JUItem.ItemIcon)).objectReferenceValue as Sprite);
        }
        #endregion

        #region HOLDABLE ITEM
        private void DrawUse()
        {
            if (!isUseOpen) return;

            foreach (string propertyName in UseProperties)
            {
                EditorGUI.BeginDisabledGroup(propertyName == nameof(JUHoldableItem.IsUsingItem));
                DrawProperty(propertyName);
                EditorGUI.EndDisabledGroup();
            }

            GUILayout.Space(SectionSpace);
        }

        private void DrawWielding()
        {
            if (!isWieldingOpen) return;

            bool isDualWieldingForced = serializedObject.FindProperty(nameof(JUHoldableItem.ForceDualWielding)).boolValue;

            foreach (string propertyName in WieldingProperties)
            {
                EditorGUI.BeginDisabledGroup(propertyName == nameof(JUHoldableItem.DualItemToWielding) && !isDualWieldingForced);
                DrawProperty(propertyName);
                EditorGUI.EndDisabledGroup();
            }

            GUILayout.Space(SectionSpace);
        }

        private void DrawHands()
        {
            if (!isHandsOpen) return;

            DrawProperties(HandsProperties);
            DrawHandsTools();
            GUILayout.Space(SectionSpace);
        }
        #endregion

        #region STATES
        protected override void DrawStateFields()
        {
            if (HoldableItem == null) return;

            EditorGUILayout.ObjectField("Owner", HoldableItem.Owner, typeof(GameObject), true);
            EditorGUILayout.Toggle("Is Using Item", HoldableItem.IsUsingItem);
            EditorGUILayout.FloatField("Current Time To Use", HoldableItem.CurrentTimeToUse);
        }
        #endregion

        #region EXTENSION
        protected virtual void DrawExtraTabs()
        {
        }

        protected virtual void DrawHandsTools()
        {
        }

        protected override void AddTabProperties(HashSet<string> tabProperties)
        {
            tabProperties.UnionWith(ItemProperties);
            tabProperties.UnionWith(InventoryGridProperties);

            if (HoldableItem == null) return;

            tabProperties.UnionWith(UseProperties);
            tabProperties.UnionWith(WieldingProperties);
            tabProperties.UnionWith(HandsProperties);
        }
        #endregion
    }
}

#endif

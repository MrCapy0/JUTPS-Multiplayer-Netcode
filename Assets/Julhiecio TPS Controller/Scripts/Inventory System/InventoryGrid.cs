using System.Collections.Generic;
using JUTPS.ItemSystem;
using UnityEngine;

namespace JUTPS.InventorySystem
{
    // (0,0) is the top left cell.
    public class InventoryGrid
    {
        public const int EmptyCell = -1;

        private readonly int[] Cells;
        private readonly List<InventoryGridPlacement> GridPlacements = new List<InventoryGridPlacement>();

        public int Columns { get; private set; }
        public int Rows { get; private set; }
        public int CellCount => Columns * Rows;
        public IReadOnlyList<InventoryGridPlacement> Placements => GridPlacements;

        public InventoryGrid(int columns, int rows)
        {
            Columns = Mathf.Max(1, columns);
            Rows = Mathf.Max(1, rows);
            Cells = new int[Columns * Rows];

            for (int i = 0; i < Cells.Length; i++)
            {
                Cells[i] = EmptyCell;
            }
        }

        public InventoryGrid Clone()
        {
            InventoryGrid copy = new InventoryGrid(Columns, Rows);
            foreach (InventoryGridPlacement placement in GridPlacements)
            {
                copy.Place(placement.ItemID, placement.X, placement.Y, placement.Width, placement.Height, placement.Rotated);
            }
            return copy;
        }

        public bool IsInside(int x, int y, int width, int height)
        {
            return width > 0 && height > 0 && x >= 0 && y >= 0 && x + width <= Columns && y + height <= Rows;
        }

        public bool CanPlace(int x, int y, int width, int height, int ignoreItemID = EmptyCell)
        {
            if (!IsInside(x, y, width, height)) return false;

            for (int cellY = y; cellY < y + height; cellY++)
            {
                for (int cellX = x; cellX < x + width; cellX++)
                {
                    int cellItemID = Cells[cellY * Columns + cellX];
                    if (cellItemID != EmptyCell && cellItemID != ignoreItemID) return false;
                }
            }
            return true;
        }

        public bool Place(int itemID, int x, int y, int width, int height, bool rotated)
        {
            if (Contains(itemID) || !CanPlace(x, y, width, height)) return false;

            SetCells(x, y, width, height, itemID);
            GridPlacements.Add(new InventoryGridPlacement { ItemID = itemID, X = x, Y = y, Width = width, Height = height, Rotated = rotated });
            return true;
        }

        public bool Remove(int itemID)
        {
            InventoryGridPlacement placement = GetPlacement(itemID);
            if (placement == null) return false;

            SetCells(placement.X, placement.Y, placement.Width, placement.Height, EmptyCell);
            GridPlacements.Remove(placement);
            return true;
        }

        public bool Move(int itemID, int newX, int newY)
        {
            InventoryGridPlacement placement = GetPlacement(itemID);
            if (placement == null || !CanPlace(newX, newY, placement.Width, placement.Height, itemID)) return false;

            SetCells(placement.X, placement.Y, placement.Width, placement.Height, EmptyCell);
            placement.X = newX;
            placement.Y = newY;
            SetCells(placement.X, placement.Y, placement.Width, placement.Height, itemID);
            return true;
        }

        // Swaps both items when the area has only one other item.
        public bool TryMoveOrSwap(int itemID, int targetX, int targetY, out bool swapped)
        {
            swapped = false;

            InventoryGridPlacement movingPlacement = GetPlacement(itemID);
            if (movingPlacement == null || !IsInside(targetX, targetY, movingPlacement.Width, movingPlacement.Height)) return false;
            if (movingPlacement.X == targetX && movingPlacement.Y == targetY) return true;
            if (Move(itemID, targetX, targetY)) return true;

            List<int> overlappedItems = GetItemsInArea(targetX, targetY, movingPlacement.Width, movingPlacement.Height, itemID);
            if (overlappedItems.Count != 1) return false;

            InventoryGridPlacement otherPlacement = GetPlacement(overlappedItems[0]);
            int otherID = otherPlacement.ItemID;
            int otherX = otherPlacement.X;
            int otherY = otherPlacement.Y;
            int otherWidth = otherPlacement.Width;
            int otherHeight = otherPlacement.Height;
            bool otherRotated = otherPlacement.Rotated;

            int movingX = movingPlacement.X;
            int movingY = movingPlacement.Y;
            int movingWidth = movingPlacement.Width;
            int movingHeight = movingPlacement.Height;
            bool movingRotated = movingPlacement.Rotated;

            Remove(itemID);
            Remove(otherID);

            if (Place(itemID, targetX, targetY, movingWidth, movingHeight, movingRotated))
            {
                if (Place(otherID, movingX, movingY, otherWidth, otherHeight, otherRotated))
                {
                    swapped = true;
                    return true;
                }
                Remove(itemID);
            }

            Place(itemID, movingX, movingY, movingWidth, movingHeight, movingRotated);
            Place(otherID, otherX, otherY, otherWidth, otherHeight, otherRotated);
            return false;
        }

        public bool CanRotate(int itemID, bool aroundMiddle = true)
        {
            InventoryGridPlacement placement = GetPlacement(itemID);
            if (placement == null) return false;

            return TryGetRotatedOrigin(placement, aroundMiddle, out _, out _);
        }

        public bool Rotate(int itemID, bool aroundMiddle = true)
        {
            InventoryGridPlacement placement = GetPlacement(itemID);
            if (placement == null || !TryGetRotatedOrigin(placement, aroundMiddle, out int newX, out int newY)) return false;

            SetCells(placement.X, placement.Y, placement.Width, placement.Height, EmptyCell);

            int oldWidth = placement.Width;
            placement.X = newX;
            placement.Y = newY;
            placement.Width = placement.Height;
            placement.Height = oldWidth;
            placement.Rotated = !placement.Rotated;

            SetCells(placement.X, placement.Y, placement.Width, placement.Height, itemID);
            return true;
        }

        private bool TryGetRotatedOrigin(InventoryGridPlacement placement, bool aroundMiddle, out int x, out int y)
        {
            if (aroundMiddle)
            {
                int pivotX = placement.X + (placement.Width - 1) / 2;
                int pivotY = placement.Y + (placement.Height - 1) / 2;

                x = pivotX - (placement.Height - 1) / 2;
                y = pivotY - (placement.Width - 1) / 2;
                if (CanPlace(x, y, placement.Height, placement.Width, placement.ItemID)) return true;
            }

            x = placement.X;
            y = placement.Y;
            return CanPlace(x, y, placement.Height, placement.Width, placement.ItemID);
        }

        public bool TryFindFirstFit(int width, int height, bool allowRotation, out int x, out int y, out bool rotated, bool preferRotated = false)
        {
            bool canTryRotated = allowRotation && width != height;

            if (preferRotated && canTryRotated)
            {
                if (FindFirst(height, width, out x, out y))
                {
                    rotated = true;
                    return true;
                }
                if (FindFirst(width, height, out x, out y))
                {
                    rotated = false;
                    return true;
                }
            }
            else
            {
                if (FindFirst(width, height, out x, out y))
                {
                    rotated = false;
                    return true;
                }
                if (canTryRotated && FindFirst(height, width, out x, out y))
                {
                    rotated = true;
                    return true;
                }
            }

            x = 0;
            y = 0;
            rotated = false;
            return false;
        }

        // Biggest items first.
        public static bool CanFitItems(List<JUItem> items, int columns, int rows)
        {
            items.Sort((firstItem, secondItem) => secondItem.GetSlotArea().CompareTo(firstItem.GetSlotArea()));

            InventoryGrid testGrid = new InventoryGrid(columns, rows);
            for (int i = 0; i < items.Count; i++)
            {
                Vector2Int size = items[i].GetSlotSize(false);

                if (!testGrid.TryFindFirstFit(size.x, size.y, items[i].CanBeRotated, out int x, out int y, out bool rotated)) return false;

                testGrid.Place(itemID: i, x: x, y: y, width: rotated ? size.y : size.x, height: rotated ? size.x : size.y, rotated: rotated);
            }
            return true;
        }

        private bool FindFirst(int width, int height, out int foundX, out int foundY)
        {
            for (int y = 0; y <= Rows - height; y++)
            {
                for (int x = 0; x <= Columns - width; x++)
                {
                    if (CanPlace(x, y, width, height))
                    {
                        foundX = x;
                        foundY = y;
                        return true;
                    }
                }
            }
            foundX = 0;
            foundY = 0;
            return false;
        }

        public List<int> GetItemsInArea(int x, int y, int width, int height, int ignoreItemID = EmptyCell)
        {
            List<int> itemsInArea = new List<int>();
            for (int cellY = y; cellY < y + height; cellY++)
            {
                for (int cellX = x; cellX < x + width; cellX++)
                {
                    if (cellX < 0 || cellY < 0 || cellX >= Columns || cellY >= Rows) continue;

                    int cellItemID = Cells[cellY * Columns + cellX];
                    if (cellItemID != EmptyCell && cellItemID != ignoreItemID && !itemsInArea.Contains(cellItemID))
                    {
                        itemsInArea.Add(cellItemID);
                    }
                }
            }
            return itemsInArea;
        }

        public bool Contains(int itemID)
        {
            return GetPlacement(itemID) != null;
        }

        public InventoryGridPlacement GetPlacement(int itemID)
        {
            for (int i = 0; i < GridPlacements.Count; i++)
            {
                if (GridPlacements[i].ItemID == itemID) return GridPlacements[i];
            }
            return null;
        }

        public void Clear()
        {
            for (int i = 0; i < Cells.Length; i++)
            {
                Cells[i] = EmptyCell;
            }
            GridPlacements.Clear();
        }

        private void SetCells(int x, int y, int width, int height, int value)
        {
            for (int cellY = y; cellY < y + height; cellY++)
            {
                for (int cellX = x; cellX < x + width; cellX++)
                {
                    Cells[cellY * Columns + cellX] = value;
                }
            }
        }
    }
}

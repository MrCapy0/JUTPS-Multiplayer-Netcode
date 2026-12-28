using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.InputSystem;

namespace SampleInventorySystem
{
    public class SampleInventoryUI : MonoBehaviour
    {
        public SampleInventory Inventory;
        public GameObject InventoryScreen;
        public Transform SlotsParent;
        public SampleInventorySlotUI SlotPrefab;
        public InputAction OpenAction = new InputAction("Open", InputActionType.Button, "<Keyboard>/tab");

        private List<SampleInventorySlotUI> Slots = new List<SampleInventorySlotUI>();

        public event UnityAction<bool> OnChangeVisibility;
        public event UnityAction<string> OnClickEquip;
        public event UnityAction<string> OnClickDrop;

        private void OnEnable()
        {
            OpenAction.Enable();
            Inventory.OnChanged += RefreshSlots;
            RefreshSlots();
        }

        private void OnDisable()
        {
            OpenAction.Disable();
            Inventory.OnChanged -= RefreshSlots;
        }

        private void Update()
        {
            if (OpenAction.WasPressedThisFrame())
            {
                SetVisible(!InventoryScreen.activeSelf);
            }
        }

        public void SetVisible(bool isVisible)
        {
            InventoryScreen.SetActive(isVisible);
            OnChangeVisibility?.Invoke(isVisible);
        }

        public void Equip(string itemID)
        {
            OnClickEquip?.Invoke(itemID);
        }

        public void Drop(string itemID)
        {
            OnClickDrop?.Invoke(itemID);
        }

        private void RefreshSlots()
        {
            while (Slots.Count < Inventory.Stacks.Count)
            {
                SampleInventorySlotUI newSlot = Instantiate(SlotPrefab, SlotsParent);
                newSlot.InventoryUI = this;
                Slots.Add(newSlot);
            }

            for (int i = 0; i < Slots.Count; i++)
            {
                Slots[i].Draw(i < Inventory.Stacks.Count ? Inventory.Stacks[i] : null);
            }
        }
    }
}

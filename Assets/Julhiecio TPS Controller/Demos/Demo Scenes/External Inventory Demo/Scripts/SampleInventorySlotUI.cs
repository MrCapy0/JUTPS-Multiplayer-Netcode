using UnityEngine;
using UnityEngine.UI;

namespace SampleInventorySystem
{
    public class SampleInventorySlotUI : MonoBehaviour
    {
        public Image Icon;
        public Text NameText;
        public Text QuantityText;
        public Button EquipButton;
        public Button DropButton;

        private string ItemID;

        public SampleInventoryUI InventoryUI { get; set; }

        private void Awake()
        {
            EquipButton.onClick.AddListener(() => InventoryUI.Equip(ItemID));
            DropButton.onClick.AddListener(() => InventoryUI.Drop(ItemID));
        }

        public void Draw(SampleInventoryStack stack)
        {
            gameObject.SetActive(stack != null);
            if (stack == null) return;

            ItemID = stack.Item.ID;
            Icon.sprite = stack.Item.Icon;
            Icon.enabled = stack.Item.Icon != null;
            NameText.text = stack.Item.ID;
            QuantityText.text = stack.Quantity.ToString();
            EquipButton.gameObject.SetActive(stack.Item.IsEquippable);
        }
    }
}

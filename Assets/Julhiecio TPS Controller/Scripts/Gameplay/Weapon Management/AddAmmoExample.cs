using UnityEngine;

using JUTPS;
using JUTPS.WeaponSystem;

namespace JUTPS.WeaponSystem
{
    public class AddAmmoExample : MonoBehaviour
    {
        [SerializeField] private JUCharacterController player;

        private void Start()
        {
            // Add 10 bullets to weapon "UMP" at game start
            AddBullets(10, "UMP");
        }

        public void AddBullets(int value, string weaponName)
        {
            if (value <= 0 || player == null) return;

            foreach (Weapon weapon in player.Inventory.WeaponsRightHand)
            {
                if (weapon.ItemName == weaponName)
                    weapon.TotalBullets += value;
            }
        }
    }
}
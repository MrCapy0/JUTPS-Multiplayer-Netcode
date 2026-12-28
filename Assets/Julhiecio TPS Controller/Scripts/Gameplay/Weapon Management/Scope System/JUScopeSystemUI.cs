using UnityEngine;
using UnityEngine.UI;

namespace JUTPS.WeaponSystem
{
    /// <summary>
    /// Used to show a scope UI when the player <see cref="JUCharacterController"/> <see cref="Weapon"/> is on Aim Mode.
    /// </summary>
    public class JUScopeSystemUI : MonoBehaviour
    {
        /// <summary>
        /// The scope UI image.
        /// </summary>
        public Image ScopeImage;

        /// <summary>
        /// The target player controller.
        /// </summary>
        public JUCharacterController PlayerCharacter;

        private JUCharacterController foundPlayer;

        /// <summary>
        /// Return true if the scope UI is active.
        /// </summary>
        public bool IsShowingScope { get; private set; }

        private void Update()
        {
            // Only follows the player when no other character was assigned.
            if (PlayerCharacter == foundPlayer)
            {
                foundPlayer = JUGameManager.PlayerController;
                PlayerCharacter = foundPlayer;
            }

            IsShowingScope = false;

            if (!PlayerCharacter || !PlayerCharacter.HoldableItemInUseRightHand)
            {
                ScopeImage.gameObject.SetActive(false);
                return;
            }

            //if item is a weapon
            if (PlayerCharacter.HoldableItemInUseRightHand is Weapon weapon)
            {
                //if is aiming and Weapon Aim Mode is Scope Mode
                if (PlayerCharacter.IsAiming && weapon.AimMode == Weapon.WeaponAimMode.Scope)
                {
                    IsShowingScope = true;
                    if (weapon.ScopeTexture)
                        ScopeImage.sprite = weapon.ScopeTexture;
                }
            }

            ScopeImage.gameObject.SetActive(IsShowingScope);
        }
    }
}

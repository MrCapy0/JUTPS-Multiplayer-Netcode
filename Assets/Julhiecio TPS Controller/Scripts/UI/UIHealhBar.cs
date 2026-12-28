using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using JUTPS;
using JU;

namespace JUTPS.UI
{

    [AddComponentMenu("JU TPS/UI/UI Health Bar")]
    public class UIHealhBar : MonoBehaviour
    {
        [Header("UI Health Bar Settings")]
        [SerializeField] private JUHealth HealthComponent;
        [SerializeField] private bool IsPlayerHealthBar = true;
        [SerializeField] private Image HealthBarImage;
        [SerializeField] private float Speed = 6;
        [SerializeField] private Text HealthPointsText;

        [Header("Health Bar Color Change")]
        [SerializeField] private Color EmptyHPColor = Color.red;
        [SerializeField] private Color FullHPColor = Color.green;
        [SerializeField] private Color HPHealingColor = Color.cyan;
        [SerializeField] private Color HPLossColor = Color.yellow;
        [SerializeField] private bool ChangeHPTextColorToo = true;

        private float oldFillAmount;
        private GameObject currentPlayer;
        private IHealth currentHealth;

        void Start()
        {
            currentHealth = HealthComponent;
            oldFillAmount = HealthBarImage.fillAmount;
        }

        void Update()
        {
            if (IsPlayerHealthBar) RefreshPlayerHealth();

            // The Component cast also detects a destroyed object, the interface alone doesn't.
            if ((currentHealth as Component) == null || HealthBarImage == null) return;

            float healthValueNormalized = currentHealth.Health / currentHealth.MaxHealth;
            HealthBarImage.fillAmount = Mathf.MoveTowards(HealthBarImage.fillAmount, healthValueNormalized, Speed * Time.deltaTime);

            HealthBarImage.color = Color.Lerp(EmptyHPColor, FullHPColor, HealthBarImage.fillAmount);

            if (HealthPointsText != null)
            {
                HealthPointsText.text = currentHealth.Health.ToString("000") + "/" + currentHealth.MaxHealth;
                if (ChangeHPTextColorToo) HealthPointsText.color = Color.Lerp(HealthBarImage.color, Color.white, 0.6f);
            }
            if (oldFillAmount != HealthBarImage.fillAmount)
            {
                //Health Healing
                if (oldFillAmount < HealthBarImage.fillAmount)
                {
                    HealthBarImage.color = HPHealingColor;
                }
                //Health Loss
                if (oldFillAmount > HealthBarImage.fillAmount)
                {
                    HealthBarImage.color = HPLossColor;
                }

                oldFillAmount = HealthBarImage.fillAmount;
            }

        }

        private void RefreshPlayerHealth()
        {
            GameObject player = JUGameManager.PlayerObject;
            if (player == currentPlayer) return;

            currentPlayer = player;
            currentHealth = player ? player.GetComponent<IHealth>() : null;
        }
    }

}
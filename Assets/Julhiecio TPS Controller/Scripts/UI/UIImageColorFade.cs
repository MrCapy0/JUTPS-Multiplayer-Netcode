using UnityEngine;
using UnityEngine.UI;

namespace JUTPS.UI
{
    public class UIImageColorFade : MonoBehaviour
    {
        [SerializeField]private Color startColor = Color.clear;
        [SerializeField]private Color targetColor = Color.white;
        [SerializeField] private float speed = 5f;
        private Image img;
        void OnEnable()
        {
            if (img == null) img = GetComponent<Image>();

            if (img != null)
            {
                img.color = startColor;
            }
        }
        private void Update()
        {
            if (img != null)
            {
                img.color = Color.Lerp(img.color, targetColor, speed * Time.unscaledDeltaTime);
            }
        }
    }
}
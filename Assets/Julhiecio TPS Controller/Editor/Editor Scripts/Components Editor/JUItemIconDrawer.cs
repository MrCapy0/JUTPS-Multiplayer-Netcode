#if UNITY_EDITOR

using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace JUTPS.CustomEditors
{
    public class JUItemIconDrawer
    {
        private const float IconPadding = 3;
        private const float HighlightMipMapBias = -0.5f;
        private const int HighlightResolution = 256;

        private Color slotBackgroundColor = new Color(0, 0, 0, 0.5f);
        private Color slotOutlineColor = new Color(1, 1, 1, 0.2f);
        private Color highlightColor = new Color(1, 1, 1, 0.7f);

        private Dictionary<Sprite, Texture2D> highlightTextures = new Dictionary<Sprite, Texture2D>();

        public void Draw(Rect slotRect, Sprite icon)
        {
            DrawSlot(slotRect);
            DrawIcon(slotRect, icon);
        }

        public void DrawIcon(Rect slotRect, Sprite icon)
        {
            if (icon == null || icon.texture == null) return;

            Texture2D highlightTexture = GetHighlightTexture(icon);
            if (Event.current.type != EventType.Repaint) return;

            Rect iconRect = GetFittedIconRect(slotRect, icon.textureRect);
            DrawHighlight(iconRect, highlightTexture);
            DrawSprite(iconRect, icon);
        }

        public void Clear()
        {
            foreach (Texture2D highlightTexture in highlightTextures.Values)
            {
                if (highlightTexture != null)
                {
                    Object.DestroyImmediate(highlightTexture);
                }
            }

            highlightTextures.Clear();
        }

        #region SLOT
        private void DrawSlot(Rect slotRect)
        {
            EditorGUI.DrawRect(slotRect, slotBackgroundColor);

            EditorGUI.DrawRect(new Rect(slotRect.x, slotRect.y, slotRect.width, 1), slotOutlineColor);
            EditorGUI.DrawRect(new Rect(slotRect.x, slotRect.yMax - 1, slotRect.width, 1), slotOutlineColor);
            EditorGUI.DrawRect(new Rect(slotRect.x, slotRect.y, 1, slotRect.height), slotOutlineColor);
            EditorGUI.DrawRect(new Rect(slotRect.xMax - 1, slotRect.y, 1, slotRect.height), slotOutlineColor);
        }
        #endregion

        #region ICON
        private static Rect GetFittedIconRect(Rect slotRect, Rect spriteRect)
        {
            Vector2 availableSize = slotRect.size - Vector2.one * IconPadding * 2;
            Vector2 iconSize = spriteRect.size * Mathf.Min(availableSize.x / spriteRect.width, availableSize.y / spriteRect.height);

            return new Rect(slotRect.center - iconSize * 0.5f, iconSize);
        }

        private static void DrawSprite(Rect iconRect, Sprite icon)
        {
            Vector2 textureSize = new Vector2(icon.texture.width, icon.texture.height);
            Rect texCoords = new Rect(icon.textureRect.position / textureSize, icon.textureRect.size / textureSize);

            GUI.DrawTextureWithTexCoords(iconRect, icon.texture, texCoords);
        }
        #endregion

        #region HIGHLIGHT
        private void DrawHighlight(Rect iconRect, Texture2D highlightTexture)
        {
            Color previousColor = GUI.color;
            GUI.color = highlightColor;

            // One screen pixel, whatever the display scaling is.
            float thickness = 1 / EditorGUIUtility.pixelsPerPoint;
            Vector2[] offsets = { Vector2.left, Vector2.right, Vector2.up, Vector2.down };

            foreach (Vector2 offset in offsets)
            {
                GUI.DrawTexture(new Rect(iconRect.position + offset * thickness, iconRect.size), highlightTexture);
            }

            GUI.color = previousColor;
        }

        private Texture2D GetHighlightTexture(Sprite icon)
        {
            if (highlightTextures.TryGetValue(icon, out Texture2D highlightTexture) && highlightTexture != null) return highlightTexture;

            highlightTexture = CreateWhiteSilhouette(icon);
            highlightTextures[icon] = highlightTexture;

            return highlightTexture;
        }

        // Icon textures are usually not readable.
        private static Texture2D CreateWhiteSilhouette(Sprite icon)
        {
            Rect spriteRect = icon.textureRect;
            Vector2 textureSize = new Vector2(icon.texture.width, icon.texture.height);

            float resolutionScale = Mathf.Min(1, HighlightResolution / Mathf.Max(spriteRect.width, spriteRect.height));
            int width = Mathf.Max(1, Mathf.RoundToInt(spriteRect.width * resolutionScale));
            int height = Mathf.Max(1, Mathf.RoundToInt(spriteRect.height * resolutionScale));

            RenderTexture renderTexture = RenderTexture.GetTemporary(width, height, 0, RenderTextureFormat.ARGB32);
            RenderTexture previousRenderTexture = RenderTexture.active;

            Graphics.Blit(icon.texture, renderTexture, spriteRect.size / textureSize, spriteRect.position / textureSize);
            RenderTexture.active = renderTexture;

            Texture2D silhouette = new Texture2D(width, height, TextureFormat.RGBA32, true)
            {
                hideFlags = HideFlags.HideAndDontSave,
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Trilinear,
                mipMapBias = HighlightMipMapBias
            };

            silhouette.ReadPixels(new Rect(0, 0, width, height), 0, 0);

            RenderTexture.active = previousRenderTexture;
            RenderTexture.ReleaseTemporary(renderTexture);

            Color32[] pixels = silhouette.GetPixels32();

            for (int i = 0; i < pixels.Length; i++)
            {
                pixels[i] = new Color32(255, 255, 255, pixels[i].a);
            }

            silhouette.SetPixels32(pixels);
            silhouette.Apply();

            return silhouette;
        }
        #endregion
    }
}

#endif

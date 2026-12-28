using UnityEngine;

namespace JUTPSEditor
{
    [System.Serializable]
    public class JUSwordTrailTextureSettings
    {
        public enum TextureOutputMode { Grayscale, WhiteWithAlpha }

        public int Width = 512;
        public int Height = 256;
        public int Seed = 1337;

        [Range(0, 0.6f)] public float HeadLength = 0.2f;
        [Range(0.05f, 1)] public float HeadSoftness = 0.75f;
        [Range(0, 1)] public float HeadRaggedness = 0.45f;
        [Range(0, 2)] public float HeadIntensity = 1;

        [Range(0, 150)] public int StreakCount = 30;
        [Range(0, 1)] public float StreakMinLength = 0.2f;
        [Range(0, 1.2f)] public float StreakMaxLength = 0.95f;
        [Range(0.002f, 0.15f)] public float StreakThickness = 0.05f;
        [Range(0, 1.5f)] public float StreakIntensity = 0.6f;
        [Range(0.2f, 5)] public float StreakFalloff = 1.2f;

        // Positive values make longer streaks near the blade tip.
        [Range(-1, 1)] public float TipBias = 0.6f;

        [Range(0, 0.05f)] public float StreakWobble = 0.006f;

        [Range(0, 1)] public float NoiseAmount = 0.25f;
        [Range(4, 200)] public float NoiseScale = 30;

        [Range(0, 0.5f)] public float TopBottomFade = 0.1f;
        [Range(0, 0.15f)] public float HeadFadeIn = 0.015f;
        [Range(0, 1)] public float TailFade = 0.2f;

        [Range(0, 3)] public float Brightness = 1;
        [Range(0.2f, 3)] public float Contrast = 1.15f;
        [Range(0.3f, 3)] public float Gamma = 1;
        public TextureOutputMode OutputMode = TextureOutputMode.Grayscale;
        public bool FlipHorizontal;
        public bool FlipVertical;
    }
}

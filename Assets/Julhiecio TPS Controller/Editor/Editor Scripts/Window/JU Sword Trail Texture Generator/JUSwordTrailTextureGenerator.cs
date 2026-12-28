using UnityEngine;

namespace JUTPSEditor
{
    // u = 0 is the trail head and v = 1 is the blade tip.
    public static class JUSwordTrailTextureGenerator
    {
        private const float HeadRaggedFrequency = 14;
        private const float SwingHeadAngle = 15;
        private const float SwingTailAngle = 175;

        public static Color32[] GeneratePixels(JUSwordTrailTextureSettings settings)
        {
            float[] values = new float[settings.Width * settings.Height];
            System.Random random = new System.Random(settings.Seed);

            DrawHead(values, settings);
            DrawStreaks(values, settings, random);
            ApplyDetailAndEdges(values, settings);

            return CreatePixels(values, settings);
        }

        public static Color32[] CreateSwingPreviewPixels(Color32[] texturePixels, JUSwordTrailTextureSettings settings, Color tint, int previewWidth, int previewHeight)
        {
            Color32[] previewPixels = new Color32[previewWidth * previewHeight];
            Vector2 center = new Vector2(previewWidth * 0.5f, 24);
            float innerRadius = previewHeight * 0.32f;
            float outerRadius = previewHeight * 0.85f;

            for (int y = 0; y < previewHeight; y++)
            {
                for (int x = 0; x < previewWidth; x++)
                {
                    Vector2 offset = new Vector2(x, y) - center;
                    float radius = offset.magnitude;
                    float angle = Mathf.Atan2(offset.y, offset.x) * Mathf.Rad2Deg;
                    float intensity = 0;

                    if (radius >= innerRadius && radius <= outerRadius && angle >= SwingHeadAngle && angle <= SwingTailAngle)
                    {
                        float u = (angle - SwingHeadAngle) / (SwingTailAngle - SwingHeadAngle);
                        float v = (radius - innerRadius) / (outerRadius - innerRadius);
                        intensity = SampleIntensity(texturePixels, settings, u, v);
                    }

                    previewPixels[y * previewWidth + x] = new Color32(
                        ToByte(27 + tint.r * 255 * intensity),
                        ToByte(27 + tint.g * 255 * intensity),
                        ToByte(27 + tint.b * 255 * intensity),
                        255);
                }
            }

            DrawBlade(previewPixels, previewWidth, previewHeight, center, innerRadius, outerRadius);

            return previewPixels;
        }

        #region GENERATION
        private static void DrawHead(float[] values, JUSwordTrailTextureSettings settings)
        {
            for (int y = 0; y < settings.Height; y++)
            {
                float v = (y + 0.5f) / settings.Height;
                float jitter = (FractalNoise(v * HeadRaggedFrequency, 0.5f, settings.Seed + 7) - 0.5f) * 2 * settings.HeadRaggedness;
                float edge = settings.HeadLength * (1 + jitter * 0.8f);
                float softStart = edge * (1 - settings.HeadSoftness);
                float softEnd = edge * (1 + settings.HeadSoftness * 0.5f);

                for (int x = 0; x < settings.Width; x++)
                {
                    float u = (x + 0.5f) / settings.Width;
                    values[y * settings.Width + x] = (1 - SmoothStep(softStart, softEnd, u)) * settings.HeadIntensity;
                }
            }
        }

        private static void DrawStreaks(float[] values, JUSwordTrailTextureSettings settings, System.Random random)
        {
            int width = settings.Width;
            int height = settings.Height;
            float minLength = Mathf.Min(settings.StreakMinLength, settings.StreakMaxLength);
            float maxLength = Mathf.Max(settings.StreakMinLength, settings.StreakMaxLength);

            for (int streak = 0; streak < settings.StreakCount; streak++)
            {
                float center = NextFloat(random);
                float tipFactor = Mathf.Max(1 + settings.TipBias * (center - 0.5f) * 2, 0.05f);
                float length = Mathf.Max(Mathf.Lerp(minLength, maxLength, NextFloat(random)) * tipFactor, 0.01f);
                float thickness = settings.StreakThickness * (0.4f + NextFloat(random) * 1.2f);
                float intensity = settings.StreakIntensity * (0.35f + NextFloat(random) * 0.65f);
                float wobblePhase = NextFloat(random) * Mathf.PI * 2;
                float wobbleFrequency = 4 + NextFloat(random) * 10;

                int rowRadius = Mathf.CeilToInt((thickness * 3 + settings.StreakWobble) * height);
                int centerRow = Mathf.RoundToInt(center * height);
                int firstRow = Mathf.Max(0, centerRow - rowRadius);
                int lastRow = Mathf.Min(height, centerRow + rowRadius);
                int lastColumn = Mathf.Min(width, Mathf.CeilToInt(length * width));

                for (int y = firstRow; y < lastRow; y++)
                {
                    float v = (y + 0.5f) / height;

                    for (int x = 0; x < lastColumn; x++)
                    {
                        float u = (x + 0.5f) / width;
                        float wobbleCenter = center + Mathf.Sin(u * wobbleFrequency + wobblePhase) * settings.StreakWobble;
                        float distance = (v - wobbleCenter) / thickness;
                        float profile = Mathf.Exp(-distance * distance * 2);
                        float falloff = Mathf.Pow(Mathf.Max(1 - u / length, 0), settings.StreakFalloff);
                        float streakValue = Mathf.Min(intensity * profile * falloff, 1);

                        int pixelIndex = y * width + x;
                        values[pixelIndex] = 1 - (1 - Mathf.Min(values[pixelIndex], 1)) * (1 - streakValue);
                    }
                }
            }
        }

        private static void ApplyDetailAndEdges(float[] values, JUSwordTrailTextureSettings settings)
        {
            int detailSeed = settings.Seed + 31;

            for (int y = 0; y < settings.Height; y++)
            {
                float v = (y + 0.5f) / settings.Height;
                float verticalFade = SmoothStep(0, settings.TopBottomFade, v) * SmoothStep(0, settings.TopBottomFade, 1 - v);

                for (int x = 0; x < settings.Width; x++)
                {
                    float u = (x + 0.5f) / settings.Width;
                    float noiseFactor = 1 - settings.NoiseAmount * (1 - FractalNoise(u * 3, v * settings.NoiseScale, detailSeed));
                    float headFade = SmoothStep(0, settings.HeadFadeIn, u);
                    float tailFade = 1 - SmoothStep(1 - settings.TailFade, 1, u);

                    values[y * settings.Width + x] *= noiseFactor * verticalFade * headFade * tailFade;
                }
            }
        }

        private static Color32[] CreatePixels(float[] values, JUSwordTrailTextureSettings settings)
        {
            int width = settings.Width;
            int height = settings.Height;
            Color32[] pixels = new Color32[width * height];
            bool isAlphaMode = settings.OutputMode == JUSwordTrailTextureSettings.TextureOutputMode.WhiteWithAlpha;

            for (int y = 0; y < height; y++)
            {
                int sourceY = settings.FlipVertical ? height - 1 - y : y;

                for (int x = 0; x < width; x++)
                {
                    int sourceX = settings.FlipHorizontal ? width - 1 - x : x;

                    float value = values[sourceY * width + sourceX] * settings.Brightness;
                    value = (value - 0.5f) * settings.Contrast + 0.5f;
                    value = Mathf.Pow(Mathf.Clamp01(value), 1 / settings.Gamma);

                    byte byteValue = ToByte(value * 255);
                    pixels[y * width + x] = isAlphaMode ? new Color32(255, 255, 255, byteValue) : new Color32(byteValue, byteValue, byteValue, 255);
                }
            }

            return pixels;
        }
        #endregion

        #region SWING PREVIEW
        private static float SampleIntensity(Color32[] texturePixels, JUSwordTrailTextureSettings settings, float u, float v)
        {
            int x = Mathf.Min(Mathf.FloorToInt(u * settings.Width), settings.Width - 1);
            int y = Mathf.Min(Mathf.FloorToInt(v * settings.Height), settings.Height - 1);
            Color32 pixel = texturePixels[y * settings.Width + x];

            bool isAlphaMode = settings.OutputMode == JUSwordTrailTextureSettings.TextureOutputMode.WhiteWithAlpha;
            return (isAlphaMode ? pixel.a : pixel.r) / 255f;
        }

        private static void DrawBlade(Color32[] pixels, int width, int height, Vector2 center, float innerRadius, float outerRadius)
        {
            Vector2 direction = new Vector2(Mathf.Cos(SwingHeadAngle * Mathf.Deg2Rad), Mathf.Sin(SwingHeadAngle * Mathf.Deg2Rad));
            Color32 bladeColor = new Color32(200, 200, 200, 255);

            for (float radius = innerRadius - 30; radius <= outerRadius; radius += 0.5f)
            {
                Vector2 point = center + direction * radius;

                for (int offsetY = -1; offsetY <= 1; offsetY++)
                {
                    for (int offsetX = -1; offsetX <= 1; offsetX++)
                    {
                        int x = Mathf.RoundToInt(point.x) + offsetX;
                        int y = Mathf.RoundToInt(point.y) + offsetY;

                        if (x < 0 || y < 0 || x >= width || y >= height) continue;

                        pixels[y * width + x] = bladeColor;
                    }
                }
            }
        }
        #endregion

        #region NOISE
        private static float NextFloat(System.Random random)
        {
            return (float)random.NextDouble();
        }

        private static byte ToByte(float value)
        {
            return (byte)Mathf.Clamp(Mathf.RoundToInt(value), 0, 255);
        }

        private static float SmoothStep(float edgeStart, float edgeEnd, float value)
        {
            if (Mathf.Approximately(edgeStart, edgeEnd)) return value < edgeStart ? 0 : 1;

            float percent = Mathf.Clamp01((value - edgeStart) / (edgeEnd - edgeStart));
            return percent * percent * (3 - 2 * percent);
        }

        private static float Hash(int x, int y, int seed)
        {
            unchecked
            {
                uint value = (uint)(x * 374761393 + y * 668265263 + seed * 982451653);
                value = (value ^ (value >> 13)) * 1274126177u;
                value ^= value >> 16;

                return value / 4294967296f;
            }
        }

        private static float ValueNoise(float x, float y, int seed)
        {
            int cellX = Mathf.FloorToInt(x);
            int cellY = Mathf.FloorToInt(y);
            float blendX = SmoothStep(0, 1, x - cellX);
            float blendY = SmoothStep(0, 1, y - cellY);

            float bottom = Mathf.Lerp(Hash(cellX, cellY, seed), Hash(cellX + 1, cellY, seed), blendX);
            float top = Mathf.Lerp(Hash(cellX, cellY + 1, seed), Hash(cellX + 1, cellY + 1, seed), blendX);

            return Mathf.Lerp(bottom, top, blendY);
        }

        private static float FractalNoise(float x, float y, int seed)
        {
            float total = 0;
            float amplitude = 0.5f;
            float frequency = 1;
            float amplitudeSum = 0;

            for (int octave = 0; octave < 4; octave++)
            {
                total += ValueNoise(x * frequency, y * frequency, seed + octave * 101) * amplitude;
                amplitudeSum += amplitude;
                amplitude *= 0.5f;
                frequency *= 2;
            }

            return total / amplitudeSum;
        }
        #endregion
    }
}

using System;
using UnityEngine;

namespace SB.Scripts.Commander
{
    internal static class CharmHeartArt
    {
        private static readonly string[] Heart =
        {
            " rr rr ",
            "rhhphpr",
            "rhppppr",
            " rppsr ",
            "  rsr  ",
            "   r   "
        };

        internal static void Draw(Action<int, int, Color32> pixel, float opacity, Color32? outline = null)
        {
            byte alpha = (byte)Mathf.RoundToInt(Mathf.Clamp01(opacity) * 255f);
            Color32 edge = outline ?? new Color32(152, 43, 73, 255);
            edge.a = alpha;
            for (int y = 0; y < Heart.Length; y++)
            for (int x = 0; x < Heart[y].Length; x++)
            {
                Color32 color = Heart[y][x] switch
                {
                    'r' => edge,
                    's' => new(216, 63, 105, alpha),
                    'p' => new(255, 116, 155, alpha),
                    'h' => new(255, 220, 225, alpha),
                    _ => default
                };
                if (color.a > 0) pixel(x - 3, y - 3, color);
            }
        }

        internal static Sprite CreateBalloonHeart()
        {
            const int size = 24;
            var pixels = new Color32[size * size];
            int[] halfWidths = { 0, 8, 10, 11, 11, 12, 12, 12, 12, 11, 11, 10, 9, 8, 7, 6, 5, 4, 3, 2, 1, 1, 2, 0 };
            int[] notchWidths = { 0, 3, 2, 1, 1 };
            for (int row = 1; row < size - 1; row++)
            {
                int halfWidth = halfWidths[row];
                int notch = row < notchWidths.Length ? notchWidths[row] : 0;
                for (int x = size / 2 - halfWidth; x < size / 2 + halfWidth; x++)
                {
                    int fromCenter = Mathf.Min(Mathf.Abs(x - 11), Mathf.Abs(x - 12));
                    if (fromCenter < notch) continue;

                    int inset = halfWidth - fromCenter - 1;
                    float sheen = (x - 5f) * (x - 5f) / 9f + (row - 5f) * (row - 5f) / 6f;
                    Color32 color = new(247, 86, 149, 255);
                    if (row >= 21 || inset == 0 || fromCenter == notch && notch > 0)
                        color = new Color32(162, 42, 104, 255);
                    else if (inset <= 1 || row > 15)
                        color = new Color32(211, 59, 125, 255);
                    else if (row <= 8 && x < 20)
                        color = new Color32(255, 131, 184, 255);
                    if (inset > 0 && sheen < 1f) color = new Color32(255, 226, 238, 255);
                    pixels[(size - row - 1) * size + x] = color;
                }
            }

            return CreateSprite("Charm Heart Balloon", size, size, pixels);
        }

        internal static Sprite CreateBurstFlash()
        {
            const int size = 44;
            const float center = (size - 1) * 0.5f;
            var pixels = new Color32[size * size];
            (float Angle, float Length, float Width, float Bend)[] rays =
            {
                (0.18f, 20f, 1.8f, -0.9f),
                (1.28f, 15f, 1.1f, 1.0f),
                (2.42f, 19f, 1.5f, -0.8f),
                (3.63f, 16f, 1.2f, 0.6f),
                (4.70f, 19f, 1.7f, 1.1f),
                (5.61f, 15f, 1.2f, -0.7f)
            };
            const float rayStart = 6f;
            foreach (var ray in rays)
            {
                Vector2 direction = new(Mathf.Cos(ray.Angle), Mathf.Sin(ray.Angle));
                for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    Vector2 offset = new(x - center, y - center);
                    float distance = Vector2.Dot(offset, direction);
                    if (distance < rayStart || distance > ray.Length) continue;

                    float progress = Mathf.InverseLerp(rayStart, ray.Length, distance);
                    float across = Mathf.Abs(offset.x * direction.y - offset.y * direction.x -
                        ray.Bend * progress * progress);
                    float thickness = Mathf.Lerp(ray.Width, 0.5f, progress);
                    if (across > thickness) continue;
                    pixels[y * size + x] = across <= thickness * 0.55f
                        ? new Color32(255, 240, 246, 255) : new Color32(255, 127, 181, 245);
                }
            }

            for (int y = 17; y < 27; y++)
            for (int x = 16; x < 28; x++)
            {
                float edge = Mathf.Abs(x - center) + Mathf.Abs(y - center) * 1.2f;
                if (edge > 6.5f) continue;
                pixels[y * size + x] = edge <= 4.1f
                    ? new Color32(255, 249, 252, 255) : new Color32(255, 157, 204, 235);
            }

            return CreateSprite("Charm Burst Flash", size, size, pixels);
        }

        internal static Sprite CreateBurstSparkle()
        {
            const int size = 7;
            const int center = size / 2;
            var pixels = new Color32[size * size];
            for (int i = 0; i < size; i++)
            {
                int distance = Mathf.Abs(i - center);
                Color32 color = distance <= 1 ? new(255, 243, 250, 255) : new(255, 120, 195, 230);
                pixels[center * size + i] = color;
                pixels[i * size + center] = color;
            }

            return CreateSprite("Charm Burst Sparkle", size, size, pixels);
        }

        private static Sprite CreateSprite(string name, int width, int height, Color32[] pixels)
        {
            var texture = new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                name = name,
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp
            };
            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            return Sprite.Create(texture, new Rect(0f, 0f, width, height), Vector2.one * 0.5f,
                width, 0, SpriteMeshType.FullRect);
        }
    }
}

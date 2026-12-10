using System.Collections.Generic;
using SB.Scripts.Boss.Kraken;
using SB.Scripts.Commander;
using SB.Scripts.Projectiles;
using UnityEngine;

namespace SB.Scripts.Visual
{
    internal sealed class CombatDamageEffects
    {
        private const int FrameSize = 64;
        private const float PixelsPerUnit = 34f;
        private const float DefeatFrameRate = 30f;
        private static readonly Vector2 FrameCenter = Vector2.one * ((FrameSize - 1) * 0.5f);
        private static readonly Color SoftWhite = new(0.81f, 0.89f, 0.94f);

        private readonly Transform parent;
        private readonly CommanderSkillFocusPresentation focus;
        private readonly Stack<PixelEffectAnimation> available = new();
        private readonly List<PixelEffectAnimation> active = new();
        private readonly Texture2D atlas;
        private readonly Sprite[] defeatFrames;

        public CombatDamageEffects(Transform parent)
        {
            this.parent = parent;
            focus = Object.FindFirstObjectByType<CommanderSkillFocusPresentation>();
            defeatFrames = new Sprite[12];
            atlas = new Texture2D(FrameSize, FrameSize * defeatFrames.Length,
                TextureFormat.RGBA32, false)
            {
                name = "White combat effects",
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp
            };
            BuildFrames(defeatFrames, 0, FrameCenter, DrawDefeat);
            atlas.Apply(false, true);
        }

        public void PlayDefeat(Ship ship, Vector3 hitPosition)
        {
            float scale = ship switch
            {
                SeaCreatureEnemy creature => Mathf.Clamp(creature.VisualHalfWidth * 1.2f, 0.35f, 1.1f),
                KrakenPartEnemy part => Mathf.Clamp((part.Presentation?.BodyRenderer?.bounds.size.x ?? 1f) * 0.6f, 0.35f, 1.1f),
                _ => 1.7f
            };
            Vector3 position = ship.GetCompo<ShipProjectileAnchorCompo>()?.HitPosition ?? hitPosition;
            PlayBurst(position, scale, defeatFrames, DefeatFrameRate);
        }

        private void PlayBurst(Vector3 position, float scale, Sprite[] frames, float frameRate)
        {
            PixelEffectAnimation effect = available.Count > 0 ? available.Pop() : CreateBurst();
            effect.transform.position = position;
            effect.transform.localScale = Vector3.one * scale;
            effect.gameObject.SetActive(true);
            if (focus != null) focus.IncludeCombatantEffect(effect.GetComponent<SpriteRenderer>());
            effect.Play(frames, frameRate);
            active.Add(effect);
        }

        private PixelEffectAnimation CreateBurst()
        {
            var effect = new GameObject("White combat burst", typeof(SpriteRenderer));
            effect.transform.SetParent(parent, false);
            effect.GetComponent<SpriteRenderer>().sortingLayerName = "Projectile";
            return effect.AddComponent<PixelEffectAnimation>();
        }

        public void RecycleFinished()
        {
            for (int i = active.Count - 1; i >= 0; i--)
            {
                PixelEffectAnimation effect = active[i];
                if (effect.IsPlaying) continue;
                active.RemoveAt(i);
                effect.gameObject.SetActive(false);
                available.Push(effect);
            }
        }

        public void Stop()
        {
            foreach (PixelEffectAnimation effect in active)
            {
                effect.gameObject.SetActive(false);
                available.Push(effect);
            }
            active.Clear();
        }

        public void Dispose()
        {
            foreach (Sprite frame in defeatFrames) Object.Destroy(frame);
            Object.Destroy(atlas);
        }

        private void BuildFrames(Sprite[] frames, int firstRow, Vector2 origin, System.Action<Color[], float> draw)
        {
            Vector2 pivot = (origin + Vector2.one * 0.5f) / FrameSize;
            for (int frame = 0; frame < frames.Length; frame++)
            {
                var pixels = new Color[FrameSize * FrameSize];
                draw(pixels, frame / (float)frames.Length);
                int y = (firstRow + frame) * FrameSize;
                atlas.SetPixels(0, y, FrameSize, FrameSize, pixels);
                frames[frame] = Sprite.Create(atlas, new Rect(0, y, FrameSize, FrameSize),
                    pivot, PixelsPerUnit, 0, SpriteMeshType.FullRect);
            }
        }

        private static void DrawDefeat(Color[] pixels, float progress)
        {
            float travel = 1f - Mathf.Pow(1f - progress, 2f);
            float opacity = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.18f, 1f, progress));
            for (int i = 0; i < 12; i++)
            {
                Vector2 direction = Direction(i * 30f + Mathf.Sin(i * 2.3f) * 12f);
                float reach = Mathf.Lerp(14f, 21f, Mathf.Repeat(i * 0.618f, 1f));
                Vector2 tip = FrameCenter + direction * Mathf.Lerp(reach * 0.55f, reach, travel);
                tip.y -= 3f * progress * progress;
                float length = Mathf.Lerp(i % 3 == 0 ? 10f : 6f, 2f, travel);
                DrawShard(pixels, tip, direction, length, Mathf.Lerp(4f, 1.4f, travel), opacity);
            }

            if (progress < 0.3f)
                DrawFlash(pixels, FrameCenter, Mathf.Lerp(10f, 2f, progress / 0.3f), 1f - progress / 0.3f);
        }

        private static Vector2 Direction(float degrees)
        {
            float angle = degrees * Mathf.Deg2Rad;
            return new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
        }

        private static void DrawFlash(Color[] pixels, Vector2 center, float radius, float opacity)
        {
            // Nested diamonds give the flash a bright center and a softer pixel edge.
            for (int y = 0; y < FrameSize; y++)
            for (int x = 0; x < FrameSize; x++)
            {
                Vector2 point = new Vector2(x, y) - center;
                float distance = Mathf.Abs(point.x) + Mathf.Abs(point.y) * 1.2f;
                if (distance > radius) continue;
                bool core = distance <= radius * 0.65f;
                SetPixel(pixels, x, y, core ? Color.white : SoftWhite, opacity * (core ? 1f : 0.52f));
            }
        }

        private static void DrawShard(Color[] pixels, Vector2 tip, Vector2 direction, float length,
            float width, float opacity)
        {
            int reach = Mathf.CeilToInt(length + width);
            int left = Mathf.Max(0, Mathf.FloorToInt(tip.x) - reach);
            int right = Mathf.Min(FrameSize - 1, Mathf.CeilToInt(tip.x) + reach);
            int bottom = Mathf.Max(0, Mathf.FloorToInt(tip.y) - reach);
            int top = Mathf.Min(FrameSize - 1, Mathf.CeilToInt(tip.y) + reach);
            for (int y = bottom; y <= top; y++)
            for (int x = left; x <= right; x++)
            {
                Vector2 fromTip = tip - new Vector2(x, y);
                float along = Vector2.Dot(fromTip, direction) / length;
                if (along < 0f || along > 1f) continue;
                float across = Mathf.Abs(fromTip.x * direction.y - fromTip.y * direction.x);
                float taper = 1f - Mathf.Abs(2f * along - 1f);
                float halfWidth = Mathf.Lerp(0.55f, width * 0.5f, taper);
                if (across > halfWidth) continue;
                bool core = across < halfWidth * 0.65f;
                SetPixel(pixels, x, y, core ? Color.white : SoftWhite, opacity * (core ? 1f : 0.65f));
            }
        }

        private static void SetPixel(Color[] pixels, int x, int y, Color color, float opacity)
        {
            int index = y * FrameSize + x;
            if (pixels[index].a >= opacity) return;
            color.a = opacity;
            pixels[index] = color;
        }
    }
}

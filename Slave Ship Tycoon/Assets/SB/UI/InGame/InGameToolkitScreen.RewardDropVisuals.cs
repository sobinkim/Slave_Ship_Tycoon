using System.Collections.Generic;
using SB.Scripts.Currency;
using UnityEngine;
using UnityEngine.UIElements;

namespace SB.UI.InGame
{
    public sealed partial class InGameToolkitScreen
    {
        private const int RewardSpritePixels = 24;
        private const int RewardWaterlineFrames = 5;
        private const float RewardFlightIconScale = 0.90f;
        private static readonly Color32 FruitGlowEdgeColor = new(244, 151, 52, 255);
        private static readonly Color32 FruitGlowCoreColor = new(255, 226, 134, 255);
        private readonly Dictionary<CurrencyType, RewardOrbArt> rewardOrbArt = new();
        private readonly Dictionary<Sprite, RewardOrbArt> fruitRewardOrbArt = new();
        private Sprite rewardRippleSprite;
        private Sprite fruitDropGlowSprite;
        private Sprite fruitDropGlintSprite;

        private sealed class RewardOrbArt
        {
            public Sprite Dry;
            public readonly Sprite[] Wet = new Sprite[RewardWaterlineFrames];
        }

        private sealed class RewardFlightPacket
        {
            public VisualElement Head;
            public long Amount;
            public Vector2 Origin;
            public Vector2 Target;
            public float Age;
            public float Duration;
            public float Bend;
            public float Diameter;
        }

        private RewardOrbArt GetRewardOrbArt(CurrencyType currency)
        {
            if (rewardOrbArt.TryGetValue(currency, out RewardOrbArt art)) return art;
            Sprite icon = null;
            foreach (CurrencySlot slot in currencySlots)
                if (slot.currencyType == currency) { icon = slot.icon; break; }
            if (icon == null) return null;

            art = CreateRewardOrbArt(icon, currency.ToString());
            rewardOrbArt.Add(currency, art);
            return art;
        }

        private RewardOrbArt CreateRewardOrbArt(Sprite icon, string rewardName)
        {
            Color32[] iconPixels = ReadRewardIcon(icon);
            var art = new RewardOrbArt
            {
                Dry = CreateRewardSprite(iconPixels, "Reward " + rewardName + " icon"),
            };
            for (int i = 0; i < art.Wet.Length; i++)
                art.Wet[i] = CreateWetRewardIcon(iconPixels, i - art.Wet.Length / 2);
            if (rewardRippleSprite == null) rewardRippleSprite = CreateRewardRippleSprite();
            return art;
        }

        private static Color32[] ReadRewardIcon(Sprite sprite)
        {
            int size = RewardSpritePixels;
            Texture2D source = sprite.texture;
            Vector2 min = Vector2.one;
            Vector2 max = Vector2.zero;
            foreach (Vector2 uv in sprite.uv)
            {
                min = Vector2.Min(min, uv);
                max = Vector2.Max(max, uv);
            }
            Vector2 region = max - min;
            float aspect = region.x * source.width / (region.y * source.height);
            const int padding = 2;
            int width = Mathf.Max(1, Mathf.RoundToInt((size - padding * 2) * Mathf.Min(1f, aspect)));
            int height = Mathf.Max(1, Mathf.RoundToInt((size - padding * 2) * Mathf.Min(1f, 1f / aspect)));
            RenderTexture previous = RenderTexture.active;
            RenderTexture target = RenderTexture.GetTemporary(width, height, 0, RenderTextureFormat.ARGB32);
            var readable = new Texture2D(width, height, TextureFormat.RGBA32, false);
            try
            {
                Graphics.Blit(source, target, region, min);
                RenderTexture.active = target;
                readable.ReadPixels(new Rect(0, 0, width, height), 0, 0, false);
                Color32[] sampled = readable.GetPixels32();
                var pixels = new Color32[size * size];
                for (int y = 0; y < height; y++)
                    System.Array.Copy(sampled, y * width, pixels,
                        (y + (size - height) / 2) * size + (size - width) / 2, width);
                return pixels;
            }
            finally
            {
                RenderTexture.active = previous;
                RenderTexture.ReleaseTemporary(target);
                Destroy(readable);
            }
        }

        private static Sprite CreateWetRewardIcon(Color32[] icon, int waterline)
        {
            int size = RewardSpritePixels;
            var pixels = new Color32[icon.Length];
            for (int y = 0; y < size; y++)
            {
                int depth = waterline - (y - size / 2);
                for (int x = 0; x < size; x++)
                {
                    Color color = icon[y * size + x];
                    if (color.a <= 0f) continue;
                    int shift = depth > 0 && (y & 1) == 0 ? 1 : 0;
                    if (depth > 0)
                    {
                        float alpha = color.a;
                        color = Color.Lerp(color, new Color32(44, 117, 143, 255), 0.55f);
                        color.a = alpha * Mathf.Lerp(0.67f, 0.28f, Mathf.Clamp01(depth / 7f));
                    }
                    pixels[y * size + Mathf.Min(x + shift, size - 1)] = color;
                }
            }
            return CreateRewardSprite(pixels, "Reward icon in water");
        }

        private static Sprite CreateRewardRippleSprite()
        {
            int size = RewardSpritePixels;
            var pixels = new Color32[size * size];
            for (int x = 0; x < size; x++)
            {
                int offset = x - size / 2;
                int distance = Mathf.Abs(offset);
                if (distance >= 7 && distance <= 11)
                    pixels[12 * size + x] = new Color32(178, 233, 228, 210);
                if ((offset >= -10 && offset <= -4) || (offset >= 4 && offset <= 9))
                    pixels[10 * size + x] = new Color32(126, 205, 217, 160);
                if (offset >= -5 && offset <= 4)
                    pixels[9 * size + x] = new Color32(104, 182, 204, 133);
            }
            return CreateRewardSprite(pixels, "Reward water contact");
        }

        private void AttachFruitDropLight(EnemyRewardOrb orb)
        {
            if (fruitDropGlowSprite == null) fruitDropGlowSprite = CreateFruitDropGlowSprite();
            if (fruitDropGlintSprite == null) fruitDropGlintSprite = CreateFruitDropGlintSprite();
            orb.Glow = AddFruitDropLight(orb.Renderer, fruitDropGlowSprite, -1);
            orb.Glint = AddFruitDropLight(orb.Renderer, fruitDropGlintSprite, 1);
        }

        private SpriteRenderer AddFruitDropLight(SpriteRenderer fruit, Sprite sprite, int sortOffset)
        {
            var light = new GameObject(sprite.texture.name, typeof(SpriteRenderer)).GetComponent<SpriteRenderer>();
            light.transform.SetParent(fruit.transform, false);
            light.sprite = sprite;
            light.sortingLayerID = fruit.sortingLayerID;
            light.sortingOrder = fruit.sortingOrder + sortOffset;
            rewardFocus?.IncludeCombatantEffect(light);
            return light;
        }

        private void UpdateFruitDropLight(EnemyRewardOrb orb, float burst)
        {
            float pulse = 0.5f + 0.5f * Mathf.Sin(orb.Age * 6f + orb.Phase);
            float launch = 1f - Mathf.SmoothStep(0f, 1f, burst);
            float glowOpacity = fruitDropGlowOpacity * Mathf.Lerp(0.58f, 0.92f, Mathf.Max(pulse, launch));
            float glowSize = fruitDropGlowScale * (1f + pulse * 0.11f + launch * 0.16f);
            orb.Glow.transform.localPosition = Vector3.up * 0.12f;
            orb.Glow.transform.localScale = new Vector3(glowSize, glowSize * 0.87f, 1f);
            orb.Glow.color = new Color(1f, 1f, 1f, glowOpacity);

            float sparkleAge = Mathf.Repeat(orb.Age * 0.92f, 1f);
            float sparkle = Mathf.Sin(Mathf.Clamp01(sparkleAge / 0.32f) * Mathf.PI);
            float glintOpacity = fruitDropGlowOpacity * Mathf.Max(launch * 0.8f, sparkle);
            orb.Glint.transform.localPosition = new Vector3(0.36f + sparkleAge * 0.20f, 0.42f + sparkleAge * 0.38f, 0f);
            orb.Glint.transform.localScale = Vector3.one * Mathf.Lerp(0.27f, 0.51f, Mathf.Max(sparkle, launch));
            orb.Glint.color = new Color(1f, 1f, 1f, glintOpacity);
        }

        private static Sprite CreateFruitDropGlowSprite()
        {
            int size = RewardSpritePixels;
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                Vector2 offset = new((x + 0.5f) / size * 2f - 1f, (y + 0.5f) / size * 2f - 1f);
                float radius = offset.magnitude;
                float light = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.16f, 1f, radius));
                float opacity = Mathf.Round(light * light * 12f) / 12f;
                Color32 color = Color32.Lerp(FruitGlowEdgeColor, FruitGlowCoreColor, light);
                color.a = (byte)Mathf.RoundToInt(opacity * 186f);
                pixels[y * size + x] = color;
            }
            return CreateRewardSprite(pixels, "Fruit drop glow");
        }

        private static Sprite CreateFruitDropGlintSprite()
        {
            int size = RewardSpritePixels;
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                int dx = Mathf.Abs(x * 2 + 1 - size);
                int dy = Mathf.Abs(y * 2 + 1 - size);
                if ((dx * 2 + dy > 23 && dy * 2 + dx > 23) || Mathf.Min(dx, dy) > 5) continue;
                pixels[y * size + x] = dx + dy <= 8
                    ? new Color32(255, 247, 200, 255) : new Color32(255, 192, 85, 200);
            }
            return CreateRewardSprite(pixels, "Fruit drop glint");
        }

        private static Sprite CreateRewardSprite(Color32[] pixels, string name)
        {
            int size = RewardSpritePixels;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                name = name,
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp
            };
            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            return Sprite.Create(texture, new Rect(0, 0, size, size), Vector2.one * 0.5f, size,
                0, SpriteMeshType.FullRect);
        }

        private void UpdateRewardWaterVisual(EnemyRewardOrb orb, Vector3 position, float burst)
        {
            orb.Ripple.enabled = burst >= 0.84f;
            if (!orb.Ripple.enabled) return;

            float wetness = Mathf.InverseLerp(0.84f, 1f, burst);
            float floatHeight = position.y - orb.Landing.y;
            if (burst >= 1f)
            {
                int center = RewardWaterlineFrames / 2;
                float dropSize = Mathf.Max(0.01f, orb.Renderer.transform.localScale.y);
                int waterline = Mathf.RoundToInt(-floatHeight * RewardSpritePixels / dropSize);
                orb.Renderer.sprite = orb.Art.Wet[Mathf.Clamp(center + waterline, 0, RewardWaterlineFrames - 1)];
            }
            float ripple = 0.5f + Mathf.Sin(orb.Age * 4.2f + orb.Phase) * 0.5f;
            orb.Ripple.transform.position = new Vector3(position.x, orb.Landing.y + 0.01f, position.z);
            orb.Ripple.transform.localScale = new Vector3(1.03f + ripple * 0.22f, 0.80f, 1f);
            orb.Ripple.color = new Color(1f, 1f, 1f, wetness * Mathf.Lerp(0.47f, 0.87f, ripple));
        }

        private static int GetRewardPacketCount(CurrencyType currency, long amount)
        {
            long unit = currency == CurrencyType.Gold ? 1000L : currency == CurrencyType.Emerald ? 100L : 2L;
            return (int)System.Math.Min(4L, 1L + (amount - 1L) / unit);
        }

        private void BeginRewardFlight(EnemyRewardOrb orb, Vector3 world)
        {
            VisualElement icon = rewardCurrencyIcons.GetValueOrDefault(orb.Reward.CurrencyType);
            if (rewardCamera == null || rewardFlights?.panel == null || orb.Renderer == null || icon == null) return;
            Rect area = rewardFlights.contentRect;
            if (area.width <= 0f || area.height <= 0f) return;

            Vector2 panelPoint = RuntimePanelUtils.CameraTransformWorldToPanel(rewardFlights.panel, world, rewardCamera);
            Vector2 edge = RuntimePanelUtils.CameraTransformWorldToPanel(rewardFlights.panel,
                world + rewardCamera.transform.right * rewardOrbSize, rewardCamera);
            float diameter = Vector2.Distance(panelPoint, edge) * RewardFlightIconScale;
            Vector2 origin = rewardFlights.WorldToLocal(panelPoint);
            origin.x = Mathf.Clamp(origin.x, area.xMin, area.xMax);
            origin.y = Mathf.Clamp(origin.y, area.yMin, area.yMax);
            Vector2 target = rewardFlights.WorldToLocal(icon.worldBound.center);

            int count = GetRewardPacketCount(orb.Reward.CurrencyType, orb.UnshownAmount);
            orb.Flights = new List<RewardFlightPacket>(count);
            long share = orb.UnshownAmount / count;
            long remainder = orb.UnshownAmount % count;
            float distanceScale = Mathf.Lerp(0.8f, 1.18f, Mathf.Clamp01(Vector2.Distance(origin, target) / 650f));
            for (int i = 0; i < count; i++)
            {
                var head = new VisualElement { pickingMode = PickingMode.Ignore };
                head.style.position = Position.Absolute;
                head.style.width = head.style.height = diameter;
                head.style.backgroundImage = new StyleBackground(orb.Art.Dry);
                head.style.opacity = 0;
                rewardFlights.Add(head);
                float spread = i - (count - 1) * 0.5f;
                orb.Flights.Add(new RewardFlightPacket
                {
                    Head = head, Origin = origin, Target = target,
                    Amount = share + (i < remainder ? 1L : 0L),
                    Age = -(i * 0.066f + (float)rewardRandom.NextDouble() * 0.045f),
                    Duration = Mathf.Max(0.05f, rewardHudFlightSeconds) * distanceScale + i * 0.025f,
                    Bend = spread * 36f + Mathf.Lerp(-56f, 56f, (float)rewardRandom.NextDouble()),
                    Diameter = diameter,
                });
            }
            ReleaseRewardWorldVisual(orb);
        }

        private bool UpdateRewardFlight(EnemyRewardOrb orb)
        {
            VisualElement icon = rewardCurrencyIcons.GetValueOrDefault(orb.Reward.CurrencyType);
            if (rewardFlights.panel == null || icon == null)
                return false;
            Vector2 target = rewardFlights.WorldToLocal(icon.worldBound.center);
            for (int i = orb.Flights.Count - 1; i >= 0; i--)
            {
                RewardFlightPacket packet = orb.Flights[i];
                packet.Age += Time.unscaledDeltaTime;
                if (packet.Age < 0f) continue;
                packet.Target = target;
                float t = Mathf.Clamp01(packet.Age / packet.Duration);
                if (t >= 1f)
                {
                    packet.Head.RemoveFromHierarchy();
                    orb.Flights.RemoveAt(i);
                    orb.UnshownAmount -= packet.Amount;
                    RevealRewardAmount(orb.Reward.CurrencyType, packet.Amount);
                    continue;
                }

                Vector2 position = EvaluateRewardFlight(packet, packet.Age);
                float launchProgress = Mathf.InverseLerp(0f, 0.24f, t);
                float launchBounce = Mathf.Sin(launchProgress * Mathf.PI);
                position.y -= launchBounce * packet.Diameter * 0.25f;
                float radius = packet.Diameter * 0.5f;
                packet.Head.style.translate = new Translate(position.x - radius, position.y - radius, 0f);
                float turnProgress = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.12f, 0.82f, t));
                float facing = Mathf.Cos(turnProgress * 2f * Mathf.PI);
                float turnWidth = Mathf.Sign(facing) * Mathf.Max(0.10f, Mathf.Abs(facing));
                packet.Head.style.scale = new Scale(new Vector3(turnWidth, 1f, 1f));
                packet.Head.style.opacity = 1f - Mathf.InverseLerp(0.94f, 1f, t) * 0.48f;
            }
            return orb.Flights.Count > 0;
        }

        private static Vector2 EvaluateRewardFlight(RewardFlightPacket packet, float age)
        {
            float t = Mathf.Clamp01(age / packet.Duration);
            float p = t * (0.42f + 0.58f * t);
            Vector2 delta = packet.Target - packet.Origin;
            Vector2 normal = new Vector2(-delta.y, delta.x).normalized;
            return packet.Origin + delta * p +
                (normal * packet.Bend + Vector2.down * -42f) * (4f * p * (1f - p));
        }

        private void ClearRewardOrbArt()
        {
            foreach (RewardOrbArt art in rewardOrbArt.Values)
                DestroyRewardOrbArt(art);
            foreach (RewardOrbArt art in fruitRewardOrbArt.Values)
                DestroyRewardOrbArt(art);
            rewardOrbArt.Clear();
            fruitRewardOrbArt.Clear();
            DestroyRewardOrbSprite(rewardRippleSprite);
            rewardRippleSprite = null;
            DestroyRewardOrbSprite(fruitDropGlowSprite);
            DestroyRewardOrbSprite(fruitDropGlintSprite);
            fruitDropGlowSprite = null;
            fruitDropGlintSprite = null;
        }

        private void DestroyRewardOrbArt(RewardOrbArt art)
        {
            DestroyRewardOrbSprite(art.Dry);
            foreach (Sprite sprite in art.Wet) DestroyRewardOrbSprite(sprite);
        }

        private void DestroyRewardOrbSprite(Sprite sprite)
        {
            if (sprite == null) return;
            Destroy(sprite.texture);
            Destroy(sprite);
        }
    }
}

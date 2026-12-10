using System;
using SB.Core;
using SB.Scripts.AttackCompo;
using SB.Scripts.Fleet.Effects;
using UnityEngine;
using Object = UnityEngine.Object;

namespace SB.Scripts.Commander
{
    internal sealed class FrostHullArmor : IDisposable
    {
        private const float FormSeconds = 0.26f;
        private const float ImpactSeconds = 0.34f;
        private const float MinimumImpactInterval = 0.09f;
        private static readonly int BoundsId = Shader.PropertyToID("_FrostArmorBounds");
        private static readonly int StateId = Shader.PropertyToID("_FrostArmorState");
        private static readonly Vector2[] ChipVelocities =
        {
            new(1.05f, 0.78f), new(0.73f, 1.36f), new(1.42f, 0.33f),
            new(-0.54f, 1.04f), new(0.35f, 0.69f)
        };

        private readonly FleetEffectReceiver receiver;
        private readonly ShipCombatStatCompo combatStats;
        private readonly FrostSkillData data;
        private readonly int generation;
        private readonly SpriteRenderer hull;
        private readonly ShipWaterContact water;
        private readonly CommanderSkillFocusPresentation focus;
        private readonly MaterialPropertyBlock properties;
        private readonly SpriteRenderer[] chips;
        private readonly GameObject chipRoot;
        private readonly Sprite chipSprite;
        private readonly SpriteRenderer contactFlash;
        private readonly Sprite contactSprite;
        private readonly float formedAt = Time.time;
        private float impactAt = float.NegativeInfinity;
        private Vector2 impactPoint;
        private bool combatActive;

        internal Ship Ship { get; }

        internal FrostHullArmor(Ship ship, FleetEffectReceiver receiver, FrostSkillData data,
            Transform visualRoot, CommanderSkillFocusPresentation focus)
        {
            Ship = ship;
            generation = ship.SpawnGeneration;
            this.receiver = receiver;
            this.data = data;
            this.focus = focus;
            combatStats = ship.GetCompo<ShipCombatStatCompo>();

            hull = ship.GetCompo<EntityAnimator>()?.RuntimeAnimator?.GetComponent<SpriteRenderer>();
            if (hull == null || hull.sharedMaterial == null || !hull.sharedMaterial.HasProperty(StateId)) return;

            water = ship.GetComponentInChildren<ShipWaterContact>();
            properties = new MaterialPropertyBlock();
            chipSprite = CreateIceSprite("Ice armor chip pixels", new[]
            {
                "....w..", "...wbc.", "..wbbc.", ".wbbcc.", "wbbcc..", ".bcc...", "..c...."
            });
            contactSprite = CreateIceSprite("Ice armor contact pixels", new[]
            {
                "..bc......", "...wbc....", ".....wbc..", "......wbc.", ".......wbc", ".......wbc",
                ".......wbc", ".......wbc", "......wbc.", ".....wbc..", "...wbc....", "..bc......"
            });
            chipRoot = new GameObject("Ice armor chips");
            chipRoot.transform.SetParent(visualRoot, false);
            chips = new SpriteRenderer[ChipVelocities.Length];
            for (int i = 0; i < chips.Length; i++)
                chips[i] = CreateImpactRenderer("Ice chip", chipSprite, 4300);
            contactFlash = CreateImpactRenderer("Ice armor contact", contactSprite, 4299);
        }

        internal bool IsCurrent => Ship != null && receiver != null && Ship.isActiveAndEnabled &&
            !Ship.IsDead && Ship.SpawnGeneration == generation;

        internal void SetCombatActive(bool active)
        {
            if (combatActive == active) return;
            combatActive = active;
            if (Ship == null || Ship.SpawnGeneration != generation) return;
            if (receiver != null) receiver.SetFrostArmorMultiplier(active ? 1f - data.ArmorDamageReduction : 1f);
            if (combatStats != null)
                combatStats.SetPassiveAttackSpeedMultiplier(active ? 1f - data.ArmorAttackSpeedReduction : 1f);
        }

        internal bool PlayImpact(Vector3 position)
        {
            if (Time.time - impactAt < MinimumImpactInterval) return false;
            impactAt = Time.time;
            if (properties == null || hull == null) return true;

            Vector4 bounds = GetArmorBounds();
            impactPoint = new Vector2(
                Mathf.Clamp((position.x - bounds.x) * bounds.z, 0.14f, 0.92f),
                Mathf.Clamp((position.y - bounds.y) * bounds.w, 0.05f, 0.34f));
            return true;
        }

        internal void Tick()
        {
            if (properties == null || hull == null) return;
            Vector4 bounds = GetArmorBounds();
            float progress = Mathf.Clamp01((Time.time - impactAt) / ImpactSeconds);
            float build = Mathf.Clamp01((Time.time - formedAt) / FormSeconds);
            hull.GetPropertyBlock(properties);
            properties.SetVector(BoundsId, bounds);
            properties.SetVector(StateId, new Vector4(impactPoint.x, impactPoint.y, build, progress));
            hull.SetPropertyBlock(properties);

            bool showChips = progress < 1f && hull.sprite != null && hull.enabled &&
                !hull.forceRenderingOff && hull.color.a > 0f;
            float age = progress * ImpactSeconds;
            float facing = Mathf.Sign(bounds.z);
            Vector3 origin = new(bounds.x + impactPoint.x / bounds.z, bounds.y + impactPoint.y / bounds.w,
                hull.bounds.center.z);
            contactFlash.enabled = showChips && progress < 0.52f;
            if (contactFlash.enabled)
            {
                float flashProgress = progress / 0.52f;
                contactFlash.flipX = facing < 0f;
                contactFlash.transform.position = origin + Vector3.right * (facing * (0.015f + flashProgress * 0.09f));
                contactFlash.transform.localScale = Vector3.one * Mathf.Lerp(0.27f, 0.43f, flashProgress);
                contactFlash.color = new Color(1f, 1f, 1f, hull.color.a * (1f - flashProgress * flashProgress));
                focus?.IncludeCombatantEffect(contactFlash);
            }
            for (int i = 0; i < chips.Length; i++)
            {
                SpriteRenderer chip = chips[i];
                chip.enabled = showChips;
                if (!showChips) continue;
                Vector2 velocity = ChipVelocities[i];
                chip.transform.SetPositionAndRotation(origin + new Vector3(
                    facing * (0.025f + age * velocity.x), age * (velocity.y - age * 1.9f)),
                    Quaternion.Euler(0f, 0f, i * 49f + age * 540f * facing));
                chip.transform.localScale = Vector3.one * (i % 2 == 0 ? 0.11f : 0.078f);
                chip.color = new Color(1f, 1f, 1f, hull.color.a * (1f - Mathf.SmoothStep(0f, 1f, progress)));
                focus?.IncludeCombatantEffect(chip);
            }
        }

        private Vector4 GetArmorBounds()
        {
            Bounds bounds = hull.bounds;
            float surface = water != null && water.isActiveAndEnabled
                ? Mathf.Max(bounds.min.y, water.SurfaceWorldY) : bounds.min.y;
            float width = Mathf.Max(0.01f, bounds.size.x);
            float height = Mathf.Max(bounds.size.y * 0.5f, bounds.max.y - surface);
            return new Vector4(hull.flipX ? bounds.max.x : bounds.min.x, surface,
                (hull.flipX ? -1f : 1f) / width, 1f / Mathf.Max(0.01f, height));
        }

        private SpriteRenderer CreateImpactRenderer(string name, Sprite sprite, int order)
        {
            var visual = new GameObject(name) { layer = hull.gameObject.layer };
            visual.transform.SetParent(chipRoot.transform, false);
            var renderer = visual.AddComponent<SpriteRenderer>();
            renderer.sprite = sprite;
            renderer.sortingLayerName = "Projectile";
            renderer.sortingOrder = order;
            renderer.enabled = false;
            return renderer;
        }

        private static Sprite CreateIceSprite(string name, string[] rows)
        {
            int width = rows[0].Length;
            int height = rows.Length;
            var pixels = new Color32[width * height];
            for (int y = 0; y < height; y++)
            for (int x = 0; x < width; x++)
                pixels[(height - y - 1) * width + x] = rows[y][x] switch
                {
                    'w' => new Color32(233, 252, 255, 255),
                    'b' => new Color32(129, 219, 245, 255),
                    'c' => new Color32(52, 126, 187, 255),
                    _ => default
                };

            var texture = new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                name = name,
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp
            };
            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            return Sprite.Create(texture, new Rect(0f, 0f, width, height), Vector2.one * 0.5f, height);
        }

        public void Dispose()
        {
            SetCombatActive(false);
            if (hull != null && properties != null)
            {
                hull.GetPropertyBlock(properties);
                properties.SetVector(StateId, Vector4.zero);
                hull.SetPropertyBlock(properties);
            }
            if (chipRoot != null)
            {
                chipRoot.SetActive(false);
                Object.Destroy(chipRoot);
            }
            DestroySprite(chipSprite);
            DestroySprite(contactSprite);
        }

        private static void DestroySprite(Sprite sprite)
        {
            if (sprite != null)
            {
                Object.Destroy(sprite.texture);
                Object.Destroy(sprite);
            }
        }
    }
}

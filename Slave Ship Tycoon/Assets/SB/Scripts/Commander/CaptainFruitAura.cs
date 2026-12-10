using SB.Core;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace SB.Scripts.Commander
{
    [DefaultExecutionOrder(120)]
    internal sealed class CaptainFruitAura : MonoBehaviour
    {
        private const float FramesPerSecond = 10f;
        private const float FloatingArrowFramesPerSecond = 20f;
        private const float UndertowFramesPerSecond = 20f;
        private const float Opacity = 0.97f;
        private const float HullWidthRatio = 1.08f;
        private const float AuraHeightRatio = 1.10f;
        private const float MinimumAuraHullWidth = 1.10f;
        private const float MinimumAuraExposedHeight = 1.10f;
        private const float FireArrowWorldScale = 1.18f;
        private const float FireArrowReferenceHullWidth = 1.10f;
        private const float IroncladMinimumScale = 1.12f;
        private const float IroncladMaximumScale = 1.36f;
        private const float IroncladWaterlineOffset = 0.29f;
        private const string AuraSortingLayer = "Projectile";
        private const int AuraSortingOrder = -100;

        private Ship owner;
        private int generation;
        private CommanderSkillType fruitType;
        private SpriteRenderer hull;
        private SpriteRenderer aura;
        private ShipWaterContact waterContact;
        private Sprite[] frames;
        private float frameRate;
        private float frameTime;

        internal SpriteRenderer DetachedRenderer => UsesDetachedRenderer(fruitType) ? aura : null;

        private static bool UsesDetachedRenderer(CommanderSkillType type) =>
            type == CommanderSkillType.FireArrowRain || type == CommanderSkillType.FleetIronclad ||
            type == CommanderSkillType.PetrifyingCharm || type == CommanderSkillType.Frost ||
            type == CommanderSkillType.Undertow;

        internal static CaptainFruitAura Attach(Ship ship, CommanderSkillType type, CaptainFruitAuraArt art,
            CommanderSkillFocusPresentation focus, int phase)
        {
            Animator animator = ship.GetCompo<EntityAnimator>()?.RuntimeAnimator;
            SpriteRenderer body = animator != null ? animator.GetComponent<SpriteRenderer>() : null;
            if (body == null) return null;

            Sprite[] effectFrames = art.GetFrames(type);
            if (effectFrames == null) return null;

            var visual = new GameObject($"Captain Fruit Aura ({type})");
            visual.layer = body.gameObject.layer;
            visual.transform.SetParent(body.transform, false);
            var effect = visual.AddComponent<CaptainFruitAura>();
            effect.owner = ship;
            effect.generation = ship.SpawnGeneration;
            effect.fruitType = type;
            effect.hull = body;
            effect.waterContact = ship.GetComponentInChildren<ShipWaterContact>();
            effect.frames = effectFrames;
            effect.frameRate = type switch
            {
                CommanderSkillType.FireArrowRain => FloatingArrowFramesPerSecond,
                CommanderSkillType.Undertow => UndertowFramesPerSecond,
                _ => FramesPerSecond
            };
            effect.frameTime = (phase * 3 % effectFrames.Length) / effect.frameRate;
            if (UsesDetachedRenderer(type))
            {
                // Keep world pixels square even if an animated hull has nonuniform scale or roll.
                var sprites = new GameObject($"{type} Aura Sprites");
                sprites.layer = body.gameObject.layer;
                SceneManager.MoveGameObjectToScene(sprites, ship.gameObject.scene);
                if (type == CommanderSkillType.FireArrowRain)
                    sprites.transform.localScale = new Vector3(FireArrowWorldScale, FireArrowWorldScale, 1f);
                effect.aura = sprites.AddComponent<SpriteRenderer>();
                effect.aura.sortingLayerName = AuraSortingLayer;
                effect.aura.sortingOrder = AuraSortingOrder;
            }
            else
            {
                // Sort independently even when the parent ship owns a SortingGroup.
                var sorting = visual.AddComponent<SortingGroup>();
                sorting.sortAtRoot = true;
                sorting.sortingLayerName = AuraSortingLayer;
                sorting.sortingOrder = AuraSortingOrder;
                effect.aura = visual.AddComponent<SpriteRenderer>();
            }
            effect.UpdateVisual();
            focus?.IncludeCombatantEffect(effect.aura);
            return effect;
        }

        internal bool IsBoundTo(Ship ship, CommanderSkillType type) =>
            ship != null && owner == ship && !ship.IsDead && generation == ship.SpawnGeneration && fruitType == type;

        private void LateUpdate()
        {
            if (aura == null || hull == null || !IsBoundTo(owner, fruitType))
            {
                Release();
                return;
            }

            frameTime = Mathf.Repeat(frameTime + Time.deltaTime, frames.Length / frameRate);
            UpdateVisual();
        }

        private void UpdateVisual()
        {
            aura.enabled = owner.isActiveAndEnabled && hull.enabled && !hull.forceRenderingOff &&
                hull.sprite != null && hull.color.a > 0f;
            if (!aura.enabled) return;

            int frame = Mathf.FloorToInt(frameTime * frameRate) % frames.Length;
            aura.sprite = frames[frame];
            aura.flipX = hull.flipX;
            aura.color = new Color(1f, 1f, 1f, hull.color.a * Opacity);

            Bounds bounds = hull.bounds;
            float surface = waterContact != null && waterContact.isActiveAndEnabled
                ? Mathf.Max(bounds.min.y, waterContact.SurfaceWorldY) : bounds.min.y;
            float height = Mathf.Max(bounds.max.y - surface, bounds.size.y * 0.55f);
            Vector3 anchor = new(bounds.center.x, surface + height * 0.65f, bounds.center.z);
            if (fruitType == CommanderSkillType.FireArrowRain)
            {
                float facing = hull.flipX ? -1f : 1f;
                anchor.x -= facing * (bounds.size.x - FireArrowReferenceHullWidth) * 0.32f;
                aura.transform.position = anchor;
                return;
            }
            if (fruitType == CommanderSkillType.FleetIronclad)
            {
                float scale = Mathf.Clamp(bounds.size.x, IroncladMinimumScale, IroncladMaximumScale);
                aura.transform.localScale = new Vector3(scale, scale, 1f);
                aura.transform.position = new Vector3(bounds.center.x,
                    surface + scale * IroncladWaterlineOffset, bounds.center.z);
                return;
            }
            if (fruitType == CommanderSkillType.Frost)
            {
                float scale = Mathf.Clamp(bounds.size.x * 1.45f, 1.43f, 2.28f);
                aura.transform.localScale = new Vector3(scale * 0.85f, scale, 1f);
                aura.transform.position = bounds.center;
                return;
            }
            if (fruitType == CommanderSkillType.PetrifyingCharm)
            {
                float scale = Mathf.Clamp(bounds.size.x * 1.45f, 1.43f, 2.28f);
                aura.transform.localScale = Vector3.one * scale;
                aura.transform.position = bounds.center;
                return;
            }
            if (fruitType == CommanderSkillType.Undertow)
            {
                float scale = Mathf.Clamp(bounds.size.x * 1.25f, 1.05f, 2.10f);
                aura.transform.localScale = Vector3.one * scale;
                // The lowest arm root is 19 sprite pixels below the pivot at 64 pixels per unit.
                const float lowestArmRootOffset = 19f / 64f;
                float auraHeightAboveSurface = (height * 0.03f + scale * lowestArmRootOffset) * 0.85f;
                aura.transform.position = new Vector3(bounds.center.x, surface + auraHeightAboveSurface, bounds.center.z);
                return;
            }

            float auraWidth = Mathf.Max(bounds.size.x, MinimumAuraHullWidth) * HullWidthRatio;
            float auraHeight = Mathf.Max(height, MinimumAuraExposedHeight) * AuraHeightRatio;
            // Grow upward on short hulls so the larger aura stays above the same waterline.
            anchor.y += (auraHeight - height * AuraHeightRatio) * 0.5f;
            transform.SetPositionAndRotation(anchor, Quaternion.identity);
            Vector3 inheritedScale = hull.transform.lossyScale;
            Vector3 spriteSize = aura.sprite.bounds.size;
            transform.localScale = new Vector3(
                auraWidth / (spriteSize.x * Mathf.Max(Mathf.Abs(inheritedScale.x), 0.001f)),
                auraHeight / (spriteSize.y * Mathf.Max(Mathf.Abs(inheritedScale.y), 0.001f)), 1f);
        }

        internal void Release()
        {
            HideRenderer();
            DestroyDetachedRenderer();
            owner = null;
            enabled = false;
            Destroy(gameObject);
        }

        private void OnDisable() => HideRenderer();
        private void OnDestroy() => DestroyDetachedRenderer();

        private void HideRenderer()
        {
            if (aura != null) aura.enabled = false;
        }

        private void DestroyDetachedRenderer()
        {
            SpriteRenderer renderer = DetachedRenderer;
            if (renderer == null) return;
            aura = null;
            Destroy(renderer.gameObject);
        }
    }
}

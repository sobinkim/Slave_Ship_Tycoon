using SB.Core;
using UnityEngine;

namespace SB.Scripts.Commander
{
    internal sealed class CaptainCastSilhouette
    {
        private static readonly int GlowId = Shader.PropertyToID("_CaptainCastGlow");
        private static readonly int ShapeId = Shader.PropertyToID("_CaptainCastShape");
        private static readonly int OverlayId = Shader.PropertyToID("_CaptainCastOverlay");
        private const float WhiteHoldFraction = 0.625f;
        private const float WhiteEndFraction = 0.925f;
        private const float GrayFadeInFraction = 0.2f;
        private const float GrayFadeOutStartFraction = 0.68f;
        private const float ScalePeakFraction = 0.035f;
        private const float ScaleEndFraction = 0.72f;
        private const float PeakScaleOffset = 0.388625f;

        private MaterialPropertyBlock properties;
        private Ship owner;
        private int generation;
        private SpriteRenderer hull;
        private SpriteRenderer target;
        private SpriteRenderer fallback;
        private Material fallbackMaterial;
        private CommanderSkillFocusPresentation presentation;
        private float startedAt;
        private float flashSeconds;

        internal Ship Owner => owner;
        internal bool IsActive => owner != null;
        internal float FocusIntensity { get; private set; }
        internal float GrayIntensity { get; private set; }

        internal void Prepare(Ship ship, CommanderSkillFocusPresentation focus, float duration)
        {
            Clear();
            if (ship == null || duration <= 0f) return;

            Animator animator = ship.GetCompo<EntityAnimator>()?.RuntimeAnimator;
            hull = animator != null ? animator.GetComponent<SpriteRenderer>() : null;
            if (hull == null) return;
            owner = ship;
            generation = ship.SpawnGeneration;
            presentation = focus;
            flashSeconds = duration;
            startedAt = -1f;
        }

        internal void Tick()
        {
            if (hull == null && owner == null) return;
            if (owner == null || !owner.isActiveAndEnabled || owner.IsDead ||
                owner.SpawnGeneration != generation || hull == null)
            {
                Clear();
                return;
            }

            if (startedAt < 0f)
            {
                if (presentation != null && !presentation.CanRevealAfterBlackout(0f)) return;
                startedAt = Time.time;
                target = hull.sharedMaterial != null && hull.sharedMaterial.HasProperty(GlowId)
                    ? hull : BindFallback();
                if (target == null)
                {
                    Clear();
                    return;
                }
            }

            float flashAge = Time.time - startedAt;
            if (flashAge >= flashSeconds)
            {
                Clear();
                return;
            }

            Sprite sprite = hull.sprite;
            bool visible = sprite != null && hull.enabled && !hull.forceRenderingOff && hull.color.a > 0f;
            if (target == fallback)
            {
                fallback.enabled = visible;
                fallback.sprite = sprite;
                fallback.flipX = hull.flipX;
                fallback.flipY = hull.flipY;
                fallback.color = new Color(1f, 1f, 1f, hull.color.a);
                fallback.sortingLayerID = hull.sortingLayerID;
                fallback.sortingOrder = Mathf.Min(short.MaxValue, hull.sortingOrder + 1);
            }

            if (!visible)
            {
                GrayIntensity = 0f;
                SetFlash(0f, Vector4.zero);
                return;
            }

            float progress = flashAge / flashSeconds;
            float grayFadeIn = Mathf.SmoothStep(0f, 1f, progress / GrayFadeInFraction);
            float grayFadeOut = Mathf.SmoothStep(1f, 0f,
                Mathf.InverseLerp(GrayFadeOutStartFraction, 1f, progress));
            GrayIntensity = grayFadeIn * grayFadeOut;

            float intensity = 1f - Mathf.SmoothStep(0f, 1f,
                Mathf.InverseLerp(WhiteHoldFraction, WhiteEndFraction, progress));
            float rise = Mathf.SmoothStep(PeakScaleOffset * 0.85f, PeakScaleOffset, progress / ScalePeakFraction);
            float settle = Mathf.SmoothStep(1f, 0f,
                Mathf.InverseLerp(ScalePeakFraction, ScaleEndFraction, progress));
            Bounds bounds = sprite.bounds;
            // Grow around the lower hull so the flash stays rooted near the waterline.
            float pivotX = hull.flipX ? -bounds.center.x : bounds.center.x;
            float bottom = hull.flipY ? -bounds.max.y : bounds.min.y;
            float pivotY = bottom + bounds.size.y * 0.16f;
            SetFlash(intensity, new Vector4(pivotX, pivotY, rise * settle, 0f));
        }

        private SpriteRenderer BindFallback()
        {
            if (fallbackMaterial == null)
            {
                Shader shader = Shader.Find("Fleet/Ship Cloth Waterline");
                if (shader == null) return null;
                fallbackMaterial = new Material(shader) { hideFlags = HideFlags.DontSave };
                fallbackMaterial.SetFloat(OverlayId, 1f);
            }
            if (fallback == null)
            {
                var overlay = new GameObject("Captain Cast Silhouette");
                fallback = overlay.AddComponent<SpriteRenderer>();
                fallback.sharedMaterial = fallbackMaterial;
            }
            fallback.gameObject.layer = hull.gameObject.layer;
            fallback.transform.SetParent(hull.transform, false);
            presentation?.IncludeCombatantEffect(fallback);
            return fallback;
        }

        private void SetFlash(float intensity, Vector4 shape)
        {
            FocusIntensity = intensity;
            if (target == null) return;
            properties ??= new MaterialPropertyBlock();
            target.GetPropertyBlock(properties);
            properties.SetFloat(GlowId, intensity);
            properties.SetVector(ShapeId, shape);
            target.SetPropertyBlock(properties);
        }

        internal void Clear()
        {
            GrayIntensity = 0f;
            SetFlash(0f, Vector4.zero);
            if (fallback != null) fallback.enabled = false;
            owner = null;
            hull = null;
            target = null;
            presentation = null;
        }

        internal void Dispose()
        {
            Clear();
            if (fallback != null) Object.Destroy(fallback.gameObject);
            if (fallbackMaterial != null) Object.Destroy(fallbackMaterial);
        }
    }
}

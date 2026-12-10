using UnityEngine;

namespace SB.Scripts.Commander
{
    internal sealed class FleetQuickfireFadeOut : MonoBehaviour
    {
        private static readonly int VisibilityId = Shader.PropertyToID("_Visibility");

        private Ship owner;
        private int generation;
        private SpriteRenderer streaks;
        private ParticleSystem sparks;
        private FleetQuickfireSkillData data;
        private float animationTime;
        private int frameOffset;
        private float elapsed;
        private Color startColor;
        private MaterialPropertyBlock streakProperties;

        internal void Begin(Ship ship, SpriteRenderer visual, ParticleSystem particles,
            FleetQuickfireSkillData skillData, float currentAnimationTime, int currentFrameOffset)
        {
            owner = ship;
            generation = ship.SpawnGeneration;
            streaks = visual;
            sparks = particles;
            data = skillData;
            animationTime = currentAnimationTime;
            frameOffset = currentFrameOffset;
            startColor = streaks.color;
            if (streaks.sharedMaterial != null && streaks.sharedMaterial.HasProperty(VisibilityId))
            {
                streakProperties = new MaterialPropertyBlock();
                streaks.GetPropertyBlock(streakProperties);
            }
            if (sparks != null)
                sparks.Stop(false, ParticleSystemStopBehavior.StopEmitting);
        }

        private void LateUpdate()
        {
            if (owner == null || !owner.isActiveAndEnabled || owner.IsDead || owner.SpawnGeneration != generation)
            {
                Destroy(gameObject);
                return;
            }

            elapsed += Time.deltaTime;
            float progress = Mathf.Clamp01(elapsed / Mathf.Max(0.01f, data.EffectFadeOutSeconds));
            if (progress < 1f)
            {
                int frame = Mathf.FloorToInt((animationTime + elapsed) * data.EffectFramesPerSecond) + frameOffset;
                streaks.sprite = data.EffectFrames[frame % data.EffectFrames.Length];
                SetVisibility(1f - Mathf.SmoothStep(0f, 1f, progress));
                return;
            }

            streaks.enabled = false;
            if (sparks == null || !sparks.IsAlive(false))
                Destroy(gameObject);
        }

        private void SetVisibility(float visibility)
        {
            if (streakProperties != null)
            {
                streakProperties.SetFloat(VisibilityId, visibility);
                streaks.SetPropertyBlock(streakProperties);
                return;
            }

            Color color = startColor;
            color.a *= visibility;
            streaks.color = color;
        }

        private void OnDisable() => Destroy(gameObject);
    }
}

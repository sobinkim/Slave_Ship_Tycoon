using System;
using SB.Core.EventBus;
using UnityEngine;

namespace SB.Scripts.Visual
{
    [DisallowMultipleComponent, DefaultExecutionOrder(-70)]
    public sealed class ChapterEnvironmentController : MonoBehaviour
    {
        private static readonly int StarlightViewportOffsetXId = Shader.PropertyToID("_StarlightViewportOffsetX");
        [SerializeField] private ChapterDatabase chapterDatabase;
        [SerializeField, Tooltip("별이 깔린 하늘에 충격 흔들림을 전달하는 카메라입니다.")]
        private CameraImpactShake cameraImpactShake;
        [SerializeField] private SpriteRenderer[] skyRenderers = Array.Empty<SpriteRenderer>();
        [SerializeField] private SpriteRenderer[] distantRenderers = Array.Empty<SpriteRenderer>();
        [SerializeField, Tooltip("주간 바다만 연결합니다. 현상금 추적의 밤 배경은 별도 제어를 유지합니다.")]
        private SpriteRenderer[] seaRenderers = Array.Empty<SpriteRenderer>();

        private RendererState[] skyDefaults;
        private RendererState[] distantDefaults;
        private RendererState[] seaDefaults;
        private MaterialPropertyBlock skyProperties;
        public ChapterEnvironmentProfile CurrentProfile { get; private set; }
        internal SpriteRenderer[] SkyRenderers => skyRenderers;
        internal SpriteRenderer[] DistantRenderers => distantRenderers;
        internal SpriteRenderer[] SeaRenderers => seaRenderers;

        private struct RendererState
        {
            public SpriteRenderer Renderer;
            public Sprite Sprite;
            public Material Material;
            public Color Tint;
        }

        private void Awake()
        {
            skyDefaults = Capture(skyRenderers);
            distantDefaults = Capture(distantRenderers);
            seaDefaults = Capture(seaRenderers);
        }

        private void OnEnable()
        {
            Bus<StageStartedEvent>.OnEvent += HandleStageStarted;
            if (cameraImpactShake == null) return;
            cameraImpactShake.ImpactViewportOffsetChanged += ApplySkyShake;
            ApplySkyShake(cameraImpactShake.ImpactViewportOffset);
        }

        private void OnDisable()
        {
            Bus<StageStartedEvent>.OnEvent -= HandleStageStarted;
            if (cameraImpactShake != null) cameraImpactShake.ImpactViewportOffsetChanged -= ApplySkyShake;
            ApplySkyShake(Vector2.zero);
            Apply(null);
        }

        private void ApplySkyShake(Vector2 viewportOffset)
        {
            skyProperties ??= new MaterialPropertyBlock();
            foreach (SpriteRenderer renderer in skyRenderers)
            {
                if (renderer == null) continue;
                renderer.GetPropertyBlock(skyProperties);
                skyProperties.SetFloat(StarlightViewportOffsetXId, viewportOffset.x);
                renderer.SetPropertyBlock(skyProperties);
            }
        }

        private void HandleStageStarted(StageStartedEvent evt)
        {
            ChapterEnvironmentProfile profile = null;
            if (chapterDatabase != null && chapterDatabase.TryGetChapter(evt.Chapter, out ChapterContainer chapter))
                profile = chapter.EnvironmentProfile;
            Apply(profile);
        }

        public void Apply(ChapterEnvironmentProfile profile)
        {
            CurrentProfile = profile;
            ApplyLayer(skyDefaults, profile != null ? profile.SkySprite : null,
                profile != null ? profile.SkyTint : Color.white, null);
            ApplyLayer(distantDefaults, profile != null ? profile.DistantSprite : null,
                profile != null ? profile.DistantTint : Color.white, null);
            ApplyLayer(seaDefaults, null, Color.white, profile != null ? profile.SeaMaterial : null);
        }

        private static RendererState[] Capture(SpriteRenderer[] renderers)
        {
            var states = new RendererState[renderers.Length];
            for (int i = 0; i < renderers.Length; i++)
            {
                SpriteRenderer renderer = renderers[i];
                if (renderer == null) continue;
                states[i] = new RendererState { Renderer = renderer, Sprite = renderer.sprite,
                    Material = renderer.sharedMaterial, Tint = renderer.color };
            }
            return states;
        }

        private static void ApplyLayer(RendererState[] states, Sprite sprite, Color tint, Material material)
        {
            if (states == null) return;
            foreach (RendererState state in states)
            {
                if (state.Renderer == null) continue;
                state.Renderer.sprite = sprite != null ? sprite : state.Sprite;
                state.Renderer.sharedMaterial = material != null ? material : state.Material;
                Color color = state.Tint * tint;
                color.a = state.Renderer.color.a;
                state.Renderer.color = color;
            }
        }
    }
}

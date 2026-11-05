using System;
using SB.Core.EventBus;
using UnityEngine;

namespace SB.Scripts.Visual
{
    [DisallowMultipleComponent, DefaultExecutionOrder(-70)]
    public sealed class ChapterEnvironmentController : MonoBehaviour
    {
        [SerializeField] private ChapterDatabase chapterDatabase;
        [SerializeField] private SpriteRenderer[] skyRenderers = Array.Empty<SpriteRenderer>();
        [SerializeField] private SpriteRenderer[] distantRenderers = Array.Empty<SpriteRenderer>();
        [SerializeField, Tooltip("주간 바다만 연결합니다. 현상금 추적의 밤 배경은 별도 제어를 유지합니다.")]
        private SpriteRenderer[] seaRenderers = Array.Empty<SpriteRenderer>();

        private RendererState[] skyDefaults;
        private RendererState[] distantDefaults;
        private RendererState[] seaDefaults;
        public ChapterEnvironmentProfile CurrentProfile { get; private set; }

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

        private void OnEnable() => Bus<StageStartedEvent>.OnEvent += HandleStageStarted;

        private void OnDisable()
        {
            Bus<StageStartedEvent>.OnEvent -= HandleStageStarted;
            Apply(null);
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

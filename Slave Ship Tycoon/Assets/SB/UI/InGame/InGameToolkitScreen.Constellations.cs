using System;
using SB.Core.EventBus;
using SB.Scripts.Commander;
using SB.Scripts.Fleet;
using SB.Scripts.Visual;
using SB.UI.Recruitment;
using UnityEngine;
using UnityEngine.UIElements;

namespace SB.UI.InGame
{
    public sealed partial class InGameToolkitScreen
    {
        [SerializeField, Tooltip("전투 별자리에 충격 흔들림을 전달하는 카메라입니다.")]
        private CameraImpactShake constellationCameraShake;

        private ConstellationBattle constellationBattle;
        private BattleConstellationSky constellationSky;
        private CommanderSkillFocusPresentation constellationFocus;
        private Constellation? previousConstellation;
        private float constellationTraceStartedAt;

        private void BindConstellationHud()
        {
            constellationBattle = new ConstellationBattle(recruitmentScreen.Constellations);
            constellationSky = new BattleConstellationSky();
            root.Q("constellationSky").Add(constellationSky);
            constellationFocus = FindFirstObjectByType<CommanderSkillFocusPresentation>();
            if (constellationFocus != null)
            {
                constellationFocus.BackgroundVisibilityChanged += SetConstellationSkyOpacity;
                SetConstellationSkyOpacity(constellationFocus.BackgroundVisibility);
            }
            if (constellationCameraShake != null)
            {
                constellationCameraShake.ImpactViewportOffsetChanged += ApplyConstellationShake;
                ApplyConstellationShake(constellationCameraShake.ImpactViewportOffset);
            }
            navigationRoot.Q<Button>("constellationNav").clicked += OpenConstellationAtlas;
            Bus<BattleStartEvent>.OnEvent += OnConstellationBattleStarted;
            Bus<StageBattleEndedEvent>.OnEvent += OnConstellationBattleEnded;
        }

        private void UnbindConstellationHud()
        {
            Bus<BattleStartEvent>.OnEvent -= OnConstellationBattleStarted;
            Bus<StageBattleEndedEvent>.OnEvent -= OnConstellationBattleEnded;
            if (navigationRoot?.Q<Button>("constellationNav") is Button button)
                button.clicked -= OpenConstellationAtlas;
            if (constellationCameraShake != null)
                constellationCameraShake.ImpactViewportOffsetChanged -= ApplyConstellationShake;
            if (constellationFocus != null)
                constellationFocus.BackgroundVisibilityChanged -= SetConstellationSkyOpacity;
            constellationFocus = null;
            constellationSky?.RemoveFromHierarchy();
            constellationSky = null;
            constellationBattle?.Dispose();
            constellationBattle = null;
            previousConstellation = null;
        }

        private void SetConstellationSkyOpacity(float visibility)
        {
            if (constellationSky != null)
                constellationSky.style.opacity = visibility;
        }

        private void ApplyConstellationShake(Vector2 viewportOffset)
        {
            Vector2 panelSize = root.layout.size;
            if (!(panelSize.x > 0f && panelSize.y > 0f)) return;

            // Viewport Y points up while UI Toolkit Y points down.
            constellationSky.style.translate = new Translate(
                viewportOffset.x * panelSize.x, -viewportOffset.y * panelSize.y, 0f);
        }

        private void OpenConstellationAtlas() => recruitmentScreen.OpenAtlas();
        private void OnConstellationBattleStarted(BattleStartEvent evt) => constellationBattle.Begin(evt.BattleSpawnData);
        private void OnConstellationBattleEnded(StageBattleEndedEvent evt) => constellationBattle.End();

        private void UpdateConstellationHud()
        {
            if (constellationBattle == null) return;
            constellationBattle.Tick();
            Constellation? active = constellationBattle.SkyConstellation;
            if (active != previousConstellation)
            {
                constellationSky.parent.EnableInClassList("hidden", !active.HasValue);
                if (active.HasValue)
                {
                    constellationTraceStartedAt = Time.unscaledTime;
                    constellationSky.Show(active.Value);
                }
                previousConstellation = active;
            }
            if (active.HasValue)
            {
                float pulse = 1f - Mathf.Clamp01((Time.time - constellationBattle.LastActivation) / 0.45f);
                constellationSky.SetFrame(Time.unscaledTime - constellationTraceStartedAt, pulse);
            }
        }

        private sealed class BattleConstellationSky : VisualElement
        {
            private const float StarInterval = 0.18f;
            private const float FlareDuration = 0.27f;
            private static readonly Vector2[] Cross =
            {
                new(0f, -8f), new(1.4f, -4f), new(2.5f, -2f), new(6.5f, 0f),
                new(2.5f, 2f), new(1.4f, 4f), new(0f, 8f), new(-1.4f, 4f),
                new(-2.5f, 2f), new(-6.5f, 0f), new(-2.5f, -2f), new(-1.4f, -4f)
            };

            // The sky illustration adds accent stars without adding collection slots.
            private static readonly Vector2[] LeoStars =
            {
                new(.093f, .67f), new(.33f, .39f), new(.67f, .46f),
                new(.69f, .27f), new(.87f, .13f), new(.915f, .26f),
                new(.75f, .63f), new(.74f, .88f), new(.325f, .66f)
            };
            private static readonly int[] LeoLinkOrigins = { 0, 1, 2, 3, 4, 2, 6, 7, 8 };
            private static readonly float[] LeoStarScales = { 1.35f, .92f, 1.24f, .80f, .69f, .66f, .75f, 1.26f, .88f };
            private static readonly Color32 WarmCore = new(255, 252, 211, 255);
            private Constellation kind;
            private float age;
            private float activation;

            public BattleConstellationSky()
            {
                pickingMode = PickingMode.Ignore;
                style.flexGrow = 1f;
                usageHints = UsageHints.DynamicTransform;
                generateVisualContent += Draw;
            }

            public void Show(Constellation value)
            {
                kind = value;
                age = 0f;
                activation = 0f;
                MarkDirtyRepaint();
            }

            public void SetFrame(float elapsed, float pulse)
            {
                int linkCount = kind == Constellation.Leo ? LeoLinkOrigins.Length : ConstellationCollection.StarCount - 1;
                float nextAge = Mathf.Min(elapsed, linkCount * StarInterval + FlareDuration);
                if (Mathf.Approximately(age, nextAge) && Mathf.Approximately(activation, pulse)) return;
                age = nextAge;
                activation = pulse;
                MarkDirtyRepaint();
            }

            private void Draw(MeshGenerationContext context)
            {
                Rect rect = contentRect;
                if (!(rect.width > 0f && rect.height > 0f)) return;

                bool isLeo = kind == Constellation.Leo;
                ReadOnlySpan<Vector2> points = isLeo ? LeoStars : ConstellationChart.GetStarPoints(kind);
                int litStars = Mathf.Min(points.Length, 1 + Mathf.FloorToInt(age / StarInterval));
                int totalLinks = isLeo ? LeoLinkOrigins.Length : points.Length - 1;
                int litLinks = Mathf.Min(totalLinks, Mathf.CeilToInt(age / StarInterval));
                const int glowSegments = 16;
                var mesh = new ConstellationMesh(context,
                    litLinks * 8 + litStars * (1 + glowSegments * 2 + (Cross.Length + 1) * 2),
                    litLinks * 12 + litStars * (glowSegments * 9 + Cross.Length * 6));

                Color accent = ConstellationArt.Tint(kind);
                Color light = Color.Lerp(accent, WarmCore, 0.78f);
                Color line = Color.Lerp(accent, light, 0.65f);
                line.a = 0.71f + activation * 0.13f;
                Color feather = line;
                feather.a = 0.16f + activation * 0.08f;
                for (int i = 0; i < litLinks; i++)
                {
                    int origin = isLeo ? LeoLinkOrigins[i] : i;
                    int destination = (i + 1) % points.Length;
                    float progress = Mathf.SmoothStep(0f, 1f, (age - i * StarInterval) / StarInterval);
                    Vector2 from = Project(rect, points[origin]);
                    Vector2 to = Vector2.Lerp(from, Project(rect, points[destination]), progress);
                    mesh.Line(from, to, 3.7f, feather);
                    mesh.Line(from, to, 1.55f + activation * 0.25f, line);
                }

                for (int i = 0; i < litStars; i++)
                {
                    float starAge = age - i * StarInterval;
                    float visibility = Mathf.SmoothStep(0f, 1f, starAge / 0.065f);
                    float arrival = 1f - Mathf.Clamp01(starAge / FlareDuration);
                    Vector2 point = Project(rect, points[i]);
                    float baseSize = isLeo ? LeoStarScales[i] : (i == 0 || i == points.Length - 1 ? 1.22f : 0.91f);
                    float size = baseSize * (1f + arrival * 0.30f + activation * 0.12f);

                    Color halo = Color.Lerp(accent, light, 0.55f);
                    halo.a = (0.32f + arrival * 0.26f + activation * 0.15f) * visibility;
                    mesh.Glow(point, Vector2.one * (17f * size), halo, glowSegments);
                    Color rays = Color.Lerp(accent, light, 0.69f);
                    rays.a = visibility * 0.87f;
                    mesh.Star(Cross, point, size, rays);
                    Color core = light;
                    core.a = visibility;
                    mesh.Star(Cross, point, size * 0.64f, core);
                }
            }

            private static Vector2 Project(Rect rect, Vector2 point) =>
                rect.position + Vector2.Scale(rect.size, point);
        }
    }
}

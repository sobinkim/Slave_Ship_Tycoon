using System.Collections;
using System.Collections.Generic;
using SB.Scripts.Currency;
using SB.Scripts.Fleet;
using UnityEngine;
using UnityEngine.UIElements;

namespace SB.UI.Recruitment
{
    public sealed partial class RecruitmentToolkitScreen
    {
        private const float ObservationFirstReveal = 0.46f;
        private const float ObservationRevealInterval = 0.105f;
        private const float ObservationSettleTime = 0.42f;
        private const float ObservationTraceDuration = 0.26f;
        private const float ObservationTransferDuration = 0.26f;
        private const float ObservationTransferInterval = 0.023f;
        private ObservationStage observationStage;
        private Coroutine observationRevealRoutine;

        private void BindObservationStage()
        {
            observationStage = new ObservationStage(root.Q("observationRewardArea"));
            root.Q("observationResult").Insert(0, observationStage);
        }

        private void BeginObservationReveal(VisualElement cards)
        {
            StopObservationReveal();
            observationStage.SetRewards(observationRewards, cards);
            root.Q("observationResultRepeat").SetEnabled(false);
            observationRevealRoutine = StartCoroutine(PlayObservationReveal(cards));
        }

        private IEnumerator PlayObservationReveal(VisualElement cards)
        {
            int count = cards.childCount;
            float duration = ObservationTransferStart(count - 1, count) + ObservationTransferDuration + 0.18f;
            int revealed = 0;
            int landed = 0;
            PlayRevealSound(chargeTickSound, 0.79f, 0.52f);
            for (float elapsed = 0f; ; elapsed = Mathf.Min(duration, elapsed + Time.unscaledDeltaTime))
            {
                observationStage.SetFrame(elapsed);
                while (revealed < count && elapsed >= ObservationRevealTime(revealed))
                {
                    PlayRevealSound(starPlacementSound, 0.94f + revealed * 0.061f, revealed == 0 ? 0.90f : 0.46f);
                    revealed++;
                }
                while (landed < count && elapsed >= ObservationTransferStart(landed, count) + ObservationTransferDuration)
                {
                    cards[landed].RemoveFromClassList("is-pending");
                    landed++;
                    if (landed != count) continue;
                    root.Q("observationResultSummary").style.opacity = 1f;
                    PlayRevealSound(starPlacementSound, 1.32f, 0.75f);
                }
                if (elapsed >= duration) break;
                yield return null;
            }
            observationRevealRoutine = null;
            observationStage.StartIdle();
            RefreshObservationRepeat(currencyManager.GetCurrency(CurrencyType.Diamond));
        }

        private void StopObservationReveal()
        {
            observationStage?.StopIdle();
            if (observationRevealRoutine == null) return;
            StopCoroutine(observationRevealRoutine);
            observationRevealRoutine = null;
            StopRevealSound();
        }

        private static float ObservationRevealTime(int index) => ObservationFirstReveal + index * ObservationRevealInterval;

        private static float ObservationTransferStart(int index, int count) =>
            ObservationRevealTime(count - 1) + (count == 1 ? 0.16f : ObservationTraceDuration + 0.08f)
                + index * ObservationTransferInterval;

        private sealed class ObservationStage : VisualElement
        {
            private static readonly Vector2[] MultiStarPositions =
            {
                new(0.11f, 0.56f), new(0.23f, 0.27f), new(0.36f, 0.72f), new(0.50f, 0.41f),
                new(0.64f, 0.68f), new(0.77f, 0.23f), new(0.89f, 0.51f)
            };
            private static readonly Vector2[] Flare = ConstellationStar.Shape(Constellation.Leo);
            private static readonly Color Starlight = new Color32(250, 224, 167, 255);
            private readonly List<Constellation> rewards = new(ConstellationCollection.MultiDrawCount);
            private readonly List<ConstellationStar> skyStars = new(ConstellationCollection.MultiDrawCount);
            private readonly VisualElement rewardArea;
            private readonly IVisualElementScheduledItem idle;
            private VisualElement rewardCards;
            private float elapsed;
            private float idleStartedAt;
            private float idleTime;

            public ObservationStage(VisualElement rewardArea)
            {
                this.rewardArea = rewardArea;
                pickingMode = PickingMode.Ignore;
                AddToClassList("constellation-observation-sky");
                generateVisualContent += Draw;
                rewardArea.RegisterCallback<GeometryChangedEvent>(_ => UpdateSkyStars());
                idle = schedule.Execute(() =>
                {
                    idleTime = Time.unscaledTime - idleStartedAt;
                    MarkDirtyRepaint();
                }).Every(40);
                idle.Pause();
            }

            public void SetRewards(IEnumerable<Constellation> stars, VisualElement cards)
            {
                rewards.Clear();
                rewards.AddRange(stars);
                Clear();
                skyStars.Clear();
                float size = rewards.Count == 1 ? 124f : 67f;
                foreach (var reward in rewards)
                {
                    var star = new ConstellationStar(reward);
                    star.AddToClassList("constellation-observation-star");
                    star.style.visibility = Visibility.Hidden;
                    star.style.width = size;
                    star.style.height = size;
                    star.style.marginLeft = -size * 0.5f;
                    star.style.marginTop = -size * 0.5f;
                    skyStars.Add(star);
                    Add(star);
                }
                rewardCards = cards;
                idleTime = 0f;
                SetFrame(0f);
            }

            public void StartIdle()
            {
                idleStartedAt = Time.unscaledTime;
                idle.Resume();
            }

            public void StopIdle() => idle.Pause();

            public void SetFrame(float time)
            {
                elapsed = time;
                UpdateSkyStars();
                MarkDirtyRepaint();
            }

            private void UpdateSkyStars()
            {
                if (rewards.Count == 0 || !(rewardArea.layout.width > 0f && rewardArea.layout.height > 0f)) return;
                GetSkyView(out _, out Rect constellationRect, out float zoom, out Vector2 shift);
                for (int i = 0; i < skyStars.Count; i++)
                {
                    var star = skyStars[i];
                    float age = elapsed - ObservationRevealTime(i);
                    star.style.visibility = age >= 0f ? Visibility.Visible : Visibility.Hidden;
                    if (age < 0f) continue;

                    Vector2 point = RewardPoint(constellationRect, i) * zoom + shift;
                    star.style.translate = new Translate(point.x, point.y);
                    float settle = 1f - Mathf.Clamp01(age / ObservationSettleTime);
                    star.style.scale = new Scale(Vector2.one * (zoom * (1f + settle * 0.42f)));
                }
            }

            private void GetSkyView(out Rect rewardRect, out Rect constellationRect, out float zoom, out Vector2 shift)
            {
                rewardRect = this.WorldToLocal(rewardArea.worldBound);
                Vector2 pivot = rewardRect.center;

                bool single = rewards.Count == 1;
                float scan = Mathf.SmoothStep(0f, 1f, elapsed / ObservationFirstReveal);
                float afterFirst = Mathf.Max(0f, elapsed - ObservationFirstReveal);
                float remain = 1f - Mathf.SmoothStep(0f, 1f, afterFirst / (single ? 0.36f : 0.82f));
                constellationRect = rewardRect;
                if (!single)
                {
                    Vector2 spread = Vector2.Lerp(Vector2.one, new Vector2(1.17f, 1.50f), 1f - remain);
                    Vector2 size = Vector2.Scale(rewardRect.size, spread);
                    constellationRect = new Rect(pivot - size * 0.5f, size);
                }
                zoom = Mathf.Lerp(1.14f, single ? 1.62f : 1.31f, scan) - remain * 0.01f;
                if (elapsed >= ObservationFirstReveal) zoom = Mathf.Lerp(1f, zoom, remain);
                Vector2 pan = new Vector2(-rewardRect.width * 0.13f, rewardRect.height * 0.19f) * (1f - scan);
                if (elapsed >= ObservationFirstReveal)
                {
                    int beat = Mathf.Min(rewards.Count - 1, Mathf.FloorToInt(afterFirst / ObservationRevealInterval));
                    float age = Mathf.Max(0f, elapsed - ObservationRevealTime(beat));
                    float kick = 1f - Mathf.Clamp01(age / 0.17f);
                    pan += (RewardPoint(constellationRect, beat) - pivot) * (-0.18f * kick);
                    float shake = kick * kick * (beat == 0 ? 15f : 6f);
                    pan += new Vector2(Mathf.Cos(age * 72f), Mathf.Sin(age * 91f) * 0.65f) * shake;
                }
                shift = pivot * (1f - zoom) + pan;
            }

            private void Draw(MeshGenerationContext context)
            {
                Rect rect = contentRect;
                if (rect.width <= 0f || rect.height <= 0f || rewards.Count == 0) return;
                GetSkyView(out Rect rewardRect, out Rect constellationRect, out float zoom, out Vector2 shift);
                DrawSky(context, rect, zoom, shift);
                if (elapsed < ObservationFirstReveal)
                    DrawComet(context, rewardRect, Mathf.SmoothStep(0f, 1f, elapsed / ObservationFirstReveal), zoom, shift);
                int revealed = 0;
                while (revealed < rewards.Count && elapsed >= ObservationRevealTime(revealed)) revealed++;
                DrawRewardLinks(context, constellationRect, revealed, zoom, shift);
                for (int i = 0; i < revealed; i++)
                    DrawReward(context, constellationRect, i, zoom, shift);
                if (revealed == rewards.Count) DrawRewardTransfers(context, constellationRect, zoom, shift);
            }

            private void DrawSky(MeshGenerationContext context, Rect rect, float zoom, Vector2 shift)
            {
                const int stars = 212;
                const int glows = 3;
                const int segments = 32;
                var mesh = new ConstellationMesh(context, stars * 4 + glows * (1 + segments * 2),
                    stars * 6 + glows * segments * 9, zoom, shift);
                Vector2 radii = Vector2.Scale(rect.size, new Vector2(0.65f, 0.46f));
                mesh.Glow(Project(rect, new Vector2(0.20f, 0.44f)), radii, new Color32(60, 109, 168, 75), segments);
                mesh.Glow(Project(rect, new Vector2(0.52f, 0.26f)), radii, new Color32(115, 87, 167, 91), segments);
                mesh.Glow(Project(rect, new Vector2(0.87f, 0.13f)), radii, new Color32(72, 144, 158, 63), segments);
                float time = elapsed + idleTime;
                for (int i = 0; i < stars; i++)
                {
                    float x = ((i * 79 + 9) % 223) / 222f * 1.4f - 0.2f;
                    float y = ((i * 113 + 17) % 227) / 226f * 1.4f - 0.2f;
                    x += Mathf.Sin(time * 0.38f + i * 0.81f) * 0.013f;
                    y += Mathf.Sin(time * 0.44f + i * 1.23f) * 0.008f;
                    Vector2 point = Project(rect, new Vector2(x, y));
                    float flicker = 0.55f + Mathf.Sin(time * (1.7f + i % 5 * 0.23f) + i * 2.33f) * 0.31f;
                    bool bright = i % 7 == 0;
                    Color tint = bright ? Starlight : new Color32(154, 169, 213, 255);
                    tint.a = flicker * (bright ? 0.85f : 0.46f);
                    float size = bright ? 4f : 2.4f;
                    mesh.Line(point, point + Vector2.right * size, size, tint);
                }
            }

            private void DrawComet(MeshGenerationContext context, Rect rect, float scan, float zoom, Vector2 shift)
            {
                const int segments = 9;
                const int glowSegments = 24;
                Vector2 target = RewardPoint(rect, 0);
                Vector2 origin = Project(rect, new Vector2(0.95f, 0.02f));
                Vector2 head = Vector2.LerpUnclamped(origin, target, scan);
                Vector2 tail = Vector2.LerpUnclamped(origin, target, scan - 0.26f);
                float power = Mathf.SmoothStep(0f, 1f, elapsed / 0.16f);
                var mesh = new ConstellationMesh(context,
                    segments * 8 + Flare.Length + 1 + glowSegments * 2 + 1,
                    segments * 12 + Flare.Length * 3 + glowSegments * 9, zoom, shift);
                Color tint = Starlight;
                tint.a = power * 0.32f;
                mesh.Glow(head, new Vector2(70f, 52f), tint, glowSegments);
                for (int i = 0; i < segments; i++)
                {
                    float from = i / (float)segments;
                    float to = (i + 1f) / segments;
                    Vector2 a = Vector2.Lerp(tail, head, from);
                    Vector2 b = Vector2.Lerp(tail, head, to);
                    tint.a = to * to * power;
                    Color halo = tint;
                    halo.a *= 0.23f;
                    mesh.Line(a, b, 20f * to, halo);
                    mesh.Line(a, b, 5f * to, tint);
                }
                tint.a = power;
                mesh.Star(Flare, head, 1.05f + power * 1.05f, tint);
            }

            private void DrawRewardLinks(MeshGenerationContext context, Rect rect, int revealed, float zoom, Vector2 shift)
            {
                if (revealed < 2) return;
                float traceAge = (elapsed - ObservationRevealTime(rewards.Count - 1) - 0.035f) / ObservationTraceDuration;
                bool tracing = traceAge > 0f && traceAge < 1f;
                float traceHead = Mathf.Lerp(rewards.Count - 0.8f, -0.42f, traceAge);
                int lines = (revealed - 1) * (tracing ? 4 : 2);
                var mesh = new ConstellationMesh(context, lines * 4, lines * 6, zoom, shift);
                for (int i = 1; i < revealed; i++)
                {
                    Vector2 from = RewardPoint(rect, i - 1);
                    Vector2 to = RewardPoint(rect, i);
                    Color tint = Color.Lerp(ConstellationArt.Tint(rewards[i - 1]), ConstellationArt.Tint(rewards[i]), 0.5f);
                    float age = (elapsed - ObservationRevealTime(i)) / ObservationSettleTime;
                    float visibility = Mathf.Clamp01(age * 5f);
                    tint.a = 0.16f * visibility;
                    mesh.Line(from, to, 9f, tint);
                    tint.a = 0.62f * visibility;
                    mesh.Line(from, to, 2.2f, tint);
                    if (!tracing) continue;

                    float head = traceHead - (i - 1);
                    Vector2 litFrom = Vector2.Lerp(from, to, Mathf.Clamp01(head));
                    Vector2 litTo = Vector2.Lerp(from, to, Mathf.Clamp01(head + 0.46f));
                    Color flash = Starlight;
                    flash.a = 0.33f;
                    mesh.Line(litFrom, litTo, 14f, flash);
                    flash.a = 0.94f;
                    mesh.Line(litFrom, litTo, 4.3f, flash);
                }
            }

            private void DrawReward(MeshGenerationContext context, Rect rect, int index, float zoom, Vector2 shift)
            {
                const int sparks = 12;
                const int ringSegments = 24;
                const int glowSegments = 24;
                Vector2 point = RewardPoint(rect, index);
                float age = Mathf.Clamp01((elapsed - ObservationRevealTime(index)) / ObservationSettleTime);
                float transient = 1f - age;
                bool bursting = transient > 0.01f;
                int lines = bursting ? ringSegments + sparks : 0;
                var mesh = new ConstellationMesh(context, lines * 4 + Flare.Length + glowSegments * 2 + 2,
                    lines * 6 + Flare.Length * 3 + glowSegments * 9, zoom, shift);
                Color tint = ConstellationArt.Tint(rewards[index]);
                bool single = rewards.Count == 1;
                float effectSize = single ? 2.9f : 1.62f;
                float shimmer = 0.5f + Mathf.Sin((elapsed + idleTime) * 2.1f + index * 1.43f) * 0.5f;
                tint.a = 0.33f + transient * 0.46f + shimmer * 0.12f;
                float halo = effectSize * (32f + transient * 18f);
                mesh.Glow(point, new Vector2(halo, halo), tint, glowSegments);
                Color shock = Color.Lerp(tint, Color.white, 0.65f);
                if (bursting)
                {
                    shock.a = transient * transient * 0.85f;
                    float wave = effectSize * Mathf.Lerp(9f, 43f, Mathf.Sqrt(age));
                    for (int i = 0; i < ringSegments; i++)
                    {
                        float a = i * Mathf.PI * 2f / ringSegments;
                        float b = (i + 0.74f) * Mathf.PI * 2f / ringSegments;
                        mesh.Line(point + Direction(a) * wave, point + Direction(b) * wave, 2.2f, shock);
                    }
                    for (int i = 0; i < sparks; i++)
                    {
                        Vector2 direction = Direction(i * 2.39996f + index);
                        Vector2 spark = point + direction * (wave * (0.73f + i % 5 * 0.18f));
                        mesh.Line(spark, spark - direction * (4f + transient * 8f), i % 5 == 0 ? 3.8f : 2.4f, shock);
                    }
                    mesh.Star(Flare, point, effectSize * (1.4f + transient * 2.1f), shock);
                }
                else
                {
                    shock.a = Mathf.Pow(shimmer, 5f) * 0.86f;
                    Vector2 glint = point + new Vector2(-14f, -16f) * effectSize;
                    mesh.Star(Flare, glint, 0.5f + 0.68f * shimmer, shock);
                }
            }

            private void DrawRewardTransfers(MeshGenerationContext context, Rect rect, float zoom, Vector2 shift)
            {
                const int segments = 7;
                for (int i = 0; i < rewards.Count; i++)
                {
                    float age = (elapsed - ObservationTransferStart(i, rewards.Count)) / ObservationTransferDuration;
                    if (age <= 0f || age >= 1f) continue;
                    Vector2 from = RewardPoint(rect, i) * zoom + shift;
                    Vector2 to = this.WorldToLocal(rewardCards[i][0].worldBound.center);
                    Vector2 bend = Vector2.Lerp(from, to, 0.42f) + new Vector2(i % 2 == 0 ? -64f : 64f, -34f);
                    float travel = age * age;
                    float tail = Mathf.Max(0f, travel - 0.24f);
                    Vector2 head = TransferPoint(from, bend, to, travel);
                    var mesh = new ConstellationMesh(context, segments * 8 + Flare.Length + 1,
                        segments * 12 + Flare.Length * 3);
                    float pulse = Mathf.Clamp01(age * 10f) * Mathf.Clamp01((1.03f - age) * 9f);
                    Color color = Color.Lerp(ConstellationArt.Tint(rewards[i]), Color.white, 0.45f);
                    Vector2 previous = TransferPoint(from, bend, to, tail);
                    for (int segment = 1; segment <= segments; segment++)
                    {
                        float t = segment / (float)segments;
                        Vector2 point = TransferPoint(from, bend, to, Mathf.Lerp(tail, travel, t));
                        color.a = t * pulse * 0.25f;
                        mesh.Line(previous, point, 14f * t, color);
                        color.a = t * pulse * 0.81f;
                        mesh.Line(previous, point, 3.6f * t, color);
                        previous = point;
                    }
                    color.a = pulse;
                    mesh.Star(Flare, head, 0.75f + pulse * 0.70f, color);
                }
            }

            private static Vector2 TransferPoint(Vector2 start, Vector2 bend, Vector2 end, float progress) =>
                Vector2.Lerp(Vector2.Lerp(start, bend, progress), Vector2.Lerp(bend, end, progress), progress);

            private Vector2 RewardPoint(Rect rect, int index) =>
                rewards.Count == 1 ? rect.center : Project(rect, MultiStarPositions[index]);

            private static Vector2 Project(Rect rect, Vector2 point) => rect.position + Vector2.Scale(rect.size, point);
            private static Vector2 Direction(float angle) => new(Mathf.Cos(angle), Mathf.Sin(angle));
        }
    }
}

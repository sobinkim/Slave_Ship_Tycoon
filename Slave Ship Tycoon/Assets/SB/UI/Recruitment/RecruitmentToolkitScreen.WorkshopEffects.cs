using System.Collections;
using System.Collections.Generic;
using SB.Scripts.Fleet;
using UnityEngine;
using UnityEngine.UIElements;

namespace SB.UI.Recruitment
{
    public sealed partial class RecruitmentToolkitScreen
    {
        [SerializeField, Tooltip("전체 화면 합성 연출이 재생되는 동안 적용할 UI Document의 정렬 순서입니다.")]
        private float workshopReactionSortingOrder = 25f;

        private Coroutine workshopEffectRoutine;
        private float previousWorkshopSortingOrder;
        private WorkshopStage workshopStage;
        private WorkshopReaction workshopReaction;

        private void BindWorkshopStage()
        {
            workshopStage = new WorkshopStage();
            root.Q("workshopStage").Insert(0, workshopStage);
            workshopReaction = new WorkshopReaction(root.Q("workshopReaction"), workshopStage);
            var focus = root.Q("workshopFocusIcon");
            focus.pickingMode = PickingMode.Ignore;
            focus.style.left = Length.Percent(WorkshopStage.FocusAnchor.x * 100f);
            focus.style.top = Length.Percent(WorkshopStage.FocusAnchor.y * 100f);
            var confirmLight = new VisualElement { pickingMode = PickingMode.Ignore };
            confirmLight.AddToClassList("constellation-workshop-confirm-light");
            confirmLight.generateVisualContent += DrawWorkshopConfirmLight;
            root.Q<Button>("workshopConfirm").Add(confirmLight);
            var slots = root.Q("workshopSlots");
            slots.Clear();
            for (int i = 0; i < ConstellationCollection.SynthesisCost; i++)
            {
                int index = i;
                var slot = new Button(() =>
                {
                    if (workshopEffectRoutine != null || index >= workshopMaterials.Count) return;
                    workshopMaterials.RemoveAt(index);
                    RefreshWorkshopSelection();
                }) { tooltip = "재료 빼기" };
                slot.AddToClassList("constellation-workshop-slot");
                Vector2 anchor = WorkshopStage.SlotAnchor(i);
                slot.style.left = Length.Percent(anchor.x * 100f);
                slot.style.top = Length.Percent(anchor.y * 100f);
                var socket = new VisualElement { pickingMode = PickingMode.Ignore };
                socket.AddToClassList("constellation-workshop-socket");
                var mark = new Label("+") { pickingMode = PickingMode.Ignore };
                mark.AddToClassList("constellation-workshop-socket-mark");
                socket.Add(mark);
                slot.Add(socket);
                slots.Add(slot);
            }
        }

        private void UnbindWorkshopStage()
        {
            StopWorkshopEffect();
            workshopReaction?.RemoveFromHierarchy();
            workshopReaction = null;
            workshopStage?.RemoveFromHierarchy();
            workshopStage = null;
        }

        private static void DrawWorkshopConfirmLight(MeshGenerationContext context)
        {
            Rect area = context.visualElement.contentRect;
            if (!(area.width > 0f && area.height > 0f)) return;

            const int segments = 20;
            var mesh = new ConstellationMesh(context, segments * 2 + 1, segments * 9);
            mesh.Glow(area.center, area.size * 0.49f, new Color32(239, 173, 62, 72), segments);
        }

        private void BeginWorkshopEffect(Constellation? kind, IReadOnlyList<Constellation?> materials)
        {
            workshopStage.ResetOutcome();
            root.Q<Label>("workshopStatus").RemoveFromClassList("is-success");
            root.Q<Label>("workshopStatus").RemoveFromClassList("is-failure");
            root.Q("workshopConfirm").RemoveFromClassList("is-ready");
            SetWorkshopInputsEnabled(false);
            root.Q<Label>("workshopStatus").text = "다섯 별의 빛이 모이는 중…";
            root.Q<Label>("workshopTarget").text = "별빛을 모으는 중";
            previousWorkshopSortingOrder = document.sortingOrder;
            document.sortingOrder = Mathf.Max(previousWorkshopSortingOrder, workshopReactionSortingOrder);
            workshopReaction.Begin(kind, materials);
            workshopEffectRoutine = StartCoroutine(PlayWorkshopEffect(kind));
        }

        private IEnumerator PlayWorkshopEffect(Constellation? kind)
        {
            const float duration = 1.95f;
            var icon = root.Q("workshopFocusIcon");
            var slots = root.Q("workshopSlots");
            PlayRevealSound(chargeTickSound, 0.92f, 0.68f);
            bool revealed = false;
            for (float elapsed = 0f; elapsed < duration; elapsed += Time.unscaledDeltaTime)
            {
                float progress = elapsed / duration;
                workshopStage.SetProgress(progress);
                workshopReaction.SetProgress(progress);
                icon.style.opacity = 0.23f * (1f - Mathf.Clamp01(progress / WorkshopReaction.LiftAt));
                for (int i = 0; i < slots.childCount; i++)
                {
                    var slot = slots[i];
                    if (slot.childCount > 1)
                    {
                        float departure = (progress - WorkshopReaction.ReleaseAt(i)) / WorkshopReaction.SlotFade;
                        slot[1].style.opacity = 1f - Mathf.SmoothStep(0f, 1f, departure);
                    }
                }

                if (!revealed && progress >= WorkshopReaction.RevealAt)
                {
                    revealed = true;
                    workshopStage.SetOutcome(kind);
                    if (kind.HasValue) PlayRevealSound(starPlacementSound, 1.10f, 0.95f);
                    else PlayFailureSound();
                }
                yield return null;
            }

            workshopEffectRoutine = null;
            ClearWorkshopEffect();
            workshopMaterials.Clear();
            RefreshWorkshop();
            ShowWorkshopFocus(kind, kind.HasValue ? 1f : 0f);
            workshopStage.SetOutcome(kind);
            ShowWorkshopResult(kind);
        }

        private void ShowWorkshopResult(Constellation? kind)
        {
            var result = root.Q<Label>("workshopTarget");
            result.text = kind.HasValue ? $"{ConstellationArt.Name(kind.Value)}의 별 +1" : "합성 실패 · 별빛 소멸";
            result.style.color = kind.HasValue ? ConstellationArt.Tint(kind.Value) : WorkshopStage.FailedTint;
            var status = root.Q<Label>("workshopStatus");
            status.AddToClassList(kind.HasValue ? "is-success" : "is-failure");
            status.text = kind.HasValue ? "새 별을 보관함에 넣었어요." : "재료 별 5개를 소모했어요.";
        }

        private void SetWorkshopInputsEnabled(bool enabled)
        {
            root.Q("workshopAutoFill").SetEnabled(enabled);
            root.Q("workshopClear").SetEnabled(enabled);
            root.Q("workshopCards").SetEnabled(enabled);
            root.Q("workshopSlots").SetEnabled(enabled);
            root.Q("workshopConfirm").SetEnabled(enabled);
        }

        private void StopWorkshopEffect()
        {
            if (workshopEffectRoutine == null) return;
            StopCoroutine(workshopEffectRoutine);
            workshopEffectRoutine = null;
            ClearWorkshopEffect();
        }

        private void ClearWorkshopEffect()
        {
            workshopStage.SetProgress(-1f);
            var icon = root.Q("workshopFocusIcon");
            icon.style.opacity = StyleKeyword.Null;
            workshopReaction.End();
            document.sortingOrder = previousWorkshopSortingOrder;
            foreach (var slot in root.Q("workshopSlots").Children())
                if (slot.childCount > 1) slot[1].style.opacity = StyleKeyword.Null;
            SetWorkshopInputsEnabled(true);
        }

        private sealed class WorkshopStage : VisualElement
        {
            internal static readonly Color Neutral = new Color32(216, 203, 255, 255);
            internal static readonly Color FailedTint = new Color32(240, 151, 150, 255);
            internal static readonly Vector2 FocusAnchor = new(0.5f, 0.665f);
            private const float LensRadius = 105f;
            private const int SpeckCount = 44;
            private const int MeteorSegments = 6;
            private static readonly Color32 Brass = new(188, 156, 101, 255);
            private static readonly Vector2[] LensBezel =
            {
                new(0.29f, 0f), new(0.71f, 0f), new(1f, 0.29f), new(1f, 0.71f),
                new(0.71f, 1f), new(0.29f, 1f), new(0f, 0.71f), new(0f, 0.29f)
            };
            private Color accent = Neutral;
            private readonly Constellation?[] ingredients = new Constellation?[ConstellationCollection.SynthesisCost];
            private int materialCount;
            private float progress = -1f;
            private readonly IVisualElementScheduledItem ambient;
            private float ambientTime;
            private bool failed;

            public WorkshopStage()
            {
                pickingMode = PickingMode.Ignore;
                style.position = Position.Absolute;
                style.left = style.right = style.top = style.bottom = 0;
                generateVisualContent += Draw;
                ambient = schedule.Execute(AdvanceAmbient).Every(33);
                ambient.Pause();
            }

            public void SetAmbientActive(bool active)
            {
                if (active) ambient.Resume();
                else ambient.Pause();
            }

            private void AdvanceAmbient()
            {
                ambientTime = Time.unscaledTime;
                if (progress < 0f) MarkDirtyRepaint();
            }

            public void ResetOutcome()
            {
                failed = false;
                accent = Neutral;
                MarkDirtyRepaint();
            }

            public void SetOutcome(Constellation? kind)
            {
                failed = !kind.HasValue;
                accent = kind.HasValue ? ConstellationArt.Tint(kind.Value) : FailedTint;
                MarkDirtyRepaint();
            }

            public void SetMaterials(IReadOnlyList<Constellation?> materials)
            {
                materialCount = materials.Count;
                for (int i = 0; i < materialCount; i++) ingredients[i] = materials[i];
                MarkDirtyRepaint();
            }

            public static Vector2 SlotAnchor(int index)
            {
                int offset = index - ConstellationCollection.SynthesisCost / 2;
                return new Vector2(0.5f + offset * 0.145f, 0.15f + offset * offset * 0.026f);
            }

            private static Vector2 Project(Rect rect, Vector2 anchor) =>
                rect.position + Vector2.Scale(rect.size, anchor);

            public void SetProgress(float value)
            {
                progress = value;
                MarkDirtyRepaint();
            }

            private void Draw(MeshGenerationContext context)
            {
                Rect rect = contentRect;
                if (rect.width <= 0f || rect.height <= 0f) return;
                Vector2 center = Project(rect, FocusAnchor);
                const int horizontalLines = 6;
                const int verticalLines = 12;
                const int lines = SpeckCount + MeteorSegments + horizontalLines + verticalLines;
                var background = new ConstellationMesh(context, lines * 4, lines * 6);
                Color32 grid = new(90, 128, 142, 23);
                for (int row = 1; row <= horizontalLines; row++)
                {
                    float y = rect.y + rect.height * row / (horizontalLines + 1f);
                    background.Line(new Vector2(rect.x, y), new Vector2(rect.xMax, y), 1f, grid);
                }
                for (int column = 1; column <= verticalLines; column++)
                {
                    float x = rect.x + rect.width * column / (verticalLines + 1f);
                    background.Line(new Vector2(x, rect.y), new Vector2(x, rect.yMax), 1f, grid);
                }
                for (int i = 0; i < SpeckCount; i++)
                {
                    bool near = i % 9 == 0;
                    float x = Mathf.Repeat(((i * 67 + 31) % 137) / 137f - ambientTime * (near ? 0.013f : 0.004f), 1f);
                    Vector2 position = new(rect.x + rect.width * x,
                        rect.y + rect.height * ((i * 73 + 17) % 139) / 139f + Mathf.Sin(ambientTime * 0.7f + i) * 7f);
                    float twinkle = 0.55f + Mathf.Sin(ambientTime * (near ? 1.7f : 0.8f) + i * 2.3f) * 0.40f;
                    float size = near ? 4f : 2f;
                    Color point = Neutral;
                    point.a = twinkle * (near ? 0.52f : 0.28f);
                    background.Line(position, position + Vector2.right * size, size, point);
                }
                DrawMeteor(ref background, rect);

                DrawStarChannels(context, rect, center);
                DrawFocusLens(context, center);
            }

            private void DrawStarChannels(MeshGenerationContext context, Rect rect, Vector2 center)
            {
                const int lineCount = ConstellationCollection.SynthesisCost * 3;
                var mesh = new ConstellationMesh(context, lineCount * 4, lineCount * 6);
                for (int i = 0; i < ConstellationCollection.SynthesisCost; i++)
                {
                    Vector2 socket = Project(rect, SlotAnchor(i));
                    Vector2 intoLens = (center - socket).normalized;
                    Vector2 lensEdge = center - intoLens * (LensRadius - 12f);
                    Vector2 channelStart = socket + intoLens * 34f;
                    bool lit = i < materialCount && progress < WorkshopReaction.ReleaseAt(i);
                    Color line = lit ? IngredientTint(i) : Brass;
                    line.a = lit ? 0.78f : 0.34f;
                    mesh.Line(channelStart, lensEdge, 9f, new Color32(11, 18, 26, 255));
                    mesh.Line(channelStart, lensEdge, lit ? 3.4f : 2.4f, line);
                    float travel = Mathf.Repeat(ambientTime * 0.88f - i * 0.16f, 1f);
                    Vector2 light = Vector2.Lerp(channelStart, lensEdge, travel);
                    line.a = lit ? Mathf.Sin(travel * Mathf.PI) : 0f;
                    mesh.Line(light, light + intoLens * 14f, 5f, line);
                }
            }

            private void DrawFocusLens(MeshGenerationContext context, Vector2 center)
            {
                const int tickCount = 16;
                const int rivetCount = 4;
                const int glowSegments = 20;
                int corners = LensBezel.Length;
                int lines = corners * 3 + tickCount + rivetCount;
                var mesh = new ConstellationMesh(context, 3 * corners + lines * 4 + 2 * glowSegments + 1,
                    9 * (corners - 2) + lines * 6 + 9 * glowSegments);

                Vector2 size = Vector2.one * (LensRadius * 2f);
                var frame = new Rect(center - size * 0.5f, size);
                var shadow = new Rect(frame.position + new Vector2(0f, 6f), size);
                var bevel = new Rect(center - size * 0.473f, size * 0.946f);
                var glass = new Rect(center - size * 0.395f, size * 0.79f);
                mesh.Face(shadow, LensBezel, new Color32(10, 14, 22, 255));
                mesh.Face(frame, LensBezel, new Color32(80, 71, 55, 255));
                mesh.Face(glass, LensBezel, new Color32(15, 26, 39, 255));

                for (int i = 0; i < corners; i++)
                {
                    Vector2 from = LensBezel[i];
                    Vector2 to = LensBezel[(i + 1) % corners];
                    Color edge = Brass;
                    edge.a = i is 0 or 6 or 7 ? 0.89f : 0.48f;
                    mesh.Line(Project(frame, from), Project(frame, to), 4f, edge);
                    Color32 rimShade = i is 0 or 6 or 7 ? new(112, 96, 68, 255) : new(47, 40, 36, 255);
                    mesh.Line(Project(bevel, from), Project(bevel, to), 3f, rimShade);
                    mesh.Line(Project(glass, from), Project(glass, to), 2.4f,
                        new Color32(138, 122, 92, 144));
                }

                Color core = Color.Lerp(new Color32(102, 167, 185, 255), accent, 0.25f);
                float charge = materialCount / (float)ConstellationCollection.SynthesisCost;
                core.a = (0.18f + charge * 0.36f) * (failed ? 0.35f : 1f);
                mesh.Glow(center, Vector2.one * (LensRadius * 0.74f), core, glowSegments);
                for (int i = 0; i < tickCount; i++)
                {
                    Vector2 direction = Direction(i * (Mathf.PI * 2f / tickCount));
                    bool cardinal = i % (tickCount / rivetCount) == 0;
                    Color tick = Brass;
                    tick.a = cardinal ? 0.80f : 0.48f;
                    mesh.Line(center + direction * (cardinal ? 55f : 62f), center + direction * 69f,
                        cardinal ? 2.8f : 1.8f, tick);
                    if (!cardinal) continue;
                    Vector2 bolt = center + direction * 93f - Vector2.right * 2.5f;
                    mesh.Line(bolt, bolt + Vector2.right * 5f, 5f, Brass);
                }
            }

            private void DrawMeteor(ref ConstellationMesh mesh, Rect rect)
            {
                const float cycle = 7.4f;
                float age = Mathf.Clamp01(Mathf.Repeat(ambientTime, cycle) / 1.1f);
                float lane = Mathf.Floor(ambientTime / cycle) % 2f;
                Vector2 head = rect.position + Vector2.Scale(rect.size,
                    new Vector2(0.92f - 0.51f * age, 0.12f + 0.24f * lane + 0.36f * age));
                Vector2 tail = head + new Vector2(112f, -38f);
                float visibility = Mathf.Sin(age * Mathf.PI) * (progress >= 0f ? 0.18f : 0.64f);
                for (int i = 0; i < MeteorSegments; i++)
                {
                    float a = i / (float)MeteorSegments;
                    float b = (i + 1f) / MeteorSegments;
                    Color tint = Neutral;
                    tint.a = visibility * b * b;
                    mesh.Line(Vector2.Lerp(tail, head, a), Vector2.Lerp(tail, head, b), 1f + b * 2f, tint);
                }
            }

            private Color IngredientTint(int index) => ingredients[index] is Constellation kind ? ConstellationArt.Tint(kind) : Neutral;

            private static Vector2 Direction(float angle) => new(Mathf.Cos(angle), Mathf.Sin(angle));
        }

        private sealed class WorkshopReaction : VisualElement
        {
            internal const float LiftAt = 0.35f;
            internal const float RevealAt = 0.54f;
            internal const float SlotFade = 0.045f;
            private const float PixelSize = 4f;
            private const int SuccessSparks = 60;
            private const int WavePixels = 52;
            private const int FailureShards = 44;
            private readonly VisualElement host;
            private readonly WorkshopStage stage;
            private readonly VisualElement shade;
            private readonly VisualElement star;
            private readonly VisualElement copy;
            private readonly Label title;
            private readonly Label detail;
            private IReadOnlyList<Constellation?> materials;
            private Color accent;
            private float progress;
            private bool failed;

            public WorkshopReaction(VisualElement host, WorkshopStage stage)
            {
                this.host = host;
                this.stage = stage;
                shade = host.Q("workshopReactionShade");
                star = host.Q("workshopReactionStar");
                copy = host.Q("workshopReactionCopy");
                title = copy.Q<Label>("workshopReactionTitle");
                detail = copy.Q<Label>("workshopReactionDetail");
                name = "workshopReactionCanvas";
                pickingMode = PickingMode.Ignore;
                style.position = Position.Absolute;
                style.left = style.right = style.top = style.bottom = 0;
                generateVisualContent += Draw;
                host.Insert(1, this);
            }

            internal static float ReleaseAt(int index) => 0.055f + index * 0.026f;

            public void Begin(Constellation? kind, IReadOnlyList<Constellation?> ingredients)
            {
                materials = ingredients;
                failed = !kind.HasValue;
                accent = kind.HasValue ? ConstellationArt.Tint(kind.Value) : WorkshopStage.FailedTint;
                title.text = failed ? "합성 실패" : "합성 성공";
                title.style.color = accent;
                detail.text = kind.HasValue ? $"{ConstellationArt.Name(kind.Value)}의 별 +1" : "재료 별 5개 소모";
                if (kind.HasValue) star.Add(new ConstellationStar(kind));
                host.RemoveFromClassList("hidden");
                SetProgress(0f);
            }

            public void SetProgress(float value)
            {
                progress = value;
                float reveal = Mathf.Clamp01((value - RevealAt) / (1f - RevealAt));
                float exit = 1f - Mathf.SmoothStep(0f, 1f, (value - 0.82f) / 0.18f);
                shade.style.opacity = Mathf.SmoothStep(0f, 0.76f, (value - LiftAt) / (RevealAt - LiftAt)) * exit;
                copy.style.opacity = Mathf.SmoothStep(0f, 1f, reveal * 6f) * exit;
                star.style.opacity = Mathf.SmoothStep(0f, 1f, reveal * 8f) * exit;
                float kick = Mathf.Sin(Mathf.Clamp01(reveal * 2.8f) * Mathf.PI);
                star.style.scale = new Scale(Vector2.one * (1f + kick * 0.26f));
                MarkDirtyRepaint();
            }

            public void End()
            {
                host.AddToClassList("hidden");
                star.Clear();
                materials = null;
            }

            private void Draw(MeshGenerationContext context)
            {
                Rect rect = contentRect;
                if (materials == null || rect.width <= 0f || rect.height <= 0f) return;
                Vector2 result = star.ChangeCoordinatesTo(this, star.contentRect.center);
                if (progress >= RevealAt)
                {
                    float phase = Mathf.Clamp01((progress - RevealAt) / (1f - RevealAt));
                    if (failed) DrawFailure(context, result, rect.size, phase);
                    else DrawSuccess(context, result, rect.size, phase);
                    return;
                }

                Vector2 lens = FromStage(WorkshopStage.FocusAnchor);
                DrawIngredients(context, lens);
                DrawRisingLight(context, lens, result);
            }

            private Vector2 FromStage(Vector2 anchor)
            {
                Rect rect = stage.contentRect;
                return stage.ChangeCoordinatesTo(this, rect.position + Vector2.Scale(rect.size, anchor));
            }

            private void DrawIngredients(MeshGenerationContext context, Vector2 lens)
            {
                const int quadsPerStar = 6;
                var mesh = new ConstellationMesh(context, materials.Count * quadsPerStar * 4,
                    materials.Count * quadsPerStar * 6);
                for (int i = 0; i < materials.Count; i++)
                {
                    float elapsed = progress - ReleaseAt(i);
                    float pull = Mathf.Clamp01(elapsed / 0.25f);
                    Vector2 socket = FromStage(WorkshopStage.SlotAnchor(i));
                    Vector2 point = Vector2.Lerp(socket, lens, pull * pull);
                    Color tint = materials[i] is Constellation kind ? ConstellationArt.Tint(kind) : WorkshopStage.Neutral;
                    tint.a = Mathf.Clamp01(elapsed / SlotFade) * (1f - pull);

                    Color trail = tint;
                    for (int j = 1; j <= 3; j++)
                    {
                        float tailPull = Mathf.Max(0f, pull - j * 0.065f);
                        trail.a = tint.a * (0.9f - 0.22f * j);
                        DrawPixel(ref mesh, Vector2.Lerp(socket, lens, tailPull * tailPull), j == 1 ? 2 : 1, trail);
                    }
                    DrawPixelCross(ref mesh, point, 2, tint);
                }
            }

            private void DrawRisingLight(MeshGenerationContext context, Vector2 lens, Vector2 result)
            {
                const int trailPixels = 7;
                const int quads = trailPixels + 6;
                var mesh = new ConstellationMesh(context, quads * 4, quads * 6);
                float lift = Mathf.SmoothStep(0f, 1f, (progress - LiftAt) / (RevealAt - LiftAt));
                Vector2 heart = Vector2.Lerp(lens, result, lift);
                Color light = WorkshopStage.Neutral;
                light.a = Mathf.SmoothStep(0f, 0.88f, (progress - 0.13f) / 0.21f);

                for (int i = 0; i < trailPixels; i++)
                {
                    float offset = i / (float)trailPixels;
                    Color trail = light;
                    trail.a *= Mathf.Sin(lift * Mathf.PI) * (1f - offset) * 0.65f;
                    DrawPixel(ref mesh, Vector2.Lerp(heart, lens, offset * 0.64f), i < 3 ? 2 : 1, trail);
                }

                Color rim = light;
                rim.a *= 0.30f;
                int scale = Mathf.RoundToInt(Mathf.Lerp(2f, 6f, lift));
                DrawPixelCross(ref mesh, heart, scale, rim);
                DrawPixelCross(ref mesh, heart, Mathf.Max(1, scale / 2), light);
            }

            private void DrawSuccess(MeshGenerationContext context, Vector2 center, Vector2 size, float phase)
            {
                const int quads = SuccessSparks * 3 + WavePixels * 2 + 3;
                var mesh = new ConstellationMesh(context, quads * 4, quads * 6);
                Vector2 reach = new(size.x * 0.70f, size.y * 0.65f);
                float spread = EaseOut(phase);
                Color bright = Color.Lerp(accent, Color.white, 0.66f);
                Color flash = bright;
                flash.a = (1f - Mathf.Clamp01(phase * 4f)) * 0.95f;
                DrawPixelCross(ref mesh, center, 7 + Mathf.RoundToInt(spread * 7f), flash);

                for (int i = 0; i < WavePixels; i++)
                {
                    Vector2 edge = Vector2.Scale(Direction(i * Mathf.PI * 2f / WavePixels), reach);
                    Color pulse = bright;
                    pulse.a = (1f - phase) * (i % 3 == 0 ? 0.80f : 0.48f);
                    DrawPixel(ref mesh, center + edge * Mathf.Lerp(0.14f, 1.08f, spread), i % 3 == 0 ? 2 : 1, pulse);
                    pulse.a *= 0.45f;
                    DrawPixel(ref mesh, center + edge * Mathf.Lerp(0.09f, 0.84f, spread), 1, pulse);
                }

                for (int i = 0; i < SuccessSparks; i++)
                {
                    float age = Mathf.Clamp01((phase - i % 7 * 0.023f) / 0.82f);
                    Vector2 ray = Direction(i * 2.39996f);
                    Vector2 range = Vector2.Scale(ray, reach) * (0.37f + i % 8 * 0.087f);
                    Vector2 point = center + range * EaseOut(age);
                    Color core = Color.Lerp(bright, accent, age);
                    core.a = Mathf.Clamp01(age * 16f) * Mathf.Clamp01((1f - age) * 4.5f);
                    DrawPixel(ref mesh, point, i % 5 == 0 ? 3 : 2, core);
                    core.a *= 0.49f;
                    DrawPixel(ref mesh, point - ray * 12f, 1, core);
                    core.a *= 0.45f;
                    DrawPixel(ref mesh, point - ray * 24f, 1, core);
                }
            }

            private void DrawFailure(MeshGenerationContext context, Vector2 center, Vector2 size, float phase)
            {
                const int coreFragments = 8;
                const int quads = FailureShards * 2 + coreFragments;
                var mesh = new ConstellationMesh(context, quads * 4, quads * 6);
                float breakProgress = EaseOut(Mathf.Clamp01(phase * 2.9f));
                for (int i = 0; i < coreFragments; i++)
                {
                    Vector2 ray = Direction((i + 0.5f) * Mathf.PI * 2f / coreFragments);
                    Color fragment = Color.Lerp(WorkshopStage.Neutral, accent, breakProgress);
                    fragment.a = 0.92f * (1f - breakProgress);
                    DrawPixel(ref mesh, center + ray * Mathf.Lerp(12f, 100f, breakProgress), 5 - i % 3, fragment);
                }

                for (int i = 0; i < FailureShards; i++)
                {
                    float age = Mathf.Clamp01((phase - i % 6 * 0.030f) / 0.85f);
                    Vector2 ray = Direction(i * 2.39996f);
                    float scatter = EaseOut(age);
                    float speed = 0.45f + i % 9 * 0.093f;
                    Vector2 launch = Vector2.Scale(ray, new Vector2(size.x * 0.44f, size.y * 0.27f));
                    Vector2 fall = new(0f, size.y * (0.32f + i % 5 * 0.082f));
                    Vector2 point = center + launch * (scatter * speed) + fall * (age * age);
                    Color shard = Color.Lerp(accent, new Color32(128, 105, 156, 255), age);
                    shard.a = Mathf.Clamp01(age * 18f) * (1f - age) * 0.94f;
                    DrawPixel(ref mesh, point, i % 4 == 0 ? 3 : 2, shard);
                    shard.a *= 0.35f;
                    Vector2 motion = (launch * (1f - age) + fall * age).normalized;
                    DrawPixel(ref mesh, point - motion * 13f, 1, shard);
                }
            }

            private static void DrawPixelCross(ref ConstellationMesh mesh, Vector2 point, int scale, Color tint)
            {
                Vector2 center = SnapToPixels(point);
                float unit = PixelSize * scale;
                Vector2 horizontal = Vector2.right * (unit * 2.5f);
                Vector2 vertical = Vector2.up * (unit * 3.5f);
                mesh.Line(center - horizontal, center + horizontal, unit, tint);
                mesh.Line(center - vertical, center + vertical, unit, tint);
                DrawPixel(ref mesh, center, scale * 3, tint);
            }

            private static void DrawPixel(ref ConstellationMesh mesh, Vector2 point, int cells, Color tint)
            {
                float size = cells * PixelSize;
                Vector2 center = SnapToPixels(point);
                Vector2 halfWidth = Vector2.right * (size * 0.5f);
                mesh.Line(center - halfWidth, center + halfWidth, size, tint);
            }

            private static Vector2 SnapToPixels(Vector2 point) =>
                new(Mathf.Round(point.x / PixelSize) * PixelSize, Mathf.Round(point.y / PixelSize) * PixelSize);

            private static float EaseOut(float t) => 1f - (1f - t) * (1f - t);

            private static Vector2 Direction(float angle) => new(Mathf.Cos(angle), Mathf.Sin(angle));
        }
    }
}


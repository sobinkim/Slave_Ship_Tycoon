using System;
using SB.Scripts.Fleet;
using UnityEngine;
using UnityEngine.UIElements;

namespace SB.UI.Recruitment
{
    internal struct ConstellationMesh
    {
        private readonly MeshWriteData mesh;
        private readonly float zoom;
        private readonly Vector2 offset;
        private ushort next;

        public ConstellationMesh(MeshGenerationContext context, int vertices, int indices,
            float zoom = 1f, Vector2 offset = default)
        {
            mesh = context.Allocate(vertices, indices);
            this.zoom = zoom;
            this.offset = offset;
            next = 0;
        }

        private void VertexAt(Vector2 point, Color32 tint)
        {
            point = point * zoom + offset;
            mesh.SetNextVertex(new Vertex { position = new Vector3(point.x, point.y, Vertex.nearZ), tint = tint });
            next++;
        }

        public void Line(Vector2 start, Vector2 end, float width, Color tint)
        {
            Vector2 direction = (end - start).normalized;
            Vector2 normal = new Vector2(-direction.y, direction.x) * (width * 0.5f);
            ushort first = next;
            VertexAt(start + normal, tint);
            VertexAt(start - normal, tint);
            VertexAt(end - normal, tint);
            VertexAt(end + normal, tint);
            Triangle(first, first + 1, first + 2);
            Triangle(first, first + 2, first + 3);
        }

        public void Star(Vector2[] shape, Vector2 center, float scale, Color tint)
        {
            ushort first = next;
            VertexAt(center, tint);
            foreach (Vector2 point in shape) VertexAt(center + point * scale, tint);
            for (int i = 0; i < shape.Length; i++)
                Triangle(first, first + 1 + i, first + 1 + (i + 1) % shape.Length);
        }

        public void Glow(Vector2 center, Vector2 radius, Color tint, int segments)
        {
            ushort first = next;
            VertexAt(center, tint);
            for (int i = 0; i < segments; i++)
            {
                float angle = i * Mathf.PI * 2f / segments;
                Vector2 edge = Vector2.Scale(new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)), radius);
                Color middle = tint;
                middle.a *= 0.46f;
                Color outer = tint;
                outer.a = 0f;
                VertexAt(center + edge * 0.49f, middle);
                VertexAt(center + edge, outer);
            }
            for (int i = 0; i < segments; i++)
            {
                int inner = first + 1 + i * 2;
                int following = first + 1 + (i + 1) % segments * 2;
                Triangle(first, inner, following);
                Triangle(inner, inner + 1, following + 1);
                Triangle(inner, following + 1, following);
            }
        }

        public void Face(Rect rect, Vector2[] points, Color tint)
        {
            ushort first = next;
            foreach (Vector2 point in points)
                VertexAt(rect.position + Vector2.Scale(rect.size, point), tint);
            for (int i = 1; i < points.Length - 1; i++)
                Triangle(first, first + i, first + i + 1);
        }

        private void Triangle(int a, int b, int c)
        {
            mesh.SetNextIndex((ushort)a);
            mesh.SetNextIndex((ushort)b);
            mesh.SetNextIndex((ushort)c);
        }
    }

    internal static class ConstellationArt
    {
        public static string Name(Constellation kind) => kind switch
        {
            Constellation.Taurus => "황소자리",
            Constellation.Sagittarius => "궁수자리",
            _ => "사자자리"
        };

        public static string Effect(Constellation kind) => kind switch
        {
            Constellation.Taurus => "전열 함선이 8초간 버티면 최대 체력 12%의 보호막을 얻어요.",
            Constellation.Sagittarius => "요격에 성공한 함선의 다음 포격 피해가 30% 증가해요.",
            _ => "서로 다른 함선 3척이 3초 안에 같은 적을 맞히면 5초간 포격 피해가 15% 증가해요."
        };

        public static Color Tint(Constellation kind) => kind switch
        {
            Constellation.Taurus => new Color32(156, 185, 147, 255),
            Constellation.Sagittarius => new Color32(155, 191, 226, 255),
            _ => new Color32(239, 202, 129, 255)
        };

        public static void DrawTokenLight(MeshGenerationContext context, Constellation? kind)
        {
            Rect area = context.visualElement.contentRect;
            if (area.width <= 0f || area.height <= 0f) return;

            const int segments = 20;
            var mesh = new ConstellationMesh(context, 2 * (1 + segments * 2) + 8, 2 * segments * 9 + 12);
            Vector2 center = area.center;
            Vector2 radius = area.size * 0.49f;
            Vector2 drift = kind switch
            {
                Constellation.Taurus => new Vector2(0.17f, -0.24f),
                Constellation.Sagittarius => new Vector2(-0.24f, 0.20f),
                _ => new Vector2(-0.20f, -0.16f)
            };
            Vector2 offset = Vector2.Scale(radius, drift);
            mesh.Glow(center - offset * 0.4f, radius, new Color32(94, 106, 162, 62), segments);
            Color light = kind.HasValue ? Tint(kind.Value) : new Color32(196, 173, 224, 255);
            light.a = 0.35f;
            mesh.Glow(center + offset * 0.75f, radius * 0.94f, light, segments);

            // Two square motes along the light's axis, sized on the icon's pixel grid.
            Vector2 moteOffset = Vector2.Scale(radius, drift.normalized * 0.82f);
            float pixel = Mathf.Min(area.width, area.height) / 32f;
            light.a = 0.44f;
            Vector2 near = center + moteOffset;
            mesh.Line(near, near + Vector2.right * pixel, pixel, light);
            light.a = 0.24f;
            Vector2 far = center - moteOffset + Vector2.up * pixel * 2f;
            mesh.Line(far, far + Vector2.right * pixel, pixel, light);
        }
    }

    internal sealed class ConstellationStar : VisualElement
    {
        private static readonly Vector2[][] Shapes =
        {
            new Vector2[] { new(0,-9), new(3,-3), new(9,0), new(3,3), new(0,9), new(-3,3), new(-9,0), new(-3,-3) },
            new Vector2[] { new(-5,-7), new(5,-7), new(9,0), new(5,7), new(-5,7), new(-9,0) },
            new Vector2[] { new(0,-9), new(7,-2), new(5,5), new(0,9), new(-5,5), new(-7,-2) }
        };

        public ConstellationStar(Constellation? kind, bool withHalo = false)
        {
            pickingMode = PickingMode.Ignore;
            AddToClassList("constellation-star");
            var art = new VisualElement { pickingMode = PickingMode.Ignore };
            art.AddToClassList("constellation-star-art");
            art.AddToClassList(kind switch
            {
                Constellation.Leo => "constellation-star-leo",
                Constellation.Taurus => "constellation-star-taurus",
                Constellation.Sagittarius => "constellation-star-sagittarius",
                _ => "constellation-star-material"
            });
            Add(art);
            if (!withHalo) return;

            generateVisualContent += context =>
            {
                Rect area = contentRect;
                if (area.width <= 0f || area.height <= 0f) return;

                const int haloSegments = 22;
                var mesh = new ConstellationMesh(context, haloSegments * 2 + 1, haloSegments * 9);
                Color halo = kind.HasValue ? ConstellationArt.Tint(kind.Value) : new Color32(216, 203, 255, 255);
                halo.a = 0.52f;
                mesh.Glow(area.center, Vector2.one * (area.width * 0.50f), halo, haloSegments);
            };
        }

        internal static void DrawDiamond(ref ConstellationMesh mesh, Vector2 center, float radius, float width, Color tint)
        {
            Vector2 across = Vector2.right * radius;
            Vector2 vertical = Vector2.up * radius;
            mesh.Line(center - vertical, center + across, width, tint);
            mesh.Line(center + across, center + vertical, width, tint);
            mesh.Line(center + vertical, center - across, width, tint);
            mesh.Line(center - across, center - vertical, width, tint);
        }

        internal static Vector2[] Shape(Constellation kind) => Shapes[(int)kind];
    }

    internal sealed class ConstellationChart : VisualElement
    {
        private const float TurnDuration = 0.28f;
        private const float PlacementDuration = 0.56f;
        private const float CompletionDuration = 1.55f;
        private const float FlarePeriod = 3.1f;
        private const float MeteorPeriod = 9.2f;
        private const int PreviewStarCount = 56;
        private const int AtlasStarCount = 148;
        private const int FullChart = (1 << ConstellationCollection.StarCount) - 1;
        private static readonly Vector2[] MeteorOrigins = { new(.82f, .10f), new(.93f, .24f), new(.62f, .06f) };
        private static readonly Color32 SkyStarlight = new(182, 207, 218, 255);
        private static readonly Vector2[][] Charts =
        {
            new Vector2[] { new(.13f,.75f), new(.35f,.57f), new(.57f,.63f), new(.65f,.24f), new(.83f,.35f) },
            new Vector2[] { new(.14f,.25f), new(.4f,.55f), new(.51f,.74f), new(.64f,.49f), new(.85f,.18f) },
            new Vector2[] { new(.14f,.67f), new(.31f,.24f), new(.48f,.48f), new(.68f,.58f), new(.85f,.32f) }
        };

        internal static ReadOnlySpan<Vector2> GetStarPoints(Constellation kind) => Charts[(int)kind];

        private static readonly Vector2[][] TaurusOutlines =
        {
            // Horns sweep upward from the brow to the outer chart stars.
            new Vector2[] { new(.40f,.47f), new(.31f,.40f), new(.23f,.36f), new(.18f,.31f), new(.14f,.25f),
                new(.16f,.36f), new(.22f,.45f), new(.31f,.49f), new(.37f,.56f) },
            new Vector2[] { new(.63f,.43f), new(.71f,.38f), new(.77f,.32f), new(.82f,.25f), new(.85f,.18f),
                new(.84f,.30f), new(.80f,.40f), new(.73f,.46f), new(.67f,.51f) },
            // Ears, temples and muzzle.
            new Vector2[] { new(.37f,.56f), new(.30f,.55f), new(.25f,.60f), new(.31f,.65f), new(.38f,.63f),
                new(.42f,.70f), new(.44f,.78f), new(.48f,.82f), new(.54f,.82f), new(.58f,.77f),
                new(.60f,.69f), new(.64f,.60f), new(.70f,.62f), new(.76f,.55f), new(.71f,.52f), new(.67f,.51f),
                new(.63f,.43f), new(.55f,.39f), new(.48f,.40f), new(.40f,.47f), new(.37f,.56f) },
            new Vector2[] { new(.42f,.70f), new(.47f,.68f), new(.55f,.68f), new(.60f,.69f) },
            new Vector2[] { new(.41f,.54f), new(.45f,.57f), new(.47f,.57f) },
            new Vector2[] { new(.55f,.56f), new(.58f,.55f), new(.62f,.51f) },
            new Vector2[] { new(.46f,.75f), new(.48f,.74f), new(.49f,.76f) },
            new Vector2[] { new(.53f,.76f), new(.54f,.74f), new(.56f,.75f) }
        };
        private static readonly Vector2[][] TaurusFaces =
        {
            new Vector2[] { new(.40f,.47f), new(.48f,.40f), new(.55f,.39f), new(.63f,.43f), new(.67f,.51f),
                new(.60f,.69f), new(.55f,.68f), new(.47f,.68f), new(.42f,.70f), new(.37f,.56f) },
            new Vector2[] { new(.42f,.70f), new(.47f,.68f), new(.55f,.68f), new(.60f,.69f),
                new(.58f,.77f), new(.54f,.82f), new(.48f,.82f), new(.44f,.78f) }
        };

        private static readonly Vector2[][] LeoOutlines =
        {
            // Broad mane with ear tips and stepped tufts.
            new Vector2[] { new(.51f,.18f), new(.42f,.14f), new(.43f,.22f), new(.34f,.19f), new(.29f,.22f),
                new(.30f,.33f), new(.23f,.29f), new(.25f,.40f), new(.18f,.45f), new(.22f,.51f),
                new(.16f,.59f), new(.24f,.62f), new(.20f,.71f), new(.30f,.72f), new(.28f,.78f),
                new(.39f,.77f), new(.42f,.85f), new(.51f,.90f) },
            new Vector2[] { new(.51f,.18f), new(.60f,.15f), new(.59f,.23f), new(.67f,.18f), new(.73f,.23f),
                new(.72f,.34f), new(.78f,.30f), new(.76f,.41f), new(.83f,.47f), new(.79f,.53f),
                new(.86f,.59f), new(.78f,.63f), new(.81f,.72f), new(.73f,.73f), new(.74f,.79f),
                new(.64f,.77f), new(.61f,.85f), new(.51f,.90f) },
            new Vector2[] { new(.39f,.33f), new(.44f,.31f), new(.51f,.35f), new(.58f,.31f), new(.63f,.33f),
                new(.69f,.43f), new(.68f,.55f), new(.64f,.64f), new(.60f,.69f), new(.59f,.76f),
                new(.55f,.80f), new(.47f,.80f), new(.43f,.76f), new(.42f,.69f), new(.38f,.64f),
                new(.34f,.55f), new(.33f,.43f), new(.39f,.33f) },
            new Vector2[] { new(.28f,.41f), new(.30f,.52f), new(.28f,.56f), new(.35f,.69f), new(.34f,.73f) },
            new Vector2[] { new(.74f,.41f), new(.72f,.52f), new(.74f,.56f), new(.67f,.69f), new(.68f,.73f) },
            new Vector2[] { new(.37f,.45f), new(.42f,.45f), new(.45f,.51f), new(.41f,.51f) },
            new Vector2[] { new(.65f,.45f), new(.60f,.45f), new(.57f,.51f), new(.61f,.51f) },
            new Vector2[] { new(.48f,.59f), new(.54f,.59f), new(.55f,.61f), new(.51f,.65f),
                new(.47f,.61f), new(.48f,.59f) },
            new Vector2[] { new(.51f,.65f), new(.51f,.71f), new(.47f,.73f), new(.43f,.69f) },
            new Vector2[] { new(.51f,.71f), new(.55f,.73f), new(.60f,.69f) }
        };
        private static readonly Vector2[][] LeoFaces =
        {
            new Vector2[] { new(.39f,.33f), new(.63f,.33f), new(.69f,.43f), new(.68f,.55f), new(.64f,.64f),
                new(.59f,.76f), new(.55f,.80f), new(.47f,.80f), new(.43f,.76f), new(.38f,.64f),
                new(.34f,.55f), new(.33f,.43f) }
        };

        private static readonly Vector2[][] SagittariusOutlines =
        {
            // Bow arms and pulled string.
            new Vector2[] { new(.62f,.12f), new(.67f,.15f), new(.72f,.22f), new(.75f,.30f), new(.75f,.38f),
                new(.73f,.48f), new(.68f,.58f), new(.61f,.67f) },
            new Vector2[] { new(.62f,.12f), new(.46f,.32f), new(.61f,.67f) },
            new Vector2[] { new(.44f,.32f), new(.85f,.32f), new(.80f,.28f), new(.82f,.32f),
                new(.80f,.36f), new(.85f,.32f) },
            new Vector2[] { new(.47f,.32f), new(.44f,.29f), new(.41f,.29f), new(.44f,.32f),
                new(.41f,.35f), new(.44f,.35f), new(.47f,.32f) },
            // Profile and swept hood.
            new Vector2[] { new(.22f,.36f), new(.24f,.26f), new(.27f,.21f), new(.31f,.21f), new(.35f,.24f),
                new(.37f,.29f), new(.39f,.32f), new(.37f,.34f), new(.36f,.38f), new(.32f,.40f),
                new(.30f,.44f), new(.27f,.43f), new(.26f,.37f), new(.22f,.36f) },
            new Vector2[] { new(.26f,.32f), new(.29f,.28f), new(.34f,.28f), new(.37f,.29f) },
            // Raised bow arm, bent drawing arm and cloak.
            new Vector2[] { new(.32f,.40f), new(.38f,.39f), new(.53f,.38f), new(.62f,.36f), new(.72f,.34f),
                new(.75f,.35f), new(.75f,.38f), new(.63f,.42f), new(.50f,.45f), new(.40f,.49f) },
            new Vector2[] { new(.44f,.34f), new(.40f,.37f), new(.35f,.44f), new(.30f,.47f), new(.25f,.47f),
                new(.24f,.51f), new(.28f,.55f), new(.34f,.54f), new(.39f,.49f), new(.46f,.36f), new(.44f,.34f) },
            new Vector2[] { new(.26f,.40f), new(.22f,.45f), new(.20f,.56f), new(.14f,.67f), new(.17f,.72f),
                new(.15f,.81f), new(.26f,.78f), new(.33f,.80f), new(.41f,.75f), new(.37f,.66f),
                new(.36f,.57f), new(.40f,.49f) },
            new Vector2[] { new(.28f,.55f), new(.26f,.64f), new(.20f,.74f) },
            new Vector2[] { new(.36f,.57f), new(.32f,.66f), new(.31f,.72f), new(.33f,.80f) }
        };
        private static readonly Vector2[][] SagittariusFaces =
        {
            new Vector2[] { new(.24f,.26f), new(.27f,.21f), new(.31f,.21f), new(.35f,.24f), new(.39f,.32f),
                new(.36f,.38f), new(.32f,.40f), new(.27f,.43f), new(.22f,.36f) },
            new Vector2[] { new(.32f,.40f), new(.53f,.38f), new(.72f,.34f), new(.75f,.38f), new(.63f,.42f),
                new(.40f,.49f) },
            new Vector2[] { new(.26f,.40f), new(.40f,.49f), new(.36f,.57f), new(.41f,.75f), new(.33f,.80f),
                new(.15f,.81f), new(.14f,.67f), new(.20f,.56f) }
        };

        private readonly Button[] slots;
        private readonly bool showBackgroundStars;
        private Constellation kind;
        private int placed;
        private bool interactive;
        private int hoveredSlot = -1;
        private float chartTime;
        private Constellation outgoingKind;
        private int outgoingPlaced;
        private bool outgoingInteractive;
        private int turnDirection;
        private float turnStartedAt;
        private int placementSlot = -1;
        private float placementStartedAt;
        private float completionStartedAt = float.NegativeInfinity;

        public ConstellationChart(Action<int> onSlotSelected = null, bool showBackgroundStars = false)
        {
            this.showBackgroundStars = showBackgroundStars;
            pickingMode = PickingMode.Ignore;
            style.flexGrow = 1f;
            style.alignSelf = Align.Stretch;
            generateVisualContent += Draw;
            if (showBackgroundStars) schedule.Execute(Animate).Every(onSlotSelected == null ? 32 : 16);
            if (onSlotSelected == null) return;

            slots = new Button[ConstellationCollection.StarCount];
            for (int i = 0; i < slots.Length; i++)
            {
                int slot = i;
                var button = new Button(() => onSlotSelected(slot));
                button.AddToClassList("constellation-slot");
                button.RegisterCallback<PointerEnterEvent>(_ => SetHoveredSlot(slot));
                button.RegisterCallback<PointerLeaveEvent>(_ => SetHoveredSlot(-1));
                button.RegisterCallback<FocusInEvent>(_ => SetHoveredSlot(slot));
                button.RegisterCallback<FocusOutEvent>(_ => SetHoveredSlot(-1));
                slots[i] = button;
                Add(button);
            }
        }

        public void Show(Constellation constellation, int placedMask, bool canPlace = false, int direction = 0)
        {
            if (kind != constellation) completionStartedAt = float.NegativeInfinity;
            if (kind != constellation && direction != 0 && slots != null)
            {
                outgoingKind = kind;
                outgoingPlaced = placed;
                outgoingInteractive = interactive;
                turnDirection = direction;
                chartTime = turnStartedAt = Time.unscaledTime;
                placementSlot = -1;
            }
            if (kind != constellation || placed != placedMask || !canPlace) hoveredSlot = -1;
            kind = constellation;
            placed = placedMask;
            interactive = canPlace;
            if (slots != null)
            {
                Vector2[] points = Charts[(int)kind];
                for (int i = 0; i < slots.Length; i++)
                {
                    Button slot = slots[i];
                    slot.style.left = Length.Percent(points[i].x * 100f);
                    slot.style.top = Length.Percent(points[i].y * 100f);
                    slot.tooltip = IsPlaced(placed, i) ? "배치한 별" : "빈 별자리 칸";
                }
                UpdateSlotPicking();
            }
            MarkDirtyRepaint();
        }

        public void PulsePlacement(int slot, bool completed = false)
        {
            placementSlot = slot;
            chartTime = placementStartedAt = Time.unscaledTime;
            if (completed) completionStartedAt = chartTime;
            MarkDirtyRepaint();
        }

        public void ResetMotion()
        {
            turnDirection = 0;
            placementSlot = -1;
            completionStartedAt = float.NegativeInfinity;
            UpdateSlotPicking();
        }

        private static bool IsPlaced(int mask, int slot) => (mask & (1 << slot)) != 0;

        private void UpdateSlotPicking()
        {
            if (slots == null) return;
            for (int i = 0; i < slots.Length; i++)
            {
                bool canPick = turnDirection == 0 && interactive && !IsPlaced(placed, i);
                slots[i].pickingMode = canPick ? PickingMode.Position : PickingMode.Ignore;
                slots[i].SetEnabled(canPick);
            }
        }

        private void SetHoveredSlot(int slot)
        {
            hoveredSlot = slot;
            MarkDirtyRepaint();
        }

        private void Animate()
        {
            if (!(contentRect.width > 0f && contentRect.height > 0f)) return;
            chartTime = Time.unscaledTime;
            if (turnDirection != 0 && chartTime - turnStartedAt >= TurnDuration)
            {
                turnDirection = 0;
                UpdateSlotPicking();
            }
            if (placementSlot >= 0 && chartTime - placementStartedAt >= PlacementDuration)
                placementSlot = -1;
            if (slots != null)
            {
                Rect rect = contentRect;
                GetPlacementView(rect, out float zoom, out Vector2 shift);
                Vector2[] points = Charts[(int)kind];
                for (int i = 0; i < slots.Length; i++)
                {
                    Vector2 anchor = Project(rect, points[i]);
                    Vector2 offset = anchor * (zoom - 1f) + StarOffset(i) * zoom + shift;
                    slots[i].style.translate = new Translate(offset.x, offset.y, 0f);
                }
            }
            MarkDirtyRepaint();
        }

        private Vector2 StarOffset(int index)
        {
            if (!showBackgroundStars) return Vector2.zero;
            float phase = index * 1.7f;
            float amplitude = slots != null ? 1f : 0.45f;
            return new Vector2(Mathf.Sin(chartTime * 0.74f + phase) * 8f,
                Mathf.Sin(chartTime * 0.93f + phase * 1.3f) * 6f) * amplitude;
        }

        private Vector2 BackgroundPoint(Rect rect, int index)
        {
            bool close = index % 5 == 0;
            float x = Mathf.Repeat(index * 0.6180339f + 0.129f + chartTime * (close ? 0.018f : 0.006f), 1f);
            float y = ((index * 59 + 7) % 157 + 2) / 161f + Mathf.Sin(chartTime * 0.43f + index) * 0.013f;
            return Project(rect, new Vector2(x * 0.98f + 0.01f, y));
        }

        private void Draw(MeshGenerationContext context)
        {
            Rect rect = contentRect;
            if (!(rect.width > 0f && rect.height > 0f)) return;
            GetPlacementView(rect, out float zoom, out Vector2 shift);
            float turn = turnDirection == 0 ? 1f : Mathf.SmoothStep(0f, 1f, (chartTime - turnStartedAt) / TurnDuration);
            float travel = Mathf.Min(rect.width * 0.15f, 138f) * turnDirection;
            Vector2 outgoingShift = shift - Vector2.right * (travel * turn);
            Vector2 incomingShift = shift + Vector2.right * (travel * (1f - turn));
            if (showBackgroundStars) DrawSky(context, rect, zoom, shift);
            if (placementSlot >= 0) DrawPlacementPulse(context, rect, zoom, shift);

            if (turnDirection != 0)
                DrawChartLayer(context, rect, outgoingKind, outgoingPlaced, outgoingInteractive, -1, 1f - turn, zoom, outgoingShift);
            DrawChartLayer(context, rect, kind, placed, interactive, hoveredSlot, turn, zoom, incomingShift);
        }

        private void GetPlacementView(Rect rect, out float zoom, out Vector2 shift)
        {
            zoom = 1f;
            shift = Vector2.zero;
            if (placementSlot < 0) return;

            float elapsed = chartTime - placementStartedAt;
            float firstBeat = PlacementBeat(elapsed, 0.25f);
            float secondBeat = PlacementBeat(elapsed - 0.15f, 0.35f) * 0.58f;
            float kick = firstBeat + secondBeat;
            zoom += kick * 0.05f;
            Vector2 star = Project(rect, Charts[(int)kind][placementSlot]);
            Vector2 pivot = Vector2.Lerp(rect.center, star, 0.55f);
            shift = pivot * (1f - zoom) + new Vector2(
                Mathf.Sin(elapsed * 55f) * kick * 3.5f, Mathf.Sin(elapsed * 43f) * kick * 2f);
        }

        private static float PlacementBeat(float elapsed, float duration)
        {
            float phase = Mathf.Clamp01(elapsed / duration);
            return Mathf.Sin(Mathf.PI * phase) * (1f - phase);
        }

        private void DrawPlacementPulse(MeshGenerationContext context, Rect rect, float zoom, Vector2 shift)
        {
            const int segments = 20;
            const int rings = 2;
            var mesh = new ConstellationMesh(context, segments * rings * 4, segments * rings * 6, zoom, shift);
            Vector2 center = Project(rect, Charts[(int)kind][placementSlot]) + StarOffset(placementSlot);
            Color coolTint = Color.Lerp(ConstellationArt.Tint(kind), SkyStarlight, 0.35f);
            float elapsed = chartTime - placementStartedAt;
            for (int ring = 0; ring < rings; ring++)
            {
                float age = (elapsed - ring * 0.15f) / 0.40f;
                float radius = Mathf.Lerp(12f, 98f, 1f - Mathf.Pow(1f - Mathf.Clamp01(age), 2f));
                coolTint.a = Mathf.Clamp01(age * 12f) * Mathf.Pow(1f - Mathf.Clamp01(age), 2f)
                    * (ring == 0 ? 0.88f : 0.52f);
                for (int segment = 0; segment < segments; segment++)
                {
                    float a = segment * Mathf.PI * 2f / segments;
                    float b = (segment + 0.86f) * Mathf.PI * 2f / segments;
                    Vector2 start = center + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * radius;
                    Vector2 end = center + new Vector2(Mathf.Cos(b), Mathf.Sin(b)) * radius;
                    mesh.Line(start, end, ring == 0 ? 2.7f : 1.7f, coolTint);
                }
            }
        }

        private void DrawSky(MeshGenerationContext context, Rect rect, float zoom, Vector2 shift)
        {
            bool drawCompass = slots != null;
            int backgroundCount = drawCompass ? AtlasStarCount : PreviewStarCount;
            const int compassSegments = 24;
            float flarePhase = Mathf.Repeat(chartTime, FlarePeriod) / 0.85f;
            bool hasFlare = flarePhase < 1f;
            Vector2[] flareShape = ConstellationStar.Shape(Constellation.Leo);
            int lineCount = backgroundCount + (drawCompass ? compassSegments * 2 + 8 : 0);
            var mesh = new ConstellationMesh(context,
                lineCount * 4 + (hasFlare ? 2 * (flareShape.Length + 1) : 0),
                lineCount * 6 + (hasFlare ? 6 * flareShape.Length : 0), zoom, shift);
            for (int i = 0; i < backgroundCount; i++)
            {
                bool close = i % 5 == 0;
                Vector2 point = BackgroundPoint(rect, i);
                float twinkle = 0.62f + Mathf.Sin(chartTime * (close ? 2.1f : 0.95f) + i * 1.63f) * 0.32f;
                float size = (close ? 4.5f : 2.8f) * twinkle;
                Color32 tint = BackgroundTint(i);
                tint.a = (byte)(tint.a * twinkle);
                mesh.Line(point, point + Vector2.right * size, size, tint);
            }
            if (hasFlare)
            {
                int index = (Mathf.FloorToInt(chartTime / FlarePeriod) * 17 + 11) % backgroundCount;
                Vector2 point = BackgroundPoint(rect, index);
                float pulse = Mathf.Sin(flarePhase * Mathf.PI);
                float size = Mathf.Lerp(0.5f, drawCompass ? 1.75f : 1.05f, pulse);
                Color halo = Color.Lerp(BackgroundTint(index), SkyStarlight, 0.35f);
                Color core = SkyStarlight;
                halo.a = pulse * 0.48f;
                core.a = pulse * 0.9f;
                mesh.Star(flareShape, point, size, halo);
                mesh.Star(flareShape, point, size * 0.42f, core);
            }
            if (!drawCompass) return;
            DrawCompass(ref mesh, rect, compassSegments);
            DrawMeteors(context, rect, zoom, shift);
        }

        private static Color32 BackgroundTint(int index) =>
            index % 11 == 0 ? new(112, 143, 155, 190) : new(86, 115, 127, 150);

        private void DrawMeteors(MeshGenerationContext context, Rect rect, float zoom, Vector2 shift)
        {
            float shower = Mathf.Repeat(chartTime + 5.2f, MeteorPeriod);
            const float spacing = 0.18f;
            const float duration = 0.64f;
            const int trailSegments = 6;
            float laneShift = Mathf.Sin(Mathf.Floor((chartTime + 5.2f) / MeteorPeriod) * 2.4f);
            for (int i = 0; i < MeteorOrigins.Length; i++)
            {
                float age = (shower - i * spacing) / duration;
                if (age <= 0f || age >= 1f) continue;
                Vector2 origin = MeteorOrigins[i] + new Vector2(laneShift * 0.14f, laneShift * 0.045f);
                Vector2 path = new(-0.46f, 0.44f);
                Vector2 head = Project(rect, origin + path * age);
                Vector2 tail = Project(rect, origin + path * Mathf.Max(0f, age - 0.24f));
                float fade = Mathf.Clamp01(age * 8f) * Mathf.Clamp01((1f - age) * 4f);
                var mesh = new ConstellationMesh(context, trailSegments * 4, trailSegments * 6, zoom, shift);
                for (int j = 0; j < trailSegments; j++)
                {
                    float start = (float)j / trailSegments;
                    float end = (float)(j + 1) / trailSegments;
                    Color tint = Color.Lerp(BackgroundTint(i), SkyStarlight, end);
                    tint.a = fade * end * end * (i == 0 ? 0.84f : 0.54f);
                    mesh.Line(Vector2.Lerp(tail, head, start), Vector2.Lerp(tail, head, end),
                        Mathf.Lerp(1f, 3.1f, end), tint);
                }
            }
        }

        private static void DrawCompass(ref ConstellationMesh mesh, Rect rect, int compassSegments)
        {
            Vector2 center = rect.center;
            float radius = rect.height * 0.32f;
            Color32 engraving = new(79, 101, 105, 120);
            for (int i = 0; i < compassSegments; i++)
            {
                float angle = i * Mathf.PI * 2f / compassSegments;
                float nextAngle = (i + 1) * Mathf.PI * 2f / compassSegments;
                Vector2 direction = new(Mathf.Cos(angle), Mathf.Sin(angle));
                Vector2 next = new(Mathf.Cos(nextAngle), Mathf.Sin(nextAngle));
                mesh.Line(center + direction * radius, center + next * radius, 1.5f, engraving);
                mesh.Line(center + direction * (radius * 0.8f), center + next * (radius * 0.8f), 1f, engraving);
                if (i % 3 == 0)
                {
                    float length = i % 6 == 0 ? 16f : 9f;
                    mesh.Line(center + direction * (radius - length), center + direction * (radius + length), 2f,
                        new Color32(150, 138, 103, 155));
                }
            }
        }

        private void DrawChartLayer(MeshGenerationContext context, Rect rect, Constellation layerKind, int mask,
            bool showSlots, int hovered, float opacity, float zoom, Vector2 shift)
        {
            if (opacity <= 0f) return;
            Vector2[] points = Charts[(int)layerKind];
            Vector2[] shape = ConstellationStar.Shape(layerKind);
            bool isAtlas = slots != null;
            float completionAge = layerKind == kind ? chartTime - completionStartedAt : float.PositiveInfinity;
            bool completing = isAtlas && mask == FullChart && completionAge < CompletionDuration;
            if (isAtlas && mask == FullChart)
                DrawCompletedFigure(context, rect, layerKind, completionAge, opacity, zoom, shift);

            float scale = Mathf.Clamp(rect.width / 475f, 0.48f, 1.8f);
            int boxCount = 0;
            if (showSlots)
                for (int i = 0; i < points.Length; i++)
                    if (!IsPlaced(mask, i)) boxCount++;
            int starCount = points.Length - boxCount;
            int linesPerLink = 1 + (isAtlas ? 1 : 0) + (completing ? 1 : 0);
            int lineCount = (points.Length - 1) * linesPerLink + boxCount * 6;
            int starLayers = isAtlas ? 2 : 1;
            var mesh = new ConstellationMesh(context,
                lineCount * 4 + starCount * starLayers * (shape.Length + 1),
                lineCount * 6 + starCount * starLayers * shape.Length * 3, zoom, shift);
            Color mainTint = ConstellationArt.Tint(layerKind);
            if (isAtlas) mainTint = Color.Lerp(mainTint, Color.white, 0.28f);
            mainTint.a = opacity;
            Color shadow = new Color(0.048f, 0.06f, 0.13f, opacity * 0.85f);
            Color looseLink = isAtlas ? new Color(0.49f, 0.57f, 0.72f, opacity)
                : new Color32(77, 102, 115, (byte)(opacity * 255f));
            for (int i = 1; i < points.Length; i++)
            {
                Color tint = IsPlaced(mask, i - 1) && IsPlaced(mask, i)
                    ? mainTint : looseLink;
                Vector2 start = Project(rect, points[i - 1]) + StarOffset(i - 1);
                Vector2 end = Project(rect, points[i]) + StarOffset(i);
                if (completing)
                {
                    float pulse = CompletionPulse(completionAge, i - 0.5f);
                    Color glow = Color.Lerp(mainTint, Color.white, 0.42f);
                    glow.a = pulse * opacity * 0.34f;
                    mesh.Line(start, end, 11f * scale, glow);
                    tint = Color.Lerp(tint, Color.white, pulse * 0.92f);
                }
                if (isAtlas) mesh.Line(start, end, 3.6f * scale, shadow);
                mesh.Line(start, end, Mathf.Max(1f, isAtlas ? 1.55f * scale : scale), tint);
            }
            for (int i = 0; i < points.Length; i++)
            {
                Vector2 position = Project(rect, points[i]) + StarOffset(i);
                Color tint = mainTint;
                if (showSlots && !IsPlaced(mask, i))
                {
                    bool focused = hovered == i;
                    float extent = (focused ? 18f : 15f) * scale;
                    Color rim = tint;
                    rim.a *= focused ? 1f : 0.65f + Mathf.Sin(chartTime * 2.3f + i * 0.6f) * 0.13f;
                    ConstellationStar.DrawDiamond(ref mesh, position, extent, focused ? 3f : 2f, rim);
                    float cross = extent * 0.45f;
                    mesh.Line(position - Vector2.right * cross, position + Vector2.right * cross, 2.5f, tint);
                    mesh.Line(position - Vector2.up * cross, position + Vector2.up * cross, 2.5f, tint);
                    continue;
                }
                if (!IsPlaced(mask, i)) tint = isAtlas ? looseLink : new Color32(104, 128, 139, (byte)(opacity * 255f));
                float size = scale;
                if (layerKind == kind && i == placementSlot)
                {
                    float flash = 1f - Mathf.Clamp01((chartTime - placementStartedAt) / 0.28f);
                    tint = Color.Lerp(tint, Color.white, flash * 0.8f);
                    size *= 1f + flash * 0.58f;
                }
                if (completing)
                {
                    float pulse = CompletionPulse(completionAge, i);
                    size *= 1f + pulse * 0.66f;
                    tint = Color.Lerp(tint, Color.white, pulse * 0.9f);
                }
                if (isAtlas) mesh.Star(shape, position, size * 1.23f, shadow);
                mesh.Star(shape, position, size, tint);
            }
        }

        private static float CompletionPulse(float age, float index)
        {
            float phase = (age - 0.18f - index * 0.11f) / 0.36f;
            return Mathf.Sin(Mathf.Clamp01(phase) * Mathf.PI);
        }

        private static void DrawCompletedFigure(MeshGenerationContext context, Rect rect, Constellation kind,
            float age, float opacity, float zoom, Vector2 shift)
        {
            float trace = Mathf.Clamp01((age - 0.39f) / 0.75f);
            if (trace <= 0f) return;
            (Vector2[][] outlines, Vector2[][] faces) = kind switch
            {
                Constellation.Leo => (LeoOutlines, LeoFaces),
                Constellation.Sagittarius => (SagittariusOutlines, SagittariusFaces),
                _ => (TaurusOutlines, TaurusFaces)
            };
            int vertices = 0;
            int indices = 0;
            foreach (Vector2[] path in outlines)
            {
                vertices += (path.Length - 1) * 12;
                indices += (path.Length - 1) * 18;
            }
            foreach (Vector2[] face in faces)
            {
                vertices += face.Length;
                indices += (face.Length - 2) * 3;
            }

            var mesh = new ConstellationMesh(context, vertices, indices, zoom, shift);
            Color accent = ConstellationArt.Tint(kind);
            Color fill = accent;
            fill.a = Mathf.SmoothStep(0f, 0.17f, trace) * opacity;
            foreach (Vector2[] face in faces) mesh.Face(rect, face, fill);

            for (int pathIndex = 0; pathIndex < outlines.Length; pathIndex++)
            {
                Vector2[] path = outlines[pathIndex];
                float pathStart = pathIndex < 2 ? 0f : pathIndex == 2 ? 0.18f : 0.44f;
                for (int i = 1; i < path.Length; i++)
                {
                    float position = Mathf.Lerp(pathStart, 0.9f, (i - 1f) / (path.Length - 1));
                    float reveal = Mathf.Clamp01((trace - position) * 10f);
                    Vector2 from = Project(rect, path[i - 1]);
                    Vector2 to = Vector2.Lerp(from, Project(rect, path[i]), reveal);
                    float glint = Mathf.Sin(reveal * Mathf.PI);
                    Color halo = accent;
                    halo.a = (0.10f + glint * 0.19f) * reveal * opacity;
                    Color shadow = new Color(0.055f, 0.063f, 0.14f, 0.78f * reveal * opacity);
                    Color ink = Color.Lerp(accent, Color.white, 0.26f + glint * 0.65f);
                    ink.a = (0.82f + glint * 0.17f) * reveal * opacity;
                    mesh.Line(from, to, 13f, halo);
                    mesh.Line(from, to, 7f, shadow);
                    mesh.Line(from, to, pathIndex >= 4 ? 3.9f : 3.5f, ink);
                }
            }
        }

        private static Vector2 Project(Rect rect, Vector2 point) =>
            new(rect.x + rect.width * point.x, rect.y + rect.height * point.y);
    }
}

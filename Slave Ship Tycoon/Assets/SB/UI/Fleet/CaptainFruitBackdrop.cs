using SB.Scripts.Commander;
using UnityEngine;
using UnityEngine.UIElements;

namespace SB.UI.Fleet
{
    internal sealed class CaptainFruitBackdrop : VisualElement
    {
        private static readonly Color32 WindColor = new(88, 146, 166, 255);
        private static readonly Color32 LightningColor = new(220, 157, 66, 255);
        private static readonly Color32 ArmorColor = new(211, 166, 81, 255);
        private static readonly Color32 EmberColor = new(212, 104, 53, 255);
        private static readonly Color32 FlameShadow = new(156, 59, 36, 255);
        private static readonly Color32 FlameCore = new(247, 157, 67, 255);
        private static readonly Color32 WindHighlight = new(173, 218, 220, 255);
        private static readonly Color32 GoldHighlight = new(245, 214, 146, 255);
        private static readonly Color32 WindShadow = new(43, 99, 132, 255);
        private static readonly Color32 GoldShadow = new(132, 81, 37, 255);
        private static readonly Vector2 FireballTail = new(-0.7071f, -0.7071f);
        private static readonly (float X, float Phase, float Speed)[] Snowflakes =
        {
            (0.17f, 0.30f, 0.37f),
            (0.41f, 0.78f, 0.43f),
            (0.64f, 0.08f, 0.40f),
            (0.83f, 0.58f, 0.34f)
        };
        private static readonly Vector2[] BoltPath =
        {
            new(0.12f, 0.13f), new(0.36f, 0.13f), new(0.44f, 0.23f), new(0.56f, 0.22f),
            new(0.65f, 0.32f), new(0.79f, 0.31f), new(0.92f, 0.40f)
        };
        private static readonly Vector2[] ArmorOutline =
        {
            new(0.50f, 0.08f), new(0.61f, 0.16f), new(0.80f, 0.22f),
            new(0.76f, 0.51f), new(0.67f, 0.64f), new(0.50f, 0.77f),
            new(0.33f, 0.64f), new(0.24f, 0.51f), new(0.20f, 0.22f), new(0.39f, 0.16f)
        };

        private readonly IVisualElementScheduledItem animation;
        private readonly PixelFrame frame = new();
        private CommanderSkillType fruit;
        private float startTime;

        public CaptainFruitBackdrop()
        {
            pickingMode = PickingMode.Ignore;
            AddToClassList("captain-fruit-backdrop");
            generateVisualContent += Draw;
            animation = schedule.Execute(MarkDirtyRepaint).Every(83);
            animation.Pause();
        }

        public void SetFruit(CommanderSkillType type)
        {
            if (fruit == type) return;
            fruit = type;
            startTime = Time.unscaledTime;
            if (fruit == CommanderSkillType.None)
                animation.Pause();
            else
                animation.Resume();
            MarkDirtyRepaint();
        }

        private void Draw(MeshGenerationContext context)
        {
            Vector2 size = contentRect.size;
            if (size.x < 1f || size.y < 1f || fruit == CommanderSkillType.None) return;
            frame.Clear();
            float time = Mathf.Floor((Time.unscaledTime - startTime) * 12f) / 12f;
            switch (fruit)
            {
                case CommanderSkillType.FleetQuickfire:
                    DrawWind(frame, time);
                    break;
                case CommanderSkillType.LightningStrike:
                    DrawLightning(frame, time);
                    break;
                case CommanderSkillType.FleetIronclad:
                    DrawArmor(frame, time);
                    break;
                case CommanderSkillType.FireArrowRain:
                    DrawEmbers(frame, time);
                    break;
                case CommanderSkillType.PetrifyingCharm:
                    DrawCharm(frame, time);
                    break;
                case CommanderSkillType.Frost:
                    DrawFrost(frame, time);
                    break;
                case CommanderSkillType.Undertow:
                    DrawUndertow(frame, time);
                    break;
            }
            frame.Draw(context, size);
        }

        private static void DrawCharm(PixelFrame frame, float time)
        {
            for (int i = 0; i < 7; i++)
            {
                float progress = Mathf.Repeat(time * (0.37f + i % 3 * 0.08f) + i * 0.29f, 1f);
                float x = 0.07f + Mathf.Repeat(i * 0.39f, 1f) * 0.86f;
                Vector2 center = new(x + Mathf.Sin(progress * 5f + i) * 0.07f, 1.05f - progress * 1.12f);
                float unit = i % 3 == 0 ? 0.040f : 0.025f;
                float alpha = Mathf.Sin(progress * Mathf.PI) * 0.82f;
                int width = i % 3 == 0 ? 2 : 1;
                CharmHeartArt.Draw((dx, dy, color) =>
                    frame.Dot(center + new Vector2(dx * unit, dy * unit), color, color.a / 255f, width), alpha);
                frame.Dot(center + new Vector2(0.10f, 0.13f), new Color32(255, 151, 179, 255), alpha * 0.7f);
            }
        }

        private static void DrawUndertow(PixelFrame frame, float time)
        {
            Color32 core = new(136, 233, 175, 255);
            Color32 trail = new(41, 151, 125, 255);
            for (int i = 0; i < 9; i++)
            {
                float rise = Mathf.Repeat(time * (0.36f + i % 3 * 0.05f) + i * 0.31f, 1f);
                float x = 0.07f + Mathf.Repeat(i * 0.389f, 1f) * 0.86f;
                Vector2 tip = new(x + Mathf.Sin(rise * 6f + i) * 0.06f, 1.04f - rise);
                float alpha = Mathf.Sin(rise * Mathf.PI) * 0.78f;
                frame.Dot(tip, core, alpha, i % 3 == 0 ? 2 : 1);
                frame.Dot(tip + new Vector2(-0.02f, 0.04f), trail, alpha);
                frame.Dot(tip + new Vector2(-0.03f, 0.09f), trail, alpha * 0.5f);
            }
        }

        private static void DrawFrost(PixelFrame frame, float time)
        {
            Color32 rim = new(85, 171, 225, 255);
            Color32 core = new(198, 242, 255, 255);
            for (int i = 0; i < 8; i++)
            {
                float fall = Mathf.Repeat(time * (0.19f + i % 3 * 0.035f) + i * 0.347f, 1f);
                float x = Mathf.Lerp(0.08f, 0.92f, Mathf.Repeat(i * 0.618f + 0.11f, 1f));
                float shimmer = 0.72f + 0.28f * Mathf.Sin(time * 3f + i * 2.4f);
                float alpha = Mathf.Sin(fall * Mathf.PI) * shimmer * 0.55f;
                frame.Dot(new Vector2(x, fall), i % 3 == 0 ? core : rim, alpha);
            }

            for (int i = 0; i < Snowflakes.Length; i++)
            {
                var (x, phase, speed) = Snowflakes[i];
                float fall = Mathf.Repeat(time * speed + phase, 1f);
                Vector2 center = new(x, Mathf.Lerp(-0.13f, 1.13f, fall));
                float alpha = Mathf.SmoothStep(0f, 1f, fall * 8f) *
                    Mathf.SmoothStep(0f, 1f, (1f - fall) * 8f);
                frame.Snowflake(center, core, rim, alpha * 0.86f);
            }
        }

        private static void DrawWind(PixelFrame frame, float time)
        {
            for (int i = 0; i < 10; i++)
            {
                float progress = Mathf.Repeat(time * (0.58f + i % 4 * 0.10f) + i * 0.37f, 1f);
                float x = Mathf.Lerp(-0.12f, 1.32f, progress);
                Vector2 head = new(x, 0.16f + i * 0.10f - x * 0.24f);
                Vector2 tail = new(-0.29f - i % 3 * 0.07f, 0.08f);
                float alpha = Mathf.Sin(progress * Mathf.PI) * (i % 2 == 0 ? 0.94f : 0.69f);
                Vector2 rim = new(0f, 0.024f);
                frame.Line(head + tail + rim, head + rim, WindShadow, alpha * 0.64f);
                frame.Line(head + tail, head, WindColor, alpha * 0.79f);
                frame.Line(head + tail * 0.38f, head, WindHighlight, alpha);
                frame.Dot(head + new Vector2(0.042f, -0.013f), WindHighlight, alpha * 0.72f, i % 3 == 0 ? 2 : 1);
            }
            for (int i = 0; i < 17; i++)
            {
                float progress = Mathf.Repeat(time * (0.47f + i % 3 * 0.16f) + i * 0.37f, 1f);
                float x = Mathf.Lerp(-0.05f, 1.05f, progress);
                float y = 0.15f + Mathf.Repeat(i * 0.29f, 1f) * 0.83f - progress * 0.13f;
                float alpha = Mathf.Sin(progress * Mathf.PI) * (i % 3 == 0 ? 0.72f : 0.47f);
                frame.Dot(new(x, y), i % 3 == 0 ? WindHighlight : WindColor, alpha);
                if (i % 3 == 0)
                    frame.Line(new(x - 0.08f, y), new(x - 0.03f, y), WindColor, alpha * 0.65f);
            }
        }

        private static void DrawLightning(PixelFrame frame, float time)
        {
            float loop = Mathf.Repeat(time, 1.42f);
            float flash = loop < 0.09f ? 0.93f : loop < 0.19f ? 0.52f
                : loop >= 0.32f && loop < 0.43f ? 0.62f : 0f;
            if (flash > 0f)
            {
                Vector2 rim = new(0f, 0.026f);
                for (int i = 1; i < BoltPath.Length; i++)
                {
                    frame.Line(BoltPath[i - 1] + rim, BoltPath[i] + rim, LightningColor, flash * 0.7f);
                    frame.Line(BoltPath[i - 1], BoltPath[i], GoldHighlight, flash);
                }
                frame.Line(BoltPath[2], new(0.37f, 0.34f), LightningColor, flash * 0.76f);
                frame.Line(new(0.37f, 0.34f), new(0.24f, 0.39f), LightningColor, flash * 0.51f);
                frame.Line(BoltPath[4], new(0.61f, 0.42f), LightningColor, flash * 0.64f);
                frame.Line(BoltPath[5], new(0.86f, 0.22f), LightningColor, flash * 0.62f);
            }

            DrawSideBolt(frame, loop, 0.08f, new(0.15f, 0.24f), new(0.30f, 0.65f));
            DrawSideBolt(frame, loop, 0.17f, new(0.85f, 0.19f), new(0.73f, 0.76f));
            DrawSideBolt(frame, loop, 0.35f, new(0.37f, 0.65f), new(0.13f, 0.90f));
            DrawSideBolt(frame, loop, 0.49f, new(0.71f, 0.15f), new(0.93f, 0.50f));
            DrawSideBolt(frame, loop, 0.64f, new(0.07f, 0.49f), new(0.40f, 0.87f));
            DrawSideBolt(frame, loop, 0.82f, new(0.60f, 0.51f), new(0.91f, 0.92f));
            DrawSideBolt(frame, loop, 1.04f, new(0.08f, 0.17f), new(0.21f, 0.57f));
            DrawSideBolt(frame, loop, 1.19f, new(0.81f, 0.13f), new(0.68f, 0.79f));

            for (int i = 0; i < 16; i++)
            {
                float progress = Mathf.Repeat(time * 0.68f + i * 0.29f, 1f);
                float x = 0.08f + Mathf.Repeat(i * 0.37f, 1f) * 0.84f;
                float alpha = Mathf.Sin(progress * Mathf.PI) * (0.46f + flash * 0.40f);
                Vector2 spark = new(x, 0.10f + Mathf.Repeat(i * 0.21f, 1f) * 0.57f + progress * 0.29f);
                if (i % 4 == 0)
                    frame.Spark(spark, GoldHighlight, LightningColor, alpha);
                else
                    frame.Dot(spark, LightningColor, alpha, i % 3 == 0 ? 2 : 1);
            }
            // Sparks scatter from the two forks as the bolt fades.
            for (int i = 0; i < 7; i++)
            {
                float delay = i * 0.028f;
                if (loop < delay || loop > delay + 0.62f) continue;
                float age = (loop - delay) / 0.62f;
                Vector2 origin = BoltPath[i % 2 == 0 ? 2 : 5];
                Vector2 drift = new((i - 3) * 0.065f, 0.14f + i % 3 * 0.11f);
                Vector2 spark = origin + drift * age;
                float alpha = (1f - age) * 0.78f;
                if (i % 3 == 0 && age < 0.36f)
                    frame.Spark(spark, GoldHighlight, LightningColor, alpha);
                else
                    frame.Dot(spark, LightningColor, alpha);
            }
        }

        private static void DrawSideBolt(PixelFrame frame, float loop, float start, Vector2 origin, Vector2 end)
        {
            float age = loop - start;
            if (age < 0f || age >= 0.25f) return;
            float alpha = age < 0.11f ? 0.78f : 0.43f;
            Vector2 bend = Vector2.Lerp(origin, end, 0.35f) + new Vector2(0.07f, -0.018f);
            Vector2 fork = Vector2.Lerp(origin, end, 0.64f) - new Vector2(0.046f, -0.01f);
            frame.Line(origin, bend, LightningColor, alpha);
            frame.Line(bend, fork, GoldHighlight, alpha);
            frame.Line(fork, end, LightningColor, alpha * 0.8f);
            frame.Line(fork, fork + new Vector2(0.095f, 0.08f), LightningColor, alpha * 0.62f);
        }

        private static void DrawArmor(PixelFrame frame, float time)
        {
            float gleam = Mathf.Repeat(time * 5.2f, ArmorOutline.Length);
            float lift = Mathf.Sin(time * 4.2f) * 0.035f;
            Vector2 center = new(0.5f, 0.42f);
            Vector2 motion = new(0f, lift);
            for (int i = 0; i < ArmorOutline.Length; i++)
            {
                Vector2 from = ArmorOutline[i] + motion;
                Vector2 to = ArmorOutline[(i + 1) % ArmorOutline.Length] + motion;
                Vector2 insetFrom = Vector2.Lerp(from, center + motion, 0.15f);
                Vector2 insetTo = Vector2.Lerp(to, center + motion, 0.15f);
                float distance = Mathf.Repeat(gleam - i, ArmorOutline.Length);
                frame.Line(from + new Vector2(0.02f, 0.025f), to + new Vector2(0.02f, 0.025f), GoldShadow, 0.60f);
                frame.Line(insetFrom, insetTo, ArmorColor, distance < 3f ? 0.67f : 0.36f);
                frame.Line(from, to, distance < 3f ? GoldHighlight : ArmorColor, distance < 3f ? 0.95f : 0.64f);
                if (distance < 1.5f)
                    frame.Spark(from, GoldHighlight, ArmorColor, 0.9f);
            }
            for (int i = 0; i < 5; i++)
            {
                float progress = Mathf.Repeat(time * 0.46f + i * 0.38f, 1f);
                float x = i % 2 == 0 ? 0.09f + i * 0.037f : 0.86f + i * 0.012f;
                float y = Mathf.Lerp(0.64f, 0.18f, progress);
                frame.Dot(new(x, y), ArmorColor, Mathf.Sin(progress * Mathf.PI) * 0.52f, 2);
            }
            for (int i = 0; i < 16; i++)
            {
                float progress = Mathf.Repeat(time * (0.27f + i % 3 * 0.04f) + i * 0.31f, 1f);
                float x = 0.09f + Mathf.Repeat(i * 0.41f, 1f) * 0.81f;
                Vector2 flake = new(x + progress * 0.045f, Mathf.Lerp(0.92f, 0.14f, progress));
                float alpha = Mathf.Sin(progress * Mathf.PI) * (i % 3 == 0 ? 0.84f : 0.60f);
                if (i % 3 == 0)
                    frame.Spark(flake, GoldHighlight, ArmorColor, alpha);
                else
                    frame.Dot(flake, ArmorColor, alpha, i % 2 == 0 ? 2 : 1);
            }
        }

        private static void DrawEmbers(PixelFrame frame, float time)
        {
            const float spacing = 0.54f;
            for (int laneIndex = -3; laneIndex <= 3; laneIndex++)
            {
                float lane = laneIndex * 0.14f;
                float edge = Mathf.Abs(lane);
                float phase = Mathf.Repeat(time * 0.80f + (laneIndex + 3) * 0.19f, spacing);
                float size = laneIndex % 2 == 0 ? 1.13f : 0.92f;
                float alpha = laneIndex % 2 == 0 ? 0.9f : 0.74f;

                // Start before the entry edge and keep drawing until the tail clears the opposite edge.
                for (float distance = edge - 0.15f + phase; distance <= 1.42f - edge; distance += spacing)
                    DrawFireball(frame, FireStreamPosition(distance, lane), FireballTail, alpha, size);
            }
            for (int i = 0; i < 18; i++)
            {
                float progress = Mathf.Repeat(time * (0.42f + i % 4 * 0.062f) + i * 0.317f, 1f);
                float lane = (Mathf.Repeat(i * 0.618f, 1f) - 0.5f) * 1.08f;
                Vector2 ember = FireStreamPosition(Mathf.Lerp(-0.38f, 1.65f, progress), lane);
                float alpha = Mathf.Sin(progress * Mathf.PI) * (i % 4 == 0 ? 0.62f : 0.38f);
                frame.Dot(ember, i % 4 == 0 ? GoldHighlight : EmberColor, alpha);
                if (i % 4 == 0)
                    frame.Line(ember + FireballTail * 0.07f, ember, EmberColor, alpha * 0.63f);
            }
        }

        private static Vector2 FireStreamPosition(float distance, float lane) =>
            new(distance + lane, distance - lane);

        private static void DrawFireball(PixelFrame frame, Vector2 head, Vector2 tailDirection, float alpha, float size)
        {
            Vector2 tail = tailDirection * size;
            frame.Line(head + tail * 0.45f, head, FlameShadow, alpha * 0.63f);
            frame.Line(head + tail * 0.30f, head + tail * 0.11f, EmberColor, alpha * 0.58f);
            frame.Dot(head + tail * 0.21f, FlameShadow, alpha * 0.75f, 2);
            frame.Dot(head + tail * 0.14f, EmberColor, alpha * 0.79f, 3);
            frame.Dot(head + tail * 0.072f, EmberColor, alpha * 0.93f, 4);
            frame.Dot(head + new Vector2(-0.02f, -0.025f) * size, EmberColor, alpha, size > 0.9f ? 5 : 4);
            frame.Dot(head, FlameCore, alpha, 3);
            frame.Dot(head + new Vector2(0.014f, 0.01f), GoldHighlight, alpha, 2);
        }

        private sealed class PixelFrame
        {
            private const int Resolution = 44;
            private readonly Color32[] pixels = new Color32[Resolution * Resolution];
            private readonly int[] touched = new int[Resolution * Resolution];
            private int count;

            public void Clear()
            {
                for (int i = 0; i < count; i++) pixels[touched[i]] = default;
                count = 0;
            }

            public void Line(Vector2 from, Vector2 to, Color32 color, float alpha)
            {
                Vector2Int point = ToCell(from);
                Vector2Int end = ToCell(to);
                int dx = Mathf.Abs(end.x - point.x);
                int dy = -Mathf.Abs(end.y - point.y);
                int sx = point.x < end.x ? 1 : -1;
                int sy = point.y < end.y ? 1 : -1;
                int error = dx + dy;

                while (true)
                {
                    Plot(point.x, point.y, color, alpha);
                    if (point == end) return;
                    int doubledError = 2 * error;
                    if (doubledError >= dy) { error += dy; point.x += sx; }
                    if (doubledError <= dx) { error += dx; point.y += sy; }
                }
            }

            public void Dot(Vector2 position, Color32 color, float alpha, int width = 1)
            {
                Vector2Int point = ToCell(position);
                for (int y = 0; y < width; y++)
                for (int x = 0; x < width; x++)
                    Plot(point.x + x, point.y + y, color, alpha);
            }

            public void Spark(Vector2 position, Color32 core, Color32 edge, float alpha)
            {
                Vector2Int point = ToCell(position);
                Plot(point.x - 1, point.y, edge, alpha * 0.53f);
                Plot(point.x + 1, point.y, edge, alpha * 0.53f);
                Plot(point.x, point.y - 1, edge, alpha * 0.53f);
                Plot(point.x, point.y + 1, edge, alpha * 0.53f);
                Plot(point.x, point.y, core, alpha);
            }

            public void Snowflake(Vector2 position, Color32 core, Color32 edge, float alpha)
            {
                Vector2Int point = ToCell(position);
                Plot(point.x, point.y, core, alpha);
                for (int side = -1; side <= 1; side += 2)
                {
                    for (int distance = 1; distance <= 5; distance++)
                    {
                        Color32 color = distance < 5 ? core : edge;
                        Plot(point.x, point.y + side * distance, color, alpha);
                        int diagonalY = point.y + side * ((distance + 1) / 2);
                        Plot(point.x - distance, diagonalY, color, alpha);
                        Plot(point.x + distance, diagonalY, color, alpha);
                    }

                    Plot(point.x - 1, point.y + side * 3, edge, alpha);
                    Plot(point.x + 1, point.y + side * 3, edge, alpha);
                    Plot(point.x - 4, point.y + side, edge, alpha);
                    Plot(point.x + 4, point.y + side, edge, alpha);
                    Plot(point.x - 3, point.y + side * 3, edge, alpha);
                    Plot(point.x + 3, point.y + side * 3, edge, alpha);
                }
            }

            private static Vector2Int ToCell(Vector2 point) =>
                new(Mathf.FloorToInt(point.x * Resolution), Mathf.FloorToInt(point.y * Resolution));

            private void Plot(int x, int y, Color32 color, float alpha)
            {
                if ((uint)x >= Resolution || (uint)y >= Resolution) return;
                color.a = (byte)(Mathf.RoundToInt(Mathf.Clamp01(alpha) * 5f) * 51);
                if (color.a == 0) return;
                int index = y * Resolution + x;
                if (pixels[index].a == 0) touched[count++] = index;
                if (color.a >= pixels[index].a) pixels[index] = color;
            }

            public void Draw(MeshGenerationContext context, Vector2 size)
            {
                if (count == 0) return;
                MeshWriteData mesh = context.Allocate(count * 4, count * 6);
                Vector2 cell = size / Resolution;
                for (int i = 0; i < count; i++)
                {
                    int index = touched[i];
                    float left = (index % Resolution) * cell.x;
                    float top = (index / Resolution) * cell.y;
                    var vertex = new Vertex { tint = pixels[index] };
                    vertex.position = new Vector3(left, top, Vertex.nearZ);
                    mesh.SetNextVertex(vertex);
                    vertex.position.x += cell.x;
                    mesh.SetNextVertex(vertex);
                    vertex.position.y += cell.y;
                    mesh.SetNextVertex(vertex);
                    vertex.position.x = left;
                    mesh.SetNextVertex(vertex);

                    ushort first = (ushort)(i * 4);
                    mesh.SetNextIndex(first);
                    mesh.SetNextIndex((ushort)(first + 1));
                    mesh.SetNextIndex((ushort)(first + 2));
                    mesh.SetNextIndex(first);
                    mesh.SetNextIndex((ushort)(first + 2));
                    mesh.SetNextIndex((ushort)(first + 3));
                }
            }
        }
    }
}

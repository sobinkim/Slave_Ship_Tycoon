using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace SB.Scripts.Commander
{
    // All arrows share a single mesh for flames, trails and impact sparks.
    internal sealed class FireArrowRainVisual
    {
        private static readonly Color Red = new(0.94f, 0.16f, 0.035f);
        private static readonly Color Orange = new(1f, 0.43f, 0.055f);
        private static readonly Color Gold = new(1f, 0.76f, 0.18f);
        private static readonly Color WhiteHot = new(1f, 0.93f, 0.59f);
        private readonly FireArrowRainSkillData data;
        private readonly Vector3 startOffset;
        private readonly Vector3 across;
        private readonly Mesh mesh;
        private readonly List<Vector3> vertices = new();
        private readonly List<Color32> colors = new();
        private readonly List<Vector4> glowCoordinates = new();
        private readonly List<int> indices = new();
        internal Vector3 Upstream { get; }

        internal FireArrowRainVisual(Transform parent, FireArrowRainSkillData data)
        {
            this.data = data;
            float angle = data.FallAngleFromVertical * Mathf.Deg2Rad;
            startOffset = new Vector3(-Mathf.Tan(angle) * data.FallHeight, data.FallHeight, 0f);
            Upstream = startOffset.normalized;
            across = new Vector3(Upstream.y, -Upstream.x, 0f);
            var effects = new GameObject("Fire Arrow Flames, Trails and Sparks");
            effects.transform.SetParent(parent, false);
            mesh = new Mesh { name = "Fire Arrow Rain Effects", indexFormat = IndexFormat.UInt32 };
            mesh.MarkDynamic();
            effects.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = effects.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = data.EffectsMaterial;
            renderer.sortingLayerName = "Projectile";
            renderer.sortingOrder = 4199;
        }

        internal Vector3 ArrowTip(Vector3 landing, float age, float fallSeconds)
        {
            float progress = Mathf.Clamp01(age / fallSeconds);
            return landing + startOffset * (1f - progress * progress);
        }

        internal void BeginFrame()
        {
            vertices.Clear();
            colors.Clear();
            glowCoordinates.Clear();
            indices.Clear();
        }

        internal void Flush()
        {
            mesh.Clear(keepVertexLayout: true);
            mesh.SetVertices(vertices);
            mesh.SetColors(colors);
            mesh.SetUVs(0, glowCoordinates);
            mesh.SetTriangles(indices, 0);
        }

        internal void Dispose() => Object.Destroy(mesh);

        internal void DrawFlight(Vector3 landing, float age, float fallSeconds, float phase)
        {
            DrawTrail(landing, age, fallSeconds, phase);
            Vector3 tip = ArrowTip(landing, age, fallSeconds);
            float size = data.FlameSize;
            float flicker = age * 58f + phase;
            Glow(tip + Upstream * (size * 0.16f), size * 0.19f, size * 0.25f, WithAlpha(Red, 0.58f));
            for (int i = 0; i < 5; i++)
            {
                float flow = Mathf.Repeat(age * (7.2f + i * 0.32f) + phase * 0.11f + i * 0.2f, 1f);
                float envelope = Mathf.Sin(flow * Mathf.PI);
                float curl = Mathf.Sin(flicker * 0.59f - flow * 4.7f + i * 2.39f);
                Vector3 center = tip + across * (curl * size * (0.085f + flow * 0.13f))
                    + Upstream * (size * (0.06f + flow * 0.46f));
                Color color = Color.Lerp(Gold, Red, Mathf.Sqrt(flow));
                Glow(center, size * (0.13f - flow * 0.08f), size * (0.16f + flow * 0.16f),
                    WithAlpha(color, envelope * 0.9f));
            }
            Glow(tip + Upstream * (size * 0.095f), size * 0.088f,
                size * (0.118f + Mathf.Sin(flicker) * 0.025f), WithAlpha(WhiteHot, 0.86f));
        }

        internal void DrawTrail(Vector3 landing, float age, float fallSeconds, float phase)
        {
            float oldest = Mathf.Max(0f, age - data.TrailSeconds);
            float newest = Mathf.Min(age, fallSeconds);
            if (newest <= oldest) return;

            const int segments = 7;
            for (int i = 0; i < segments; i++)
            {
                float a = Mathf.Lerp(oldest, newest, i / (float)segments);
                float b = Mathf.Lerp(oldest, newest, (i + 1f) / segments);
                float alphaA = 1f - Mathf.Clamp01((age - a) / data.TrailSeconds);
                float alphaB = 1f - Mathf.Clamp01((age - b) / data.TrailSeconds);
                Vector3 from = TrailPoint(landing, a, age, fallSeconds, phase);
                Vector3 to = TrailPoint(landing, b, age, fallSeconds, phase);
                Stroke(from, to, 0.013f * alphaA, 0.013f * alphaB,
                    WithAlpha(Color.white, alphaA * 0.72f), WithAlpha(Color.white, alphaB * 0.72f));
            }
        }

        internal void DrawImpact(Vector3 landing, float progress, float phase, bool hit)
        {
            float fade = 1f - progress;
            int sparkCount = hit ? 9 : 4;
            float strength = hit ? 1f : 0.48f;
            float travel = 1f - Mathf.Pow(fade, 2.5f);
            float flash = Mathf.Pow(fade, 3.6f);
            Glow(landing, strength * (0.18f + travel * 0.31f), strength * (0.15f + travel * 0.13f),
                WithAlpha(Orange, flash * 0.92f));
            Glow(landing, strength * (0.10f + travel * 0.13f), strength * 0.095f,
                WithAlpha(WhiteHot, flash));

            for (int i = 0; i < 3; i++)
            {
                float curl = Mathf.Sin(phase + i * 2.39f + progress * 6f);
                Vector3 wisp = landing + new Vector3(curl * travel * 0.26f,
                    travel * (0.12f + i * 0.065f), 0f) * strength;
                Glow(wisp, strength * (0.07f + travel * 0.07f), strength * (0.09f + travel * 0.12f),
                    WithAlpha(Color.Lerp(Orange, Red, progress), fade * fade * 0.72f));
            }

            for (int i = 0; i < sparkCount; i++)
            {
                float angle = Mathf.Lerp(0.12f, Mathf.PI - 0.12f, i / (sparkCount - 1f));
                angle += Mathf.Sin(phase + i * 2.39f) * 0.22f;
                var direction = new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), 0f);
                float distance = (0.35f + Mathf.Abs(Mathf.Sin(phase + i * 1.86f)) * 0.8f) * strength;
                Vector3 spark = landing + direction * (0.055f + travel * distance)
                    + Vector3.down * (progress * progress * 0.42f);
                float emberSize = strength * (i % 3 == 0 ? 0.026f : 0.017f);
                Color emberColor = fade > 0.52f && i % 3 != 1 ? Gold : Red;
                Vector3 rise = Vector3.up * (emberSize * 0.8f);
                Color tint = WithAlpha(emberColor, Mathf.Clamp01(fade * 2.4f));
                Stroke(spark - rise, spark + rise, emberSize, emberSize, tint, tint);
            }
        }

        private Vector3 TrailPoint(Vector3 landing, float sample, float age, float fallSeconds, float phase)
        {
            float offset = Mathf.Sin(sample * 29f + phase) * Mathf.Min(age - sample, data.TrailSeconds) * 0.32f;
            return ArrowTip(landing, sample, fallSeconds) + across * offset + Upstream * (data.ArrowSize * 0.79f);
        }

        private void Glow(Vector3 center, float radiusX, float radiusY, Color color)
        {
            int start = vertices.Count;
            const float pixelPadding = 0.03f;
            for (int i = 0; i < 4; i++)
            {
                float x = (i % 2 == 0 ? -1f : 1f) * (radiusX + pixelPadding);
                float y = (i < 2 ? -1f : 1f) * (radiusY + pixelPadding);
                vertices.Add(center + new Vector3(x, y, 0f));
                colors.Add(color);
                glowCoordinates.Add(new Vector4(x, y, 1f / radiusX, 1f / radiusY));
            }
            AddQuad(start);
        }

        private void Stroke(Vector3 from, Vector3 to, float widthFrom, float widthTo, Color colorFrom, Color colorTo)
        {
            Vector3 direction = to - from;
            Vector3 normal = new Vector3(-direction.y, direction.x, 0f).normalized;
            int start = vertices.Count;
            vertices.Add(from + normal * widthFrom);
            vertices.Add(from - normal * widthFrom);
            vertices.Add(to + normal * widthTo);
            vertices.Add(to - normal * widthTo);
            colors.Add(colorFrom);
            colors.Add(colorFrom);
            colors.Add(colorTo);
            colors.Add(colorTo);
            for (int i = 0; i < 4; i++)
                glowCoordinates.Add(Vector4.zero);
            AddQuad(start);
        }

        private void AddQuad(int start)
        {
            indices.Add(start);
            indices.Add(start + 2);
            indices.Add(start + 1);
            indices.Add(start + 2);
            indices.Add(start + 3);
            indices.Add(start + 1);
        }

        private static Color WithAlpha(Color color, float alpha)
        {
            color.a = alpha;
            return color;
        }
    }
}

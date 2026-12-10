using System.Collections.Generic;
using UnityEngine;

namespace SB.Scripts.Projectiles
{
    internal sealed class ViolinMusicPixels : System.IDisposable
    {
        private const float Cell = .023f;
        private const float FirstTear = .175f;
        private const float SecondTear = .28f;
        private static readonly Color Amber = new(.84f, .37f, .08f);
        private static readonly Color Gold = new(1f, .69f, .20f);
        private static readonly Color Light = new(1f, .91f, .56f);

        private readonly List<Vector3> vertices = new(2048);
        private readonly List<Color32> colors = new(2048);
        private readonly List<int> indices = new(3072);
        private readonly Dictionary<Vector2Int, (Color Tint, float Alpha, int Priority)> staffPixels = new(768);
        private readonly GameObject root;
        private readonly Mesh mesh;
        private Matrix4x4 worldToLocal;

        internal ViolinMusicPixels(Transform parent, Material material, int sortingOrder = 13)
        {
            root = new GameObject("Violin pixel energy");
            root.transform.SetParent(parent, false);
            root.layer = parent.gameObject.layer;
            mesh = new Mesh { name = "Violin pixel energy" };
            mesh.MarkDynamic();
            root.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = root.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.sortingLayerName = "Projectile";
            renderer.sortingOrder = sortingOrder;
        }

        internal void Begin()
        {
            worldToLocal = root.transform.worldToLocalMatrix;
            vertices.Clear();
            colors.Clear();
            indices.Clear();
        }

        internal void End()
        {
            mesh.Clear(false);
            if (vertices.Count == 0) return;
            mesh.SetVertices(vertices);
            mesh.SetColors(colors);
            mesh.SetTriangles(indices, 0);
        }

        internal bool HasVisiblePixels => mesh.vertexCount > 0;

        internal Mesh DetachForFade(Transform parent)
        {
            root.transform.SetParent(parent, true);
            return mesh;
        }

        internal void Clear() => mesh.Clear(false);

        internal void ClassicNoteGlow(Vector3 center, float time, float size, float intensity, float burst)
        {
            float radius = size * Mathf.Lerp(.6f, 1.85f, burst);
            float fade = intensity * (1f - burst);
            for (int i = 0; i < 16; i++)
            {
                float angle = i * Mathf.PI / 8f + time * 1.9f;
                float reach = radius * (.73f + i % 4 * .09f);
                Vector3 direction = new(Mathf.Cos(angle), Mathf.Sin(angle) * .72f);
                Vector3 point = center + direction * reach;
                Pixel(point, i % 4 == 0 ? 2 : 1, i % 4 == 0 ? Light : Gold, fade);
                Pixel(point - direction * .045f, 1, Amber, fade * .48f);
            }
            if (burst > 0f)
                Spark(center, 4, fade * (1f - burst));
        }

        internal void Crescendo(Vector3 strings, Vector3 center, float time, float scoreProgress, float beat, float scale)
        {
            staffPixels.Clear();
            for (int line = 0; line < 5; line++)
            {
                float build = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(line * .047f, .25f + line * .058f, scoreProgress));
                if (build <= 0f) continue;
                int last = Mathf.RoundToInt(72 * build);
                for (int j = 0; j <= last; j++)
                {
                    float u = j / 72f;
                    Vector3 point = StaffPoint(center, line, u, time, scale);
                    float edge = Mathf.Lerp(.42f, 1f, Mathf.Sin(u * Mathf.PI));
                    float accent = Mathf.Exp(-32f * Mathf.Abs(u - build)) * (1f - Mathf.InverseLerp(.94f, 1f, build));
                    float beatFront = Mathf.Repeat(time * .66f - line * .055f, 1.25f);
                    float shimmer = Mathf.Exp(-27f * Mathf.Abs(u - beatFront)) * beat;
                    float power = edge * (.51f + .17f * beat) + accent * .29f + shimmer * .37f;
                    var cell = Vector2Int.RoundToInt((Vector2)point / Cell);
                    StaffPixel(cell + Vector2Int.up, Gold, power * .35f, 0);
                    StaffPixel(cell + Vector2Int.down, Amber, power * .53f, 0);
                    float flare = Mathf.Max(accent, shimmer);
                    StaffPixel(cell, Color.Lerp(Gold, Light, .86f * flare), power, 1);
                    if (accent > .68f && j == last)
                        Spark(point, 2, accent * .67f);
                }
            }
            foreach (var pixel in staffPixels)
                Pixel(new Vector3(pixel.Key.x * Cell, pixel.Key.y * Cell, center.z),
                    1, pixel.Value.Tint, pixel.Value.Alpha);

            // Short pulses travel from the bow to the foot of the score.
            Vector3 foot = StaffPoint(center, 0, .09f, time, scale);
            for (int i = 0; i < 3; i++)
            {
                float travel = Mathf.Repeat(time * 1.45f - i * .33f, 1f);
                float power = Mathf.Sin(travel * Mathf.PI) * Mathf.InverseLerp(.02f, .30f, scoreProgress);
                for (int j = 0; j < 9; j++)
                {
                    float t = Mathf.Max(0f, travel - j * .028f);
                    Vector3 point = Vector3.Lerp(strings, foot, t);
                    point.x += Mathf.Sin(t * Mathf.PI) * Mathf.Lerp(.28f, .08f, i * .5f);
                    Pixel(point, j == 0 ? 2 : 1, j == 0 ? Light : Gold, power * (1f - j / 9f) * .62f);
                }
            }

        }

        internal void DrawStaffBackdrop(Vector3 center, float growth, float time, float progress, float beat, float scale)
        {
            float reveal = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.05f, .43f, progress));
            for (int i = 0; i < 24; i++)
            {
                float u = .04f + i / 25f;
                if (u > reveal) break;
                float shimmer = .5f + .5f * Mathf.Sin(time * 6f - u * 12f);
                float power = reveal * Mathf.Sin(u * Mathf.PI) * (.14f + shimmer * .27f) * (.6f + growth * .25f + beat * .15f);
                Vector3 point = StaffPoint(center, 2f, u, time, scale);
                Pixel(point + Vector3.up * ((i % 3 - 1) * .054f), 3, Amber, power * .55f);
                if (i % 4 == 0)
                {
                    Pixel(point + Vector3.up * .175f, 1, Gold, power);
                    Pixel(point + Vector3.down * .168f, 1, Light, power * .78f);
                }
            }
            float appear = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.16f, .38f, progress));
            if (appear <= 0f) return;
            float pulse = .5f + .5f * Mathf.Sin(time * (5.5f + growth * 2.6f));
            Vector3 cloud = StaffPoint(center, 2f, .51f, time, scale);
            float radiusX = Mathf.Lerp(.17f, .74f, growth) * (.90f + pulse * .10f) * scale;
            float radiusY = Mathf.Lerp(.077f, .30f, growth) * (.88f + pulse * .12f) * scale;
            float strength = appear * Mathf.Lerp(.16f, .68f, growth) * (.55f + pulse * .45f);
            for (int y = -Mathf.CeilToInt(radiusY / Cell); y * Cell <= radiusY; y++)
            {
                float v = y * Cell / radiusY;
                for (int x = -Mathf.CeilToInt(radiusX / Cell); x * Cell <= radiusX; x++)
                {
                    float u = x * Cell / radiusX;
                    float lobes = Mathf.Sin(u * 11f + time * 2f) * .14f +
                        Mathf.Sin(u * 18f - v * 3f - time * 1.5f) * .07f;
                    float density = Mathf.Clamp01(1f - u * u - v * v + lobes);
                    if (density <= .05f) continue;
                    Vector3 point = cloud + new Vector3(x * Cell, y * Cell + Mathf.Sin(u * 3.4f - time * 1.6f) * radiusY * .22f);
                    Pixel(point, 1, Color.Lerp(Amber, Gold, density), density * density * strength);
                }
            }
        }

        private void StaffPixel(Vector2Int cell, Color tint, float alpha, int priority)
        {
            if (staffPixels.TryGetValue(cell, out var previous) &&
                (previous.Priority > priority || previous.Priority == priority && previous.Alpha >= alpha)) return;
            staffPixels[cell] = (tint, alpha, priority);
        }

        internal void NoteWake(Vector3 head, Vector3 motion, float noteWidth, float strength)
        {
            if (motion.sqrMagnitude < .000001f) return;
            Vector3 direction = motion.normalized;
            float length = Mathf.Min(noteWidth * 1.28f, motion.magnitude * 2.4f);
            for (int i = 0; i < 5; i++)
            {
                float step = i / 4f;
                float width = noteWidth * Mathf.Lerp(.34f, .11f, step);
                Pixel(head - direction * (noteWidth * .24f + step * length), width,
                    Color.Lerp(Light, Gold, step), strength * Mathf.Lerp(.39f, .05f, step));
            }
        }

        internal void DrawNoteTrail(Vector3 top, Vector3 bottom, float width, float strength)
        {
            if (strength <= .02f || width <= .001f) return;
            float length = Mathf.Min(top.y - bottom.y, width * 1.65f);
            if (length <= .002f) return;
            Color glow = Light;
            glow.a = strength * .2415f;
            Color transparent = glow;
            transparent.a = 0f;
            Vector3 tip = top - Vector3.up * length;
            AddQuad(tip - Vector3.right * (width * .066f), top - Vector3.right * (width * .24f),
                top + Vector3.right * (width * .24f), tip + Vector3.right * (width * .066f), glow, transparent);
        }

        internal void NoteLanded(Vector3 center, float pitch, float u, float time, float age, float scale)
        {
            float strength = 1f - Mathf.InverseLerp(0f, .23f, age);
            if (strength <= 0f) return;
            Vector3 hit = StaffPoint(center, pitch, u, time, scale);
            Spark(hit, 3, strength);
            Pixel(hit, .058f, Light, strength * .77f);
            float travel = age * .95f;
            for (int direction = -1; direction <= 1; direction += 2)
                for (int i = 0; i < 6; i++)
                {
                    float sample = u + direction * Mathf.Max(0f, travel - i * .018f);
                    if (sample < 0f || sample > 1f) continue;
                    Vector3 point = StaffPoint(center, Mathf.Round(pitch), sample, time, scale);
                    Pixel(point, i == 0 ? 2 : 1, i == 0 ? Light : Gold, strength * (1f - i / 7f));
                }
        }

        internal static Vector3 StaffPoint(Vector3 center, float line, float u, float time, float scale = 1f)
        {
            float angle = u * Mathf.PI * 2.35f - time * 3.5f;
            float wave = Mathf.Sin(angle) * .105f + Mathf.Sin(angle * 2f + .5f) * .022f;
            return center + new Vector3((u - .5f) * 1.22f,
                -.095f + (u - .5f) * .15f + wave + (line - 2f) * .071f) * scale;
        }

        internal void SendStaff(Vector3 score, Vector3 target, float time, float arc, float chargeTime, float intensity)
        {
            float fade = intensity * (1f - Mathf.InverseLerp(.80f, 1f, time));
            float firstGap = TearKick(time, FirstTear) * .047f + Mathf.InverseLerp(FirstTear, FirstTear + .027f, time) * .027f;
            float secondGap = TearKick(time, SecondTear) * .044f + Mathf.InverseLerp(SecondTear, SecondTear + .024f, time) * .029f;
            float release = 1f - Mathf.InverseLerp(.14f, .43f, time);
            staffPixels.Clear();
            for (int line = 0; line < 5; line++)
            {
                for (int i = 0; i <= 84; i++)
                {
                    float u = i / 84f;
                    float jagged = (line - 2f) * .010f + (line % 2 == 0 ? -.013f : .014f);
                    if (Mathf.Abs(u - (.34f + jagged)) < firstGap ||
                        Mathf.Abs(u - (.68f - jagged)) < secondGap) continue;
                    Vector3 point = TravellingStaffPoint(score, target, line, u, time, arc, chargeTime);
                    float accent = Mathf.Exp(-19f * Mathf.Abs(u - Mathf.Repeat(time * 2.1f - line * .048f, 1f)));
                    float taper = Mathf.Lerp(.14f, 1f, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0f, .34f, u)));
                    float edgeHeat = Mathf.Max(
                        Mathf.Exp(-38f * Mathf.Abs(Mathf.Abs(u - (.34f + jagged)) - firstGap)) * TearKick(time, FirstTear),
                        Mathf.Exp(-38f * Mathf.Abs(Mathf.Abs(u - (.68f - jagged)) - secondGap)) * TearKick(time, SecondTear));
                    float power = fade * Mathf.Lerp(taper, .91f, release);
                    var cell = Vector2Int.RoundToInt((Vector2)point / Cell);
                    StaffPixel(cell + Vector2Int.down, Amber, power * .32f, 0);
                    StaffPixel(cell, Color.Lerp(Gold, Light, .35f + Mathf.Max(accent, edgeHeat) * .65f),
                        power * (.52f + accent * .38f + edgeHeat * .42f), 1);
                    if (i % 21 == 17 && line == (i / 21) % 5)
                        Spark(point + Vector3.up * .038f, 2, power * accent);
                }
            }

            foreach (var pixel in staffPixels)
                Pixel(new Vector3(pixel.Key.x * Cell, pixel.Key.y * Cell, score.z),
                    1, pixel.Value.Tint, pixel.Value.Alpha);
            DrawTearSplinters(score, target, time, arc, chargeTime, .34f, FirstTear, intensity);
            DrawTearSplinters(score, target, time, arc, chargeTime, .68f, SecondTear, intensity);
        }

        private static float TearKick(float time, float tearTime) =>
            Mathf.InverseLerp(tearTime, tearTime + .028f, time) *
            (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(tearTime + .028f, tearTime + .19f, time)));

        private void DrawTearSplinters(Vector3 score, Vector3 target, float time, float arc, float chargeTime,
            float tearU, float tearTime, float intensity)
        {
            float age = time - tearTime;
            float anticipation = Mathf.InverseLerp(-.068f, 0f, age);
            if (age <= -.068f || age >= .24f) return;
            float scatter = 1f - Mathf.Pow(1f - Mathf.Clamp01(age / .24f), 2f);
            float alpha = anticipation * intensity * (1f - Mathf.InverseLerp(.035f, .24f, age));
            float flash = anticipation * (1f - Mathf.InverseLerp(0f, .072f, age)) * intensity;
            for (int line = 0; line < 5; line++)
            {
                float stagger = (line - 2f) * .010f + (line % 2 == 0 ? -.013f : .014f);
                float seamU = tearU + (tearU < .5f ? stagger : -stagger);
                Vector3 seam = TravellingStaffPoint(score, target, line, seamU, Mathf.Min(time, tearTime), arc, chargeTime);
                Vector3 flashBase = seam - Vector3.up * (.046f + line * .004f);
                for (int step = 0; step < 5; step++)
                    Pixel(flashBase + new Vector3((step - 2f) * .009f, step * .023f), step == 2 ? 2 : 1,
                        step == 2 ? Light : Gold, flash * (line == 2 ? 1f : .76f));
                if (age < 0f) continue;
                for (int side = -1; side <= 1; side += 2)
                {
                    Vector3 offset = new Vector3(side * (.13f + line * .044f), (line - 2f) * .089f + side * .065f);
                    Vector3 shard = seam + offset * scatter + Vector3.right * (.18f * scatter);
                    Pixel(shard, line % 2 == 0 ? 2 : 1, line % 2 == 0 ? Light : Gold, alpha);
                    Pixel(shard - offset.normalized * .044f, 1, Amber, alpha * .52f);
                }
            }
        }

        internal static Vector3 TravellingStaffPoint(Vector3 score, Vector3 target, float line, float u,
            float time, float arc, float chargeTime)
        {
            float squeeze = .14f * Mathf.Sin(Mathf.PI * Mathf.InverseLerp(0f, .078f, time));
            float opening = Mathf.InverseLerp(.058f, .135f, time);
            float swell = opening * (2f - opening) *
                (1f - .46f * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.16f, .48f, time)));
            Vector3 basePoint = StaffPoint(score, line, u, chargeTime) - score;
            Vector3 origin = score + Vector3.Scale(basePoint,
                new Vector3(1f - squeeze + swell * .47f, 1f - squeeze + swell * .86f, 1f));
            Vector3 launch = StaffPoint(score, 2f, .39f, chargeTime);
            int piece = u < .34f ? 0 : u < .68f ? 1 : 2;
            float pieceScale = 1f + .44f * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.23f, .46f, time)) *
                (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.78f, 1f, time)));
            float pieceCenter = .17f + piece * .335f;
            float fragmentU = pieceCenter + (u - pieceCenter) * pieceScale;
            float travel = Mathf.InverseLerp(.12f, 1f, time);
            float headTravel = travel * (2f - travel);
            float tailTravel = Mathf.Max(0f, headTravel - Mathf.Lerp(.81f, .24f, time * time));
            float position = Mathf.LerpUnclamped(tailTravel, headTravel, fragmentU);
            Vector3 curve = Vector3.Lerp(launch, target, position);
            curve.y += Mathf.Sin(position * Mathf.PI) * arc;
            curve.y += (line - 2f) * Mathf.Lerp(.053f, .018f, position) * pieceScale *
                (1f - Mathf.InverseLerp(.88f, 1f, time));
            float peel = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.13f + (1f - u) * .14f, .51f, time));
            float spread = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.13f, .38f, time)) *
                (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.55f, .94f, time)));
            curve += new Vector3((piece - 1f) * .13f,
                (piece == 1 ? -.085f : .035f) + Mathf.Sin(time * 10f + u * 5f) * .095f) * spread;
            origin += Vector3.right * ((piece - 1f) * .063f * spread);
            float kick = TearKick(time, piece == 0 ? FirstTear : SecondTear);
            Vector3 jerk = new((piece - 1f) * .24f, (piece == 1 ? -.17f : .115f) + (u - pieceCenter) * .48f);
            return Vector3.Lerp(origin, curve, peel) + jerk * kick;
        }

        private void Spark(Vector3 point, int length, float alpha)
        {
            Pixel(point, 2, Light, alpha);
            for (int i = 1; i <= length; i++)
            {
                float falloff = alpha * (1f - i / (length + 1f));
                Pixel(point + Vector3.up * (i * Cell), 1, Gold, falloff);
                Pixel(point + Vector3.down * (i * Cell), 1, Gold, falloff);
                if (i == length) continue;
                Pixel(point + Vector3.right * (i * Cell), 1, Gold, falloff);
                Pixel(point + Vector3.left * (i * Cell), 1, Gold, falloff);
            }
        }

        private void Pixel(Vector3 point, int size, Color tint, float opacity) =>
            Pixel(point, size * Cell, tint, opacity);

        private void Pixel(Vector3 point, float width, Color tint, float opacity)
        {
            if (opacity <= .015f) return;
            point.x = Mathf.Round(point.x / Cell) * Cell;
            point.y = Mathf.Round(point.y / Cell) * Cell;
            float half = width * .5f;
            tint.a = Mathf.Clamp01(opacity);
            AddQuad(point + new Vector3(-half, -half), point + new Vector3(-half, half),
                point + new Vector3(half, half), point + new Vector3(half, -half), tint);
        }

        private void AddQuad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Color tint, Color? endTint = null)
        {
            int index = vertices.Count;
            vertices.Add(worldToLocal.MultiplyPoint3x4(a));
            vertices.Add(worldToLocal.MultiplyPoint3x4(b));
            vertices.Add(worldToLocal.MultiplyPoint3x4(c));
            vertices.Add(worldToLocal.MultiplyPoint3x4(d));
            colors.Add(endTint ?? tint);
            colors.Add(tint);
            colors.Add(tint);
            colors.Add(endTint ?? tint);
            indices.Add(index);
            indices.Add(index + 1);
            indices.Add(index + 2);
            indices.Add(index);
            indices.Add(index + 2);
            indices.Add(index + 3);
        }

        public void Dispose()
        {
            Object.Destroy(root);
            Object.Destroy(mesh);
        }
    }
}

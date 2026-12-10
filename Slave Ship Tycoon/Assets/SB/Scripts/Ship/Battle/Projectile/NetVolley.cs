using System.Collections.Generic;
using SB.Core;
using SB.Core.EventBus;
using SB.Scripts.AttackCompo;
using SB.Scripts.Commander;
using SB.Scripts.Fleet;
using UnityEngine;

namespace SB.Scripts.Projectiles
{
    public sealed class NetVolley : MonoBehaviour, IPoolable
    {
        [SerializeField] private MeshFilter meshFilter;
        [SerializeField, Min(0.1f)] private float flightSeconds = .60f;
        [SerializeField, Min(0f)] private float arcHeight = .56f;
        [SerializeField, Min(0.01f)] private float sinkSeconds = .46f;
        [SerializeField, Min(0.01f)] private float pixelSize = 0.026f;

        private const float ContactSeconds = .38f;
        private const float SingleLaunchCueSeconds = .28f;
        private const float PreviewPower = .72f;
        internal const float PreviewStartProgress = .948f;
        private static readonly Color32 Edge = new(26, 151, 152, 255);
        private static readonly Color32 Filament = new(78, 229, 186, 255);
        private static readonly Color32 FarTether = new(85, 180, 155, 255);
        private static readonly Color32 Core = new(216, 255, 219, 255);
        private readonly Dictionary<Vector2Int, Color32> pixels = new(512);
        private readonly Dictionary<Vector2Int, Color32> edgePixels = new(256);
        private readonly List<Vector3> vertices = new(1024);
        private readonly List<Color32> colors = new(1024);
        private readonly List<int> triangles = new(1536);
        private readonly List<ImpactTarget> victims = new();
        private Mesh mesh;

        private Vector3 originA, originB, center;
        private Vector3 flightStart;
        private Vector3 flightEnd;
        private Vector2 halfSize;
        private float waterTop;
        private float travel, age, rootSeconds, damage;
        private Ship source;
        private int sourceGeneration;
        private bool singleShot;
        private Enemy singleTarget;
        private int singleTargetGeneration;
        private bool singleMiss;
        private Vector2 singleLaunchDirection;
        private bool CanHitSingle => singleTarget != null && singleTarget.SpawnGeneration == singleTargetGeneration &&
            CanHit(selector, singleTarget);
        private TargetSelector selector;
        private AttackImpactType impactType;
        private bool resolvingImpact;
        private bool battleEndedDuringImpact;
        private enum Phase { Preparing, Flying, Landed }
        private Phase phase;

        private readonly struct ImpactTarget
        {
            internal readonly Ship Ship;
            internal readonly int Generation;
            internal readonly Vector3 Point;

            internal ImpactTarget(Ship ship, Vector3 point)
            {
                Ship = ship;
                Generation = ship.SpawnGeneration;
                Point = point;
            }
        }

        private void OnEnable() => Bus<StageBattleEndedEvent>.OnEvent += OnBattleEnded;
        private void OnDisable() => Bus<StageBattleEndedEvent>.OnEvent -= OnBattleEnded;
        private void OnDestroy() { if (mesh != null) Destroy(mesh); }
        private void OnBattleEnded(StageBattleEndedEvent evt)
        {
            // Finish the landing and release on the last hit of a cleared wave.
            if (evt.IsClear && phase == Phase.Landed) return;
            if (resolvingImpact) battleEndedDuringImpact = true;
            else Release();
        }

        public void OnSpawnedFromPool()
        {
            phase = Phase.Preparing;
            singleShot = singleMiss = false;
            singleTarget = null;
            age = 0f;
            resolvingImpact = battleEndedDuringImpact = false;
            if (mesh == null)
            {
                mesh = new Mesh { name = "Net volley energy" };
                mesh.MarkDynamic();
                meshFilter.sharedMesh = mesh;
            }
            mesh.Clear();
        }

        public void OnDespawnedToPool()
        {
            source = null;
            selector = null;
            singleTarget = null;
            victims.Clear();
        }

        public void Release()
        {
            if (!gameObject.activeSelf) return;
            if (PoolingManager.Instance != null) PoolingManager.Instance.Release(this);
            else Destroy(gameObject);
        }

        public void ShowConnection(Vector3 a, Vector3 b, float progress,
            Vector2? aim, Vector2 size, float surfaceTop,
            (Vector3 Left, Vector3 Right) firstFork, (Vector3 Left, Vector3 Right) secondFork)
        {
            if (phase != Phase.Preparing || mesh == null) return;

            BeginPixels();
            float tension = SmoothRange(.62f, 1f, progress);
            float beat = progress * 11f;
            float power = Mathf.Lerp(.28f, .90f, SmoothRange(.02f, .82f, progress));
            float reachA = SmoothRange(.05f, .36f, progress);
            float reachB = SmoothRange(.13f, .44f, progress);
            DrawTether(a, b, 1f, tension, beat, reachA, power);
            DrawTether(b, a, -1f, tension, beat, reachB, power * .83f);

            DrawEmitter(a, power, progress);
            DrawEmitter(b, power, progress);
            DrawShuttle(a, b, 1f, tension, beat, SmoothRange(.32f, .67f, progress), power);
            DrawShuttle(b, a, -1f, tension, beat, SmoothRange(.42f, .75f, progress), power);

            DrawWeave(a, b, tension, beat, SmoothRange(.43f, .88f, progress), power);
            float gather = SmoothRange(.78f, 1f, progress);
            if (gather > 0f)
            {
                Vector3 focus = ChargeFocus(a, b, tension);
                float round = SmoothRange(.90f, 1f, progress);
                DrawNetKnot(focus, beat, Mathf.Lerp(.13f, .095f, round), gather * (1f - round), 1.18f);
                DrawOrb(focus, Mathf.Lerp(.075f, .18f, round), beat, round);
            }

            float spark = SmoothRange(.10f, .39f, progress);
            DrawChargeZigzag(firstFork.Left, firstFork.Right, beat, spark, 1f);
            DrawChargeZigzag(secondFork.Left, secondFork.Right, beat + 1.1f, spark, -1f);

            if (aim is Vector2 target)
                DrawLandingFootprint(new Vector3(target.x, target.y, a.z), size * .5f, surfaceTop,
                    PreviewPower * SmoothRange(PreviewStartProgress, .993f, progress));
            CommitPixels();
        }

        internal void ShowSingleCharge(Vector3 origin, Enemy target, float progress,
            (Vector3 Left, Vector3 Right) fork)
        {
            if (phase != Phase.Preparing || mesh == null) return;

            BeginPixels();
            Vector3 forward = SingleAimDirection(origin, GetTargetPoint(target));
            Vector3 across = Vector2.Perpendicular((Vector2)forward);
            Vector3 focus = origin + forward * SingleChargeReach(progress);
            float open = SmoothRange(.06f, .47f, progress);
            float fold = SmoothRange(.67f, 1f, progress);
            float power = Mathf.Lerp(.35f, .94f, open);
            Vector3 left = origin + across * .065f;
            Vector3 right = origin - across * .065f;
            Vector3 leftTip = Vector3.Lerp(left, focus, open);
            Vector3 rightTip = Vector3.Lerp(right, focus, SmoothRange(.13f, .52f, progress));
            float bend = open * Mathf.Lerp(.14f, .03f, fold);
            float beat = progress * 7f;
            DrawArc(left, leftTip, bend, beat, power * (1f - fold * .65f));
            DrawArc(right, rightTip, -bend, beat + 1.3f, power * (1f - fold * .65f));
            DrawEmitter(origin, power, progress);

            float weave = SmoothRange(.39f, .72f, progress) * (1f - fold);
            Vector3 leftNormal = Vector3.Cross(Vector3.forward, leftTip - left).normalized;
            Vector3 rightNormal = Vector3.Cross(Vector3.forward, rightTip - right).normalized;
            for (int i = 0; i < 2; i++)
            {
                float t = .14f + i * .27f;
                Vector3 a = ArcPoint(left, leftTip, leftNormal, t, bend, beat);
                Vector3 b = ArcPoint(right, rightTip, rightNormal, t + .26f, -bend, beat + 1.3f);
                Vector3 c = ArcPoint(right, rightTip, rightNormal, t, -bend, beat + 1.3f);
                Vector3 d = ArcPoint(left, leftTip, leftNormal, t + .26f, bend, beat);
                DrawLine(a, Vector3.Lerp(a, b, weave), Filament, power * weave, true);
                DrawLine(c, Vector3.Lerp(c, d, weave), Filament, power * weave, true);
            }

            float gather = SmoothRange(.60f, .91f, progress);
            DrawChargeZigzag(fork.Left, fork.Right, beat, SmoothRange(.10f, .39f, progress), 1f);
            DrawNetKnot(focus, beat, .075f, gather * (1f - fold), 1.05f);
            DrawOrb(focus, Mathf.Lerp(.065f, .145f, fold), 2f, fold, .22f * fold);
            CommitPixels();
        }

        private void DrawChargeZigzag(Vector3 origin, Vector3 focus, float beat, float power, float side)
        {
            Vector3 delta = focus - origin;
            float length = delta.magnitude;
            if (power <= 0f || length < pixelSize * 2f) return;

            Vector3 across = Vector3.Cross(Vector3.forward, delta) / length;
            int bends = Mathf.Clamp(Mathf.RoundToInt(length / .13f), 2, 7);
            float width = Mathf.Min(length * .20f, .085f);
            Vector3 previous = origin;
            for (int i = 1; i <= bends; i++)
            {
                float t = i / (bends + 1f);
                float stagger = Mathf.Sin(beat * 2f - i * 1.4f);
                float direction = i % 2 == 0 ? side : -side;
                Vector3 point = origin + delta * (t + stagger * .02f) +
                    across * (width * direction * (.72f + stagger * .23f));
                DrawLine(previous, point, i % 3 == 1 ? Core : Filament, power, true);
                previous = point;
            }
            DrawLine(previous, focus, Core, power, true);
        }

        private static float SingleChargeReach(float progress) =>
            Mathf.Lerp(.12f, .34f, SmoothRange(.12f, .90f, progress));

        private static Vector2 SingleAimDirection(Vector3 origin, Vector3 target)
        {
            Vector2 delta = target - origin;
            return delta.sqrMagnitude > .0001f ? delta.normalized : Vector2.right;
        }

        private void DrawWeave(Vector3 a, Vector3 b, float tension, float beat, float weave, float power,
            float scale = 1f)
        {
            if (weave <= 0f) return;

            const int cells = 4;
            for (int i = 0; i < cells; i++)
            {
                float near = .06f + i * .204f;
                float far = near + .26f;
                float delay = Mathf.Min(i, cells - 1 - i) * .28f;
                float thread = SmoothRange(delay, delay + .63f, weave);
                if (thread <= 0f) continue;

                Vector3 outerNear = TetherPoint(a, b, 1f, tension, beat, near, scale);
                Vector3 outerFar = TetherPoint(a, b, 1f, tension, beat, far, scale);
                Vector3 innerNear = TetherPoint(b, a, -1f, tension, beat, 1f - near, scale);
                Vector3 innerFar = TetherPoint(b, a, -1f, tension, beat, 1f - far, scale);
                float glint = .5f + .5f * Mathf.Sin(beat - i * 1.55f);
                DrawLine(outerNear, Vector3.Lerp(outerNear, innerFar, thread), Filament, power * (.53f + glint * .24f), true);
                DrawLine(innerNear, Vector3.Lerp(innerNear, outerFar, thread), FarTether, power * (.57f + glint * .16f), true);
            }
        }

        private void DrawTether(Vector3 from, Vector3 to, float side, float tension, float beat, float reach, float power, float scale = 1f)
        {
            if (reach <= 0f) return;

            const int steps = 20;
            Vector3 previous = TetherPoint(from, to, side, tension, beat, 0f, scale);
            for (int i = 1; i <= steps; i++)
            {
                Vector3 next = TetherPoint(from, to, side, tension, beat, reach * i / steps, scale);
                DrawLine(previous, next, side > 0f ? Filament : FarTether, power, true);
                previous = next;
            }
            DrawNode(previous, power * (1f - SmoothRange(.90f, 1f, reach)), false);
        }

        private void DrawShuttle(Vector3 from, Vector3 to, float side, float tension, float beat, float progress, float power)
        {
            float strength = Mathf.Sin(Mathf.PI * progress) * power;
            if (strength <= 0f) return;

            float along = Mathf.Lerp(.06f, .94f, progress);
            Vector3 head = TetherPoint(from, to, side, tension, beat, along);
            Vector3 tail = TetherPoint(from, to, side, tension, beat, Mathf.Max(0f, along - .11f));
            DrawLine(tail, head, Core, strength, true);
            DrawNode(head, strength, true);
        }

        private static Vector3 TetherPoint(Vector3 from, Vector3 to, float side, float tension, float beat, float t, float scale = 1f)
        {
            float envelope = Mathf.Sin(t * Mathf.PI);
            float wave = Mathf.Sin(t * 10f - beat + side) * .058f * (1f - tension);
            float bow = Mathf.Lerp(.34f, .55f, tension) + side * Mathf.Lerp(.26f, .24f, tension);
            return Vector3.LerpUnclamped(from, to, t) +
                new Vector3(side * .043f + (bow + wave) * envelope, envelope * tension * .12f) * scale;
        }

        private void DrawEmitter(Vector3 point, float power, float progress)
        {
            float radius = pixelSize * Mathf.Lerp(3.2f, 1.8f, progress);
            Vector3 left = point + Vector3.left * radius;
            Vector3 right = point + Vector3.right * radius;
            Vector3 top = point + Vector3.up * radius;
            Vector3 bottom = point + Vector3.down * radius;
            DrawLine(left, top, Filament, power * .69f);
            DrawLine(top, right, Core, power * .84f);
            DrawLine(left, bottom, Edge, power * .66f);
            DrawLine(bottom, right, Filament, power * .69f);
            DrawNode(point, power, true);
        }

        private static Vector3 ChargeFocus(Vector3 a, Vector3 b, float tension) =>
            (a + b) * .5f + new Vector3(Mathf.Lerp(.34f, .55f, tension), tension * .12f);

        private static float SmoothRange(float from, float to, float value) =>
            Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(from, to, value));

        public void Launch(Vector3 a, Vector3 b, Vector3 destination, Vector2 size,
            float hold, float amount, float speed, Ship firingShip, TargetSelector targetSelector,
            AttackImpactType impact, float surfaceTop)
        {
            originA = a;
            originB = b;
            center = destination;
            halfSize = size * 0.5f;
            waterTop = surfaceTop;
            flightStart = ChargeFocus(a, b, 1f);
            flightEnd = center;
            BeginFlight(hold, amount, speed, firingShip, targetSelector, impact, flightSeconds);
        }

        internal void LaunchSingle(Vector3 origin, Enemy target, float hold, float amount, float speed,
            Ship firingShip, TargetSelector targetSelector, AttackImpactType impact)
        {
            singleShot = true;
            singleTarget = target;
            singleTargetGeneration = target.SpawnGeneration;
            originA = originB = origin;
            flightEnd = GetTargetPoint(target);

            var anchors = target.GetCompo<ShipProjectileAnchorCompo>();
            Vector3 water = anchors != null ? anchors.WaterImpactPosition : GetSurfacePoint(target);
            var evasion = target.GetComponent<ShipProjectileEvasion>();
            float sample = Random.value;
            float hitChance = firingShip.OutgoingHitChanceMultiplier;
            singleMiss = evasion != null && evasion.isActiveAndEnabled
                ? evasion.TryResolveMiss(origin, sample, hitChance, out water)
                : sample < 1f - hitChance;
            if (singleMiss) flightEnd = water;
            center = flightEnd;
            singleLaunchDirection = SingleAimDirection(origin, GetTargetPoint(target));
            flightStart = origin + (Vector3)singleLaunchDirection * SingleChargeReach(1f);

            float duration = Mathf.Clamp(Vector2.Distance(origin, flightEnd) / 9f, .22f, .50f);
            BeginFlight(hold, amount, speed, firingShip, targetSelector, impact, duration);
        }

        private void BeginFlight(float hold, float amount, float speed, Ship firingShip,
            TargetSelector targetSelector, AttackImpactType impact, float duration)
        {
            rootSeconds = hold;
            damage = amount;
            source = firingShip;
            sourceGeneration = source.SpawnGeneration;
            selector = targetSelector;
            impactType = impact;
            travel = duration / Mathf.Max(0.1f, speed);
            phase = Phase.Flying;
            age = 0f;
            UpdateFlight(0f);
        }

        private void Update()
        {
            if (phase == Phase.Preparing) return;
            age += Time.deltaTime;
            if (phase == Phase.Flying)
            {
                if (singleShot && !singleMiss && CanHitSingle)
                    center = flightEnd = GetTargetPoint(singleTarget);
                UpdateFlight(Mathf.Clamp01(age / travel));
                if (age < travel) return;
                phase = Phase.Landed;
                age = 0f;
                resolvingImpact = true;
                try { Impact(); }
                finally
                {
                    resolvingImpact = false;
                    if (battleEndedDuringImpact) Release();
                }
                if (gameObject.activeSelf) DrawLanded(0f);
                return;
            }

            float hold = singleShot && victims.Count == 0 ? ContactSeconds : rootSeconds;
            float sink = Mathf.Clamp01((age - hold) / sinkSeconds);
            if (sink >= 1f)
            {
                Release();
                return;
            }
            DrawLanded(sink);
        }

        private void UpdateFlight(float progress)
        {
            BeginPixels();
            Vector3 head = FlightPoint(progress);
            if (singleShot)
            {
                DrawSingleLaunchCue(age);
                Vector3 tail = FlightPoint(Mathf.Max(0f, progress - .13f));
                DrawLine(tail, head, Filament, .52f * SmoothRange(0f, .18f, progress), true);
                DrawOrb(head, .145f, 2f + progress, 1f, .22f);
                CommitPixels();
                return;
            }
            float detach = 1f - SmoothRange(0f, .31f, progress);
            if (detach > 0f)
            {
                Vector3 a = head + (originA - flightStart) * detach;
                Vector3 b = head + (originB - flightStart) * detach;
                DrawTether(a, b, 1f, 1f, 11f, 1f, .90f * detach, detach);
                DrawTether(b, a, -1f, 1f, 11f, 1f, .75f * detach, detach);
                DrawWeave(a, b, 1f, 11f, 1f, .90f * detach, detach);
            }

            DrawLandingFootprint(center, halfSize, waterTop, Mathf.Lerp(PreviewPower, .83f, SmoothRange(0f, .8f, progress)));

            DrawFlightSurfaceLight(progress);
            DrawFlightTrail(progress, 1f);
            DrawFlightTrail(progress, -1f);
            float flare = Mathf.Sin(progress * Mathf.PI);
            float radius = (Mathf.Lerp(.18f, .145f, progress) + .045f * flare) * .85f;
            Vector3 travelDirection = FlightPoint(Mathf.Min(progress + .025f, 1f)) -
                                      FlightPoint(Mathf.Max(progress - .025f, 0f));
            float pitch = Mathf.Clamp(Mathf.Atan2(travelDirection.y, travelDirection.x), -.44f, .44f);
            float release = SmoothRange(.05f, .22f, progress);
            float fold = 1f - SmoothRange(.81f, 1f, progress);
            float skirt = release * fold;
            float flutter = release * (1f - SmoothRange(.22f, .42f, progress));
            float turn = 11f + .70f * SmoothRange(.08f, .38f, progress);
            DrawOrb(head, radius, turn, 1f - .14f * progress, skirt, pitch, flutter);
            CommitPixels();
        }

        private void DrawSingleLaunchCue(float secondsSinceLaunch)
        {
            float elapsed = secondsSinceLaunch / SingleLaunchCueSeconds;
            if (elapsed >= 1f) return;

            float fade = 1f - elapsed;
            float spread = 1f - fade * fade;
            Vector3 forward = singleLaunchDirection;
            Vector3 across = Vector2.Perpendicular(singleLaunchDirection);

            DrawNode(originA, fade, true);
            DrawLine(originA - forward * .045f, originA + forward * (.16f + spread * .09f),
                Core, fade * .88f, true);
            for (int side = -1; side <= 1; side += 2)
            {
                Vector3 tip = originA + forward * (.12f + .22f * spread) +
                    across * (side * (.056f + .13f * spread));
                DrawArc(originA, tip, side * .045f * fade, spread * 4f, fade * .82f);
                DrawNode(tip, fade * .72f, false);
            }
        }

        private void DrawLandingFootprint(Vector3 point, Vector2 radii, float surfaceTop, float power, float contact = 0f)
        {
            if (power <= 0f) return;

            const float diagonal = .70710678f;
            Vector2 rising = new(diagonal, diagonal);
            Vector2 falling = new(-diagonal, diagonal);
            for (int i = -2; i <= 2; i++)
            {
                float offset = i * .31f;
                float reach = Mathf.Sqrt(1f - offset * offset) * .97f;
                DrawFootprintThread(point, radii, falling * offset, rising * reach, surfaceTop,
                    Filament, power * (.40f + contact * .26f));
                DrawFootprintThread(point, radii, rising * offset, falling * reach, surfaceTop,
                    FarTether, power * (.38f + contact * .22f));
            }

            // Short arcs keep the edge visible without covering the targets.
            const int hems = 12;
            const float step = Mathf.PI * 2f / hems;
            for (int i = 0; i < hems; i++)
            {
                float angle = (i + .5f) * step;
                float front = .5f - .5f * Mathf.Sin(angle);
                Color32 tint = Color32.Lerp(FarTether, Filament, front);
                Vector3 knot = FootprintPoint(point, radii, angle);
                float strength = power * (.48f + front * .38f);
                DrawSurfaceLine(FootprintPoint(point, radii, angle - step * .35f), knot, surfaceTop, tint, strength);
                DrawSurfaceLine(knot, FootprintPoint(point, radii, angle + step * .35f), surfaceTop, tint, strength);
                if (knot.y <= surfaceTop - pixelSize)
                    PlotPixel(pixels, PixelAt(knot), Core, power * (.52f + front * .20f + contact * .18f));
            }
        }

        private void DrawFootprintThread(Vector3 point, Vector2 radii, Vector2 offset, Vector2 extent,
            float surfaceTop, Color32 tint, float power)
        {
            Vector3 start = point + (Vector3)Vector2.Scale(offset - extent, radii);
            Vector3 middle = point + (Vector3)Vector2.Scale(offset * .84f, radii);
            Vector3 end = point + (Vector3)Vector2.Scale(offset + extent, radii);
            DrawSurfaceLine(start, middle, surfaceTop, tint, power);
            DrawSurfaceLine(middle, end, surfaceTop, tint, power);
        }

        private static Vector3 FootprintPoint(Vector3 point, Vector2 radii, float angle) =>
            point + new Vector3(Mathf.Cos(angle) * radii.x, Mathf.Sin(angle) * radii.y);

        private void DrawSurfaceLine(Vector3 a, Vector3 b, float surfaceTop, Color32 tint, float power)
        {
            if (a.y > surfaceTop && b.y > surfaceTop) return;
            if (a.y > surfaceTop) a = Vector3.Lerp(b, a, (surfaceTop - b.y) / (a.y - b.y));
            if (b.y > surfaceTop) b = Vector3.Lerp(a, b, (surfaceTop - a.y) / (b.y - a.y));
            DrawLine(a, b, tint, power);
        }

        private Vector3 FlightPoint(float t)
        {
            // Ease out of the charge, arc over the water, then accelerate into the aim point.
            Vector3 point = SurfacePoint(t);
            point.y += (singleShot ? arcHeight * .48f : arcHeight) * 5.8f * t * (1f - t) * (1f - t);
            return point;
        }

        private Vector3 SurfacePoint(float t)
        {
            float advance = t * t * (1.7f - .7f * t);
            return Vector3.LerpUnclamped(flightStart, flightEnd, advance);
        }

        private void DrawFlightSurfaceLight(float progress)
        {
            // The light touches the water before the packet arrives at the impact point.
            float touch = SmoothRange(.65f, 1f, progress);
            if (touch <= 0f) return;

            Vector3 point = SurfacePoint(progress);
            float width = Mathf.Lerp(.055f, .21f, touch);
            DrawLine(point - Vector3.right * width, point + Vector3.right * width, Filament, touch * .56f);
            point += new Vector3(-width * .31f, -pixelSize * 2f);
            DrawLine(point - Vector3.right * width * .38f, point + Vector3.right * width * .38f, Edge, touch * .54f);
        }

        private Vector3 TrailPoint(float t, float side)
        {
            float radius = (1f - SmoothRange(.77f, 1f, t)) * (.12f + .1f * Mathf.Sin(t * Mathf.PI));
            float turn = 5f + t * 13f;
            return FlightPoint(t) + new Vector3(Mathf.Cos(turn) * radius * .65f, Mathf.Sin(turn) * radius) * side;
        }

        private void DrawFlightTrail(float progress, float side)
        {
            const int steps = 9;
            float length = Mathf.Min(progress, .38f);
            if (length < .012f) return;

            Vector3 previous = TrailPoint(progress - length, side);
            for (int i = 1; i <= steps; i++)
            {
                float portion = i / (float)steps;
                float time = progress - length * (1f - portion);
                Vector3 next = TrailPoint(time, side);
                // The far side of the twist is darker and narrower.
                float front = .5f + .5f * Mathf.Sin(5f + time * 13f) * side;
                Color32 color = Color32.Lerp(Edge, Filament, front);
                float power = portion * (.26f + front * .62f);
                DrawLine(previous, next, color, power, front > .55f);
                previous = next;
            }
        }

        private void DrawNetKnot(Vector3 point, float turn, float radius, float power, float stretch)
        {
            float tilt = Mathf.Sin(turn) * .23f;
            float width = radius * stretch;
            float height = radius * (.45f + .18f * Mathf.Cos(turn));
            Vector3 left = point + new Vector3(-width, -tilt * height);
            Vector3 right = point + new Vector3(width, tilt * height);
            Vector3 top = point + new Vector3(-width * .21f, height);
            Vector3 bottom = point + new Vector3(width * .21f, -height);

            DrawLine(left, top, FarTether, power * .79f);
            DrawLine(top, right, Filament, power * .83f);
            DrawLine(left, bottom, Filament, power * .90f, true);
            DrawLine(bottom, right, Filament, power, true);
            DrawLine(Vector3.Lerp(left, top, .52f), Vector3.Lerp(bottom, right, .54f), Core, power * .87f);
            DrawLine(Vector3.Lerp(top, right, .40f), Vector3.Lerp(left, bottom, .56f), Filament, power * .81f);
            DrawNode(right, power * .94f, false);
        }

        private void DrawOrb(Vector3 point, float radius, float turn, float power, float skirt = 0f, float pitch = 0f, float flutter = 0f)
        {
            if (power <= 0f) return;

            Vector2Int centerPixel = PixelAt(point);
            int extent = Mathf.CeilToInt((1f + skirt * 2.05f) * radius / pixelSize);
            float inverseRadius = pixelSize / radius;
            float tilt = Mathf.Lerp(.32f, .025f, skirt) * Mathf.Sin(turn);
            float sine = Mathf.Sin(tilt);
            float cosine = Mathf.Cos(tilt);
            float sway = Mathf.Sin(turn * 1.6f);
            float pitchSine = Mathf.Sin(pitch);
            float pitchCosine = Mathf.Cos(pitch);

            for (int y = -extent; y <= extent; y++)
            for (int x = -extent; x <= extent; x++)
            {
                Vector2 uv = new Vector2(x * pitchCosine + y * pitchSine, y * pitchCosine - x * pitchSine) * inverseRadius;
                // Sample the silhouette and its threads in the same deformed coordinates.
                if (flutter > 0f && uv.x < 0f)
                    uv = SampleFlutteringNet(uv, skirt, turn * 1.30f, flutter);

                float distance = ProjectileDistance(uv, skirt);
                if (distance > 1f) continue;

                float depth = Mathf.Sqrt(1f - distance);
                float across = uv.x * cosine - uv.y * sine;
                float height = uv.x * sine + uv.y * cosine;
                float bunch = (depth - .45f) * .32f;
                float first = height - across * .90f + bunch + sway * .15f;
                float second = height + across * .90f - bunch - sway * .12f;
                float threadA = NetThread(first, inverseRadius);
                float threadB = NetThread(second, inverseRadius);
                float thread = Mathf.Max(threadA, threadB);
                float knot = Mathf.Min(threadA, threadB);
                float seam = SmoothRange(.74f, 1f, distance) * (.61f + .19f * Mathf.Clamp(uv.y, -1f, 1f));
                float light = Mathf.Max(thread * (.68f + depth * .22f) + knot * .25f, seam);
                Color32 tint = Color32.Lerp(Edge, Filament, Mathf.Clamp01(light * 1.17f));
                tint = Color32.Lerp(tint, Core, Mathf.Clamp01(knot * .80f + Mathf.Clamp01(uv.y) * thread * .38f));
                PlotPixel(pixels, centerPixel + new Vector2Int(x, y), tint, power * (.09f + .89f * Mathf.Clamp01(light)));
            }
        }

        private static Vector2 SampleFlutteringNet(Vector2 uv, float skirt, float phase, float flutter)
        {
            float rear = Mathf.Clamp01(-uv.x / (2.20f * skirt));
            float slack = rear * rear * flutter;
            float wave = phase - rear * 3.7f;

            // The wave travels from the taut front to the loose rear. Opposite edges
            // alternately billow and fold, with the strongest bend near the hem.
            float bend = Mathf.Sin(wave) * .045f * slack;
            float across = Mathf.Clamp(uv.y, -1.2f, 1.2f);
            float billow = Mathf.Cos(wave - across * 1.35f) * .035f * slack;
            float stretch = Mathf.Sin(wave - across * 1.65f) * .025f * slack;
            return new Vector2(uv.x + stretch, (uv.y - bend) / (1f + billow));
        }

        private static float ProjectileDistance(Vector2 uv, float skirt)
        {
            float distance = uv.sqrMagnitude;
            if (skirt <= 0f || uv.x >= 0f) return distance;

            // Start at the widest part of the rounded front and keep the full height into the rear.
            float tip = Mathf.Clamp01(Mathf.Abs(uv.y));
            float length = skirt * (1.68f + tip * .56f);
            float along = -uv.x / length;
            if (along >= 1f) return distance;

            float rim = Mathf.Lerp(1f, 1.16f, SmoothRange(.15f, .98f, along));
            float height = uv.y / rim;
            float shape = Mathf.Max(height * height, SmoothRange(.74f, 1f, along));
            return Mathf.Min(distance, shape);
        }

        private static float NetThread(float position, float sampleWidth)
        {
            const float spacing = .62f;
            float distance = Mathf.Abs(position - spacing * Mathf.Round(position / spacing));
            return 1f - SmoothRange(sampleWidth * .23f, sampleWidth * .93f, distance);
        }

        internal static bool CanHit(TargetSelector targetSelector, Enemy enemy) =>
            targetSelector != null && targetSelector.IsValidTarget(enemy) &&
            (enemy is not SeaCreatureEnemy creature || (creature.IsEngaged && !creature.IsInterceptionOnly));

        internal static Vector3 GetSurfacePoint(Ship ship)
        {
            Vector3 point = ship.transform.position;
            if (ship is SeaCreatureEnemy creature)
                point.y = creature.RewardWaterY;
            else if (ship.GetComponentInChildren<ShipWaterContact>() is { } water)
                point.y = water.SurfaceWorldY;
            return point;
        }

        private static Vector3 GetTargetPoint(Ship ship) =>
            ship.GetCompo<ShipProjectileAnchorCompo>() is { } anchors ? anchors.HitPosition : ship.transform.position;

        internal static bool Contains(Vector2 center, Vector2 halfSize, Vector2 point)
        {
            return ((point - center) / halfSize).sqrMagnitude <= 1.0002f;
        }

        private void Impact()
        {
            // Snapshot the footprint before damage events start removing ships from the battle.
            victims.Clear();
            if (singleShot)
            {
                if (CanHitSingle)
                {
                    if (singleMiss) singleTarget.GetComponent<ShipMissFeedback>()?.Play();
                    else victims.Add(new ImpactTarget(singleTarget, flightEnd));
                }
            }
            else
            {
                foreach (Enemy enemy in selector.BattleOpponents)
                {
                    if (!CanHit(selector, enemy)) continue;
                    Vector3 surface = GetSurfacePoint(enemy);
                    if (surface.y <= waterTop && Contains(center, halfSize, surface))
                        victims.Add(new ImpactTarget(enemy, GetTargetPoint(enemy)));
                }
            }

            bool damaged = false;
            foreach (ImpactTarget victim in victims)
            {
                Ship target = victim.Ship;
                if (target == null || target.IsDead || target.SpawnGeneration != victim.Generation) continue;
                var health = target.GetCompo<EntityHealth>();
                if (health == null || target.IsInvincible) continue;
                if (target is SeaCreatureEnemy creature) creature.ApplyNetRoot(rootSeconds);
                else if (singleShot) target.ApplyNetSnare(rootSeconds);
                float before = health.CurrentHealth;
                bool hasSource = source != null && source.SpawnGeneration == sourceGeneration;
                var shot = new ProjectileLaunchData(target, (originA + originB) * 0.5f,
                    victim.Point, center, ProjectileFlightData.Default, damage,
                    singleShot ? ProjectileHitMode.Normal : ProjectileHitMode.Guaranteed,
                    impactType: impactType, source: hasSource ? source : null, triggersFruitPassive: hasSource);
                var constellation = ConstellationBattle.Current;
                health.ApplyDamage(constellation != null && hasSource ?
                    constellation.ModifyHit(shot, target, damage) : damage, victim.Point);
                if (health.CurrentHealth >= before) continue;
                damaged = true;
                if (!hasSource) continue;
                constellation?.RecordHit(shot, target);
                CommanderSkillManager.PassiveManager?.OnPassiveShotHit(shot, target, victim.Point,
                    before - health.CurrentHealth);
            }

            if (damaged)
                AttackImpactFeedback.ReportHit(impactType == AttackImpactType.None && victims.Count > 1
                    ? AttackImpactType.HeavyImpact : impactType);
        }

        private void DrawLanded(float sink)
        {
            BeginPixels();
            if (singleShot) DrawSingleLaunchCue(travel + age);
            float contact = Mathf.Clamp01(age / ContactSeconds);
            float footprintFade = 1f - SmoothRange(.06f, .48f, age);
            if (!singleShot)
                DrawLandingFootprint(center, halfSize, waterTop, .83f * footprintFade, 1f - contact);
            if (contact < 1f)
            {
                float spread = 1f - (1f - contact) * (1f - contact);
                float energy = 1f - contact;
                float reach = SmoothRange(.04f, .72f, contact);
                float impactFlash = 1f - SmoothRange(0f, .46f, contact);
                if (impactFlash > 0f)
                    DrawOrb(flightEnd, Mathf.Lerp(.12f, .19f, spread), .8f + spread, impactFlash);

                foreach (ImpactTarget victim in victims)
                {
                    if (victim.Ship == null || victim.Ship.SpawnGeneration != victim.Generation) continue;
                    Vector3 target = GetTargetPoint(victim.Ship);
                    Vector3 head = Vector3.LerpUnclamped(flightEnd, target, reach);
                    Vector3 tail = Vector3.LerpUnclamped(flightEnd, target, Mathf.Max(0f, reach - .42f));
                    float bend = Mathf.Clamp((target.y - flightEnd.y) * .18f, -.16f, .16f) * energy;
                    DrawArc(tail, head, bend, spread * 4f, energy * .92f);
                    if (energy > .18f) DrawNode(head, energy, false);
                }
            }

            foreach (ImpactTarget victim in victims)
            {
                Ship target = victim.Ship;
                if (target == null || target.IsDead || !target.isActiveAndEnabled ||
                    target.SpawnGeneration != victim.Generation || target.IsInvincible)
                    continue;

                SpriteRenderer body = target is SeaCreatureEnemy creature ? creature.BodyRenderer :
                    singleShot ? target.GetCompo<EntityAnimator>()?.RuntimeAnimator?.GetComponent<SpriteRenderer>() : null;
                if (body == null || !body.enabled) continue;

                float delay = singleShot ? 0f :
                    Mathf.Clamp(.065f + Vector2.Distance(flightEnd, victim.Point) * .057f, .065f, .16f);
                float cinch = SmoothRange(delay, delay + (singleShot ? .14f : .22f), age);
                DrawBinding(target, body.bounds, cinch, sink);
            }
            CommitPixels();
        }


        private void DrawBinding(Ship target, Bounds body, float cinch, float release)
        {
            if (cinch <= 0f) return;
            Vector3 point = GetTargetPoint(target) + Vector3.up * .07f;
            point.y -= release * .16f;
            float width = Mathf.Clamp(body.extents.x * 1.06f, .20f, .64f);
            float height = Mathf.Clamp(body.extents.y, .16f, .37f);
            width *= Mathf.Lerp(1.36f, 1f, cinch) * Mathf.Lerp(1f, .74f, release);
            height *= Mathf.Lerp(1.85f, 1f, cinch) * Mathf.Lerp(1f, .51f, release);
            float strength = Mathf.Lerp(.76f, 1f, 1f - cinch) * (1f - release);
            Vector3 left = point + new Vector3(-width, height * .03f);
            Vector3 right = point + new Vector3(width, height * .24f);
            Vector3 crown = point + Vector3.up * height;
            Vector3 keel = point + Vector3.down * height;

            DrawLine(left, crown, Edge, strength * .55f);
            DrawLine(crown, right, Edge, strength * .55f);
            DrawLine(left, keel, Filament, strength * .82f, true);
            DrawLine(keel, right, Filament, strength * .82f, true);

            Vector3 highLeft = Vector3.LerpUnclamped(left, crown, .56f);
            Vector3 highRight = Vector3.LerpUnclamped(right, crown, .56f);
            Vector3 lowLeft = Vector3.LerpUnclamped(left, keel, .56f);
            Vector3 lowRight = Vector3.LerpUnclamped(right, keel, .56f);
            float closed = Mathf.SmoothStep(0f, 1f, cinch);
            DrawLine(highLeft, Vector3.LerpUnclamped(highLeft, lowRight, closed), Filament, strength * .9f, true);
            DrawLine(highRight, Vector3.LerpUnclamped(highRight, lowLeft, closed), Filament, strength * .86f, true);
            DrawNode(left, strength * .91f, false);
            DrawNode(right, strength * .91f, false);
            if (closed > .82f)
            {
                Vector3 cross = (highLeft + lowRight) * .5f;
                DrawLine(Vector3.LerpUnclamped(highLeft, lowRight, .32f), cross, Core, strength * .83f);
                DrawNode(cross, strength * .92f, false);
            }
        }

        private void DrawArc(Vector3 from, Vector3 to, float bend, float phase, float power)
        {
            const int steps = 11;
            Vector3 normal = Vector3.Cross(Vector3.forward, to - from).normalized;
            Vector3 last = from;
            for (int i = 1; i <= steps; i++)
            {
                float t = i / (float)steps;
                Vector3 next = ArcPoint(from, to, normal, t, bend, phase);
                DrawLine(last, next, Filament, power, true);
                last = next;
            }
        }

        private static Vector3 ArcPoint(Vector3 from, Vector3 to, Vector3 normal, float t, float bend, float phase)
        {
            float sway = Mathf.Sin(t * Mathf.PI) * (bend + Mathf.Sin(t * 15f + phase) * .033f);
            return Vector3.LerpUnclamped(from, to, t) + normal * sway;
        }

        private void DrawNode(Vector3 point, float power, bool large)
        {
            if (power <= 0f) return;
            Vector2Int at = PixelAt(point);
            PlotPixel(pixels, at, Core, power);
            PlotPixel(edgePixels, at + Vector2Int.up, Filament, power * .73f);
            PlotPixel(edgePixels, at + Vector2Int.down, Filament, power * .73f);
            PlotPixel(edgePixels, at + Vector2Int.right, Filament, power * .73f);
            PlotPixel(edgePixels, at + Vector2Int.left, Filament, power * .73f);
            if (!large) return;
            PlotPixel(pixels, at + Vector2Int.right, Core, power);
            PlotPixel(pixels, at + Vector2Int.up, Core, power);
            PlotPixel(edgePixels, at + Vector2Int.one, Filament, power);
            PlotPixel(edgePixels, at + Vector2Int.right * 2, Filament, power * .60f);
            PlotPixel(edgePixels, at + Vector2Int.up * 2, Filament, power * .60f);
            PlotPixel(edgePixels, at + Vector2Int.down * 2, Edge, power * .47f);
            PlotPixel(edgePixels, at + Vector2Int.left * 2, Edge, power * .47f);
        }

        private Vector2Int PixelAt(Vector3 point) =>
            new(Mathf.FloorToInt(point.x / pixelSize), Mathf.FloorToInt(point.y / pixelSize));

        private void BeginPixels()
        {
            pixels.Clear();
            edgePixels.Clear();
            vertices.Clear();
            colors.Clear();
            triangles.Clear();
        }

        private void CommitPixels()
        {
            Vector3 origin = transform.position;
            foreach (var pixel in edgePixels)
                if (!pixels.ContainsKey(pixel.Key)) AppendPixel(pixel.Key, pixel.Value, origin);
            foreach (var pixel in pixels)
                AppendPixel(pixel.Key, pixel.Value, origin);

            mesh.Clear(false);
            mesh.SetVertices(vertices);
            mesh.SetColors(colors);
            mesh.SetTriangles(triangles, 0);
        }

        private static void PlotPixel(Dictionary<Vector2Int, Color32> target, Vector2Int point, Color32 color, float power)
        {
            color.a = (byte)Mathf.RoundToInt(Mathf.Clamp01(power) * 255f);
            if (!target.TryGetValue(point, out Color32 oldColor) || oldColor.a <= color.a)
                target[point] = color;
        }

        private void DrawLine(Vector3 a, Vector3 b, Color32 tint, float power, bool edge = false)
        {
            if (power <= 0f) return;
            Vector2Int from = PixelAt(a);
            Vector2Int to = PixelAt(b);
            int x = from.x;
            int y = from.y;
            int dx = Mathf.Abs(to.x - x);
            int dy = -Mathf.Abs(to.y - y);
            int sx = x < to.x ? 1 : -1;
            int sy = y < to.y ? 1 : -1;
            int error = dx + dy;

            while (true)
            {
                var pixel = new Vector2Int(x, y);
                PlotPixel(pixels, pixel, tint, power);
                if (edge)
                {
                    PlotPixel(edgePixels, pixel + Vector2Int.up, Edge, power * .46f);
                    PlotPixel(edgePixels, pixel + Vector2Int.right, Edge, power * .45f);
                }
                if (x == to.x && y == to.y) break;
                int nextError = error * 2;
                if (nextError >= dy) { error += dy; x += sx; }
                if (nextError <= dx) { error += dx; y += sy; }
            }
        }

        private void AppendPixel(Vector2Int pixel, Color32 color, Vector3 origin)
        {
            Vector3 corner = new Vector3(pixel.x * pixelSize - origin.x, pixel.y * pixelSize - origin.y, 0f);
            int index = vertices.Count;
            vertices.Add(corner);
            vertices.Add(corner + Vector3.up * pixelSize);
            vertices.Add(corner + Vector3.right * pixelSize);
            vertices.Add(corner + new Vector3(pixelSize, pixelSize, 0f));
            for (int i = 0; i < 4; i++) colors.Add(color);
            triangles.Add(index);
            triangles.Add(index + 1);
            triangles.Add(index + 2);
            triangles.Add(index + 2);
            triangles.Add(index + 1);
            triangles.Add(index + 3);
        }
    }
}


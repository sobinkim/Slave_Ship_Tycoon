using System.Collections.Generic;
using SB.Core;
using SB.Core.EventBus;
using SB.Scripts.AttackCompo;
using SB.Scripts.Commander;
using SB.Scripts.Fleet;
using UnityEngine;

namespace SB.Scripts.Projectiles
{
    public sealed class ClarinetSoundWave : MonoBehaviour, IPoolable
    {
        [Header("Flight")]
        [SerializeField, Min(.01f)] private float speed = 8.5f;
        [SerializeField, Min(.01f)] private float spreadDistance = 8f;
        [SerializeField, Min(.01f)] private float startRadius = .33f;
        [SerializeField, Min(.01f)] private float maximumRadius = .84f;
        [SerializeField, Min(0f)] private float travelPastTarget = 4.2f;
        [SerializeField, Min(0f)] private float knockbackDistance = .78f;
        [SerializeField, Min(1f)] private float closeDamageMultiplier = 2.65f;
        [SerializeField, Range(0f, 1f)] private float minimumDamageMultiplier = .80f;
        [SerializeField, Min(.01f)] private float damageFalloffDistance = 5.6f;
        [SerializeField, Min(1f)] private float damageFalloffPower = 3f;

        [Header("Energy")]
        [SerializeField] private Material energyMaterial;
        [SerializeField, ColorUsage(true, true)] private Color energyColor = new(.48f, .36f, .73f);
        [SerializeField, Range(.05f, 1f)] private float minimumOpacity = .18f;
        [SerializeField, Min(.01f)] private float dissolveSeconds = .24f;
        [SerializeField, Min(.01f)] private float releaseEffectSeconds = .30f;

        private const float RingAspect = .44f;
        private const int RingCount = 3;
        private const int Segments = 40;
        private const float RingPixelSize = .033f;
        private const float IntakeOffset = .10f;
        private const float ReleaseOffset = .21f;
        private const float CompressedSpacing = .07f;
        private const float SparkLife = .22f;
        private static readonly Color Halo = new(.26f, .19f, .46f);
        private static readonly Color Core = new(.78f, .77f, .95f);
        private static readonly Color AirTint = new(.49f, .66f, .83f);
        private static readonly Color NoteOutline = new(.16f, .09f, .28f);
        private static readonly Color NoteLilac = new(.88f, .72f, 1f);
        private static readonly Color NotePeach = new(1f, .77f, .71f);
        private static readonly string[][] NoteGlyphs =
        {
            new[] { "...##", "...##", "...##", "...##", ".####", "#####", ".###." },
            new[] { "...#..", "...##.", "...#.#", "...#..", ".###..", "####..", ".##..." },
            new[] { "..#####", "..#...#", "..#####", "..#...#", "..#..##", ".##.###", "###.##." },
            new[] { "...##.", "..#..#", "..#.#.", "..##..", ".#.#..", "#..#.#", ".###.#", "...##.", "..##.." }
        };
        private readonly List<Vector3> vertices = new(3072);
        private readonly List<Color32> colors = new(3072);
        private readonly List<int> indices = new(4608);
        private readonly Dictionary<Vector2Int, (int Band, Color Tint, float Opacity)> ringPixels = new(384);
        private readonly List<(Vector3 Point, float Time)> sparks = new();
        private readonly List<(Vector3 Origin, float Cell, int Glyph, Color Tint, float Opacity)> notes = new(4);
        private readonly HashSet<(Enemy, int)> hit = new();
        private readonly List<(Enemy Enemy, int Generation, Vector3 Point, float Progress)> contacts = new();
        private readonly List<Vector2> aimPoints = new();
        private Mesh mesh;
        private Matrix4x4 worldToMesh;
        private Ship source;
        private int sourceGeneration;
        private TargetSelector selector;
        private AttackImpactType impactType;
        private Vector3 origin;
        private Vector2 heading;
        private float distance, endDistance, flightSpeed, damage, dissolveAge;
        private float flightAge;
        private float launchDelay;
        private bool echo;
        private bool flying, battleCleared, discard;

        private void OnEnable() => Bus<StageBattleEndedEvent>.OnEvent += OnBattleEnded;
        private void OnDisable() => Bus<StageBattleEndedEvent>.OnEvent -= OnBattleEnded;
        private void OnBattleEnded(StageBattleEndedEvent evt)
        {
            battleCleared = evt.IsClear;
            discard = !evt.IsClear;
        }

        private void OnDestroy()
        {
            if (mesh != null) Destroy(mesh);
        }

        public void OnSpawnedFromPool()
        {
            flying = battleCleared = discard = false;
            flightAge = dissolveAge = launchDelay = 0f;
            echo = false;
            hit.Clear();
            contacts.Clear();
            sparks.Clear();
            if (mesh == null)
            {
                mesh = new Mesh { name = "Clarinet sound rings" };
                mesh.MarkDynamic();
                gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
                var renderer = gameObject.AddComponent<MeshRenderer>();
                renderer.sharedMaterial = energyMaterial;
                renderer.sortingLayerName = "Ship";
                renderer.sortingOrder = 3810;
            }
            mesh.Clear(false);
        }

        public void OnDespawnedToPool()
        {
            flying = false;
            source = null;
            selector = null;
            hit.Clear();
            contacts.Clear();
        }

        public void Release()
        {
            if (gameObject.activeSelf && PoolingManager.Instance != null)
                PoolingManager.Instance.Release(this);
        }

        internal void Charge(Vector3 muzzle, Vector2 direction, float progress, float holdStart)
        {
            BeginMesh();
            float pull = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.08f, holdStart, progress));
            float ringTime = Mathf.Clamp01(progress / holdStart);
            float compression = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.86f, 1f, ringTime));
            Vector3 focus = muzzle + (Vector3)direction * IntakeOffset;
            Vector2 side = Vector2.Perpendicular(direction);
            DrawIntakePressure(focus, direction, side, ringTime, pull);
            DrawSideEddies(focus, direction, side, ringTime);
            DrawIntake(focus, direction, progress, pull);

            for (int i = RingCount - 1; i >= 0; i--)
            {
                const float formationStart = .21f;
                const float formationPerRing = .215f;
                int buildOrder = RingCount - 1 - i;
                float buildTime = (ringTime - formationStart - buildOrder * formationPerRing) / formationPerRing;
                float formed = Mathf.Clamp01(buildTime);
                if (formed <= 0f) continue;

                float open = Mathf.SmoothStep(0f, 1f, formed);
                float extendedOffset = IntakeOffset + open * (.29f - i * .145f);
                float compressedOffset = ReleaseOffset - i * CompressedSpacing;
                Vector3 center = muzzle + (Vector3)direction * Mathf.Lerp(extendedOffset, compressedOffset, compression);
                float radius = Mathf.Lerp(startRadius * (.45f + (.64f + buildOrder * .075f) * open),
                    startRadius * RingScale(i), compression);
                float settled = Mathf.InverseLerp(1f, 1.32f, buildTime);
                float seal = Mathf.InverseLerp(.86f, 1f, formed) * (1f - settled);
                float opacity = Mathf.Lerp(.49f, .86f, open) + seal * .14f + compression * .10f;
                float phase = progress * 31f - buildOrder * 1.7f;
                float wobble = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.90f, 1.08f, buildTime))
                    * Mathf.Lerp(.18f, .12f, compression);
                center += (Vector3)direction * (Mathf.Sin(phase) * wobble * .21f);
                DrawRing(center, direction, radius, Mathf.Lerp(.073f + seal * .018f, .102f, compression),
                    opacity, phase, formed, wobble: wobble);

                if (formed < 1f)
                {
                    // Fresh motes spiral from the intake pocket into the unfinished end of this ring.
                    float tipAngle = Mathf.PI + formed * 2f * Mathf.PI;
                    for (int mote = 0; mote < 5; mote++)
                    {
                        float intakePhase = Mathf.Repeat(formed * 2.1f + mote * .23f, 1f);
                        float angle = tipAngle + (1f - intakePhase) * (.7f + mote * .33f);
                        Vector3 edge = RingPoint(center, direction, side, radius, angle);
                        Vector3 point = Vector3.Lerp(focus, edge, Mathf.SmoothStep(0f, 1f, intakePhase));
                        Pixel(point, .026f + intakePhase * .015f, Color.Lerp(energyColor, Core, intakePhase),
                            Mathf.Sin(intakePhase * Mathf.PI));
                    }
                    Vector3 tip = RingPoint(center, direction, side, radius, tipAngle);
                    Pixel(tip, .055f, Halo, .60f);
                    Pixel(tip, .031f, Core, .95f);
                }
                else
                {
                    DrawChargeHighlights(center, direction, side, radius,
                        progress * 21f - buildOrder * 1.35f, seal, compression);
                    DrawResonance(center, direction, side, radius, Mathf.InverseLerp(1f, 1.28f, buildTime),
                        Mathf.InverseLerp(1.30f, 1.02f, buildTime) * .62f);
                }
                QueueNotes(center, direction, radius, phase, wobble, i, Mathf.InverseLerp(.72f, 1f, formed));
            }

            DrawBellPulse(focus, direction, side, ringTime, compression, progress);
            CommitMesh();
        }

        private void DrawSideEddies(Vector3 focus, Vector2 forward, Vector2 side, float time)
        {
            float envelope = Mathf.InverseLerp(.025f, .22f, time) * (1f - Mathf.InverseLerp(.75f, .96f, time));
            if (envelope <= .005f) return;
            for (int sign = -1; sign <= 1; sign += 2)
            {
                for (int eddy = 0; eddy < 2; eddy++)
                {
                    float age = Mathf.Repeat(time * 2.5f - eddy * .47f + sign * .065f, 1f);
                    float inward = Mathf.SmoothStep(0f, 1f, age);
                    float radius = Mathf.Lerp(.16f, .025f, inward);
                    float angle = (time * 17f - eddy * 1.8f) * sign;
                    Vector3 hub = focus + (Vector3)(forward * Mathf.Lerp(.71f, .10f, inward) +
                        side * (sign * Mathf.Lerp(.36f, .08f, inward)));
                    float strength = envelope * Mathf.Sin(age * Mathf.PI);
                    for (int particle = 0; particle < 7; particle++)
                    {
                        float offset = particle * .38f;
                        float turn = angle - offset * sign;
                        Vector3 point = hub + (Vector3)((forward * (Mathf.Cos(turn) * .82f) +
                            side * Mathf.Sin(turn)) * radius * (1f + offset * .13f));
                        float fade = 1f - particle / 8f;
                        Pixel(point, Mathf.Lerp(.025f, .059f, fade),
                            Color.Lerp(AirTint, Core, fade), strength * fade);
                    }
                }
            }
        }

        private void DrawIntakePressure(Vector3 focus, Vector2 direction, Vector2 side, float ringTime, float pull)
        {
            float power = Mathf.InverseLerp(.01f, .15f, ringTime) *
                (1f - Mathf.InverseLerp(.66f, .98f, ringTime));
            if (power <= .005f) return;

            for (int sign = -1; sign <= 1; sign += 2)
            {
                for (int packet = 0; packet < 2; packet++)
                {
                    float phase = Mathf.Repeat(ringTime * 2.35f - packet * .46f + (sign > 0 ? .12f : 0f), 1f);
                    float alpha = power * Mathf.Sin(phase * Mathf.PI);
                    float length = Mathf.Lerp(.30f, .14f, pull);
                    Vector3 previous = AirStreamPoint(focus, direction, side, sign, phase, 0f, length, pull);
                    for (int segment = 1; segment <= 6; segment++)
                    {
                        float t = segment / 6f;
                        Vector3 point = AirStreamPoint(focus, direction, side, sign, phase, t, length, pull);
                        float partAlpha = alpha * Mathf.Lerp(1f, .42f, t);
                        Stroke(previous, point, Mathf.Lerp(.067f, .024f, t), Halo, partAlpha * .77f);
                        Stroke(previous, point, Mathf.Lerp(.046f, .017f, t),
                            Color.Lerp(Core, AirTint, t), partAlpha);
                        previous = point;
                    }
                    Vector3 tip = AirStreamPoint(focus, direction, side, sign, phase, 0f, length, pull);
                    Pixel(tip, RingPixelSize * 1.40f, Core, alpha);
                    Pixel(tip + (Vector3)side * (sign * .090f), RingPixelSize * .93f, AirTint, alpha * .84f);
                    Pixel(previous + (Vector3)direction * .058f, RingPixelSize * .92f, AirTint, alpha * .76f);
                }
            }
        }

        private static Vector3 AirStreamPoint(Vector3 focus, Vector2 forward, Vector2 side, int sign,
            float phase, float tail, float length, float pull)
        {
            float reach = Mathf.Lerp(.80f, .09f, Mathf.SmoothStep(0f, 1f, phase));
            float along = reach + tail * length;
            float curl = Mathf.Sin((phase + tail * .34f) * Mathf.PI * 2f) * .11f;
            float height = (.08f + along * .42f + curl * (1f - phase)) * Mathf.Lerp(1f, .72f, pull);
            return focus + (Vector3)(forward * along + side * (height * sign));
        }

        private void DrawBellPulse(Vector3 focus, Vector2 direction, Vector2 side, float ringTime,
            float compression, float progress)
        {
            float collected = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.18f, .65f, ringTime));
            float beat = .5f + .5f * Mathf.Sin(progress * 72f);
            float brightness = collected * Mathf.Lerp(.48f, .78f, beat) + compression * .18f;
            for (int row = -2; row <= 2; row++)
            {
                float rim = Mathf.Abs(row) * .022f;
                Vector3 point = focus + (Vector3)(side * (row * .036f) - direction * rim);
                Pixel(point - (Vector3)direction * .023f, RingPixelSize * 1.65f, Halo,
                    brightness * (.73f - rim * 5f));
                Pixel(point, RingPixelSize, row == 0 ? Core : energyColor,
                    brightness * (1f - rim * 10f));
            }

            DrawResonance(focus, direction, side, startRadius * .61f,
                Mathf.Repeat(progress * 12f, 1f) * .43f, compression * (.25f + beat * .42f));
        }

        private void DrawChargeHighlights(Vector3 center, Vector2 direction, Vector2 side, float radius,
            float phase, float seal, float compression)
        {
            float power = .34f + seal * .37f + compression * .16f;
            for (int sideIndex = 0; sideIndex < 2; sideIndex++)
            {
                float angle = phase + sideIndex * Mathf.PI;
                for (int segment = 0; segment < 4; segment++)
                {
                    float a = angle - segment * .125f;
                    Vector3 point = RingPoint(center, direction, side, radius, a);
                    Pixel(point, RingPixelSize, Core, power * (1f - segment * .21f));
                }
                Vector3 spark = RingPoint(center, direction, side, radius + .045f * (1f - compression), angle);
                Pixel(spark, .023f, Core, power);
            }
        }

        private void DrawIntake(Vector3 focus, Vector2 direction, float progress, float pull)
        {
            Vector2 side = Vector2.Perpendicular(direction);
            float reach = Mathf.Lerp(.79f, .14f, pull);
            float flow = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0f, .18f, progress)) * (1f - pull * .87f);
            for (int i = 0; i < 23; i++)
            {
                float phase = Mathf.Repeat(progress * 2.2f + i * .38197f, 1f);
                float spread = (1f - phase) * reach;
                float lateral = Mathf.Sin(i * 2.39996f) * spread;
                float arc = Mathf.Sin(phase * Mathf.PI) * Mathf.Sin(i * 1.17f + phase * 3.3f) * reach * .27f;
                Vector3 point = focus + (Vector3)(direction * spread + side * (lateral * .7f + arc));
                float opacity = Mathf.Sin(phase * Mathf.PI) * flow;
                float size = (i % 3 == 0 ? .061f : .034f) * Mathf.Lerp(.74f, 1.10f, phase);
                Pixel(point, size, Color.Lerp(energyColor, Core, phase * phase * .65f), opacity);
            }
        }

        internal void Launch(Vector3 muzzle, Vector2 aimDirection, float aimDistance, Ship owner, TargetSelector targetSelector,
            float amount, float speedMultiplier, AttackImpactType impact, bool visualOnly,
            float delaySeconds = 0f, bool isEcho = false)
        {
            heading = aimDirection;
            origin = muzzle + (Vector3)heading * ReleaseOffset;
            endDistance = Mathf.Max(0f, aimDistance - ReleaseOffset) + travelPastTarget;
            flightSpeed = speed * Mathf.Max(.1f, speedMultiplier);
            source = owner;
            sourceGeneration = owner.SpawnGeneration;
            selector = targetSelector;
            damage = amount;
            impactType = impact;
            distance = 0f;
            battleCleared |= visualOnly;
            flying = true;
            launchDelay = delaySeconds;
            echo = isEcho;
            if (launchDelay <= 0f) DrawFlight(0f);
        }

        private void Update()
        {
            if (discard) { Release(); return; }
            if (!flying) return;
            float elapsed = Time.deltaTime;
            if (launchDelay > 0f)
            {
                launchDelay -= elapsed;
                if (launchDelay > 0f) return;
                elapsed = -launchDelay;
            }

            flightAge += elapsed;

            if (distance >= endDistance && dissolveAge > 0f)
            {
                float fade = Mathf.Clamp01(dissolveAge / dissolveSeconds);
                DrawFlight(distance, 1f - fade);
                dissolveAge += Time.deltaTime;
                if (fade >= 1f) Release();
                return;
            }

            float next = Mathf.Min(endDistance, distance + flightSpeed * elapsed);
            if (!battleCleared) FindContacts(distance, next);
            else contacts.Clear();
            distance = next;
            foreach (var contact in contacts)
            {
                if (discard || battleCleared) break;
                if (contact.Enemy == null || contact.Enemy.IsDead ||
                    contact.Enemy.SpawnGeneration != contact.Generation) continue;
                ApplyHit(contact.Enemy, contact.Point, contact.Progress);
            }
            DrawFlight(distance);
            if (discard) Release();
            else if (distance >= endDistance) dissolveAge = Mathf.Max(.0001f, Time.deltaTime);
        }

        private void FindContacts(float from, float to)
        {
            contacts.Clear();
            Vector2 side = new(-heading.y, heading.x);
            foreach (Enemy enemy in selector.BattleOpponents)
            {
                if (!CanContact(selector, enemy)) continue;
                var key = (enemy, enemy.SpawnGeneration);
                if (hit.Contains(key)) continue;

                Vector3 point = HitPoint(enemy);
                Vector2 relative = point - origin;
                float longitudinal = Vector2.Dot(relative, heading);
                float lateral = Vector2.Dot(relative, side);
                float along = Mathf.Clamp(longitudinal, from, to);
                float radius = Radius(Expansion(along));
                if (new Vector2((longitudinal - along) / RingAspect, lateral).sqrMagnitude > radius * radius)
                    continue;

                hit.Add(key);
                contacts.Add((enemy, key.Item2, point, Mathf.Clamp01(along / damageFalloffDistance)));
            }
        }

        internal static Vector3 HitPoint(Ship ship) =>
            ship.GetCompo<ShipProjectileAnchorCompo>() is { } anchors ? anchors.HitPosition : ship.transform.position;

        private static bool CanContact(TargetSelector targets, Enemy enemy) =>
            enemy != null && targets.IsValidProjectileContact(enemy) && !enemy.IsInvincible &&
            (enemy is not SeaCreatureEnemy creature || creature.IsEngaged);

        internal bool TryFindDenseAim(Vector3 muzzle, TargetSelector targets, Vector2 preferred,
            out Vector2 direction, out float aimDistance)
        {
            aimPoints.Clear();
            direction = preferred;
            aimDistance = 0f;
            if (targets == null) return false;

            float reach = 0f;
            foreach (Enemy enemy in targets.BattleOpponents)
            {
                if (!CanContact(targets, enemy)) continue;
                Vector2 offset = HitPoint(enemy) - muzzle;
                if (offset.x <= .001f) continue;
                aimPoints.Add(offset);
                if (targets.IsValidTarget(enemy)) reach = Mathf.Max(reach, offset.magnitude);
            }

            if (reach <= 0f) return false;
            int bestCount = 0;
            float bestError = float.PositiveInfinity;
            float bestTurn = float.PositiveInfinity;
            Vector2 bestDirection = preferred;
            float bestDistance = 0f;
            void Compare(Vector2 heading)
            {
                int count = 0;
                float error = 0f;
                float distance = 0f;
                Vector2 side = Vector2.Perpendicular(heading);
                float length = Mathf.Max(0f, reach - ReleaseOffset) + travelPastTarget;
                foreach (Vector2 point in aimPoints)
                {
                    float ahead = Vector2.Dot(point, heading) - ReleaseOffset;
                    float lateral = Vector2.Dot(point, side);
                    float along = Mathf.Clamp(ahead, 0f, length);
                    float radius = Radius(Expansion(along));
                    float offsetSq = new Vector2((ahead - along) / RingAspect, lateral).sqrMagnitude;
                    if (offsetSq > radius * radius) continue;
                    count++;
                    error += offsetSq / (radius * radius);
                    distance = Mathf.Max(distance, along + ReleaseOffset);
                }

                float turn = 1f - Vector2.Dot(preferred, heading);
                if (count < bestCount ||
                    (count == bestCount && (error > bestError + .001f ||
                    (Mathf.Abs(error - bestError) <= .001f && turn >= bestTurn)))) return;
                bestCount = count;
                bestError = error;
                bestTurn = turn;
                bestDirection = heading;
                bestDistance = Mathf.Min(reach, distance);
            }

            // Check intermediate angles as well as the direct line to each enemy.
            for (int degrees = -87; degrees <= 87; degrees += 3)
            {
                float radians = degrees * Mathf.Deg2Rad;
                Compare(new Vector2(Mathf.Cos(radians), Mathf.Sin(radians)));
            }
            foreach (Vector2 point in aimPoints) Compare(point.normalized);
            if (bestCount == 0) return false;
            direction = bestDirection;
            aimDistance = bestDistance;
            return true;
        }

        private void ApplyHit(Enemy target, Vector3 point, float progress)
        {
            var health = target.GetCompo<EntityHealth>();
            if (health == null) return;
            float proximity = Mathf.Pow(1f - progress, damageFalloffPower);
            float amount = damage * Mathf.Lerp(minimumDamageMultiplier, closeDamageMultiplier, proximity);
            bool hasSource = source != null && source.SpawnGeneration == sourceGeneration;
            var shot = new ProjectileLaunchData(target, origin, point, point, ProjectileFlightData.Default,
                amount, ProjectileHitMode.Guaranteed, impactType: impactType, source: hasSource ? source : null,
                triggersFruitPassive: hasSource && !echo);
            var constellation = ConstellationBattle.Current;
            float before = health.CurrentHealth;
            health.ApplyDamage(hasSource && constellation != null ? constellation.ModifyHit(shot, target, amount) : amount, point);
            if (health.CurrentHealth >= before) return;
            if (!echo && !target.IsDead && target is not SB.Scripts.Boss.Kraken.KrakenPartEnemy)
                target.transform.position += Vector3.right * (knockbackDistance * Mathf.Lerp(1f, .65f, progress));
            sparks.Add((point, flightAge));
            AttackImpactFeedback.ReportHit(impactType);
            if (!hasSource || echo) return;
            constellation?.RecordHit(shot, target);
            CommanderSkillManager.PassiveManager?.OnPassiveShotHit(shot, target, point, before - health.CurrentHealth);
        }

        private float Expansion(float travelled) => Mathf.Clamp01(travelled / spreadDistance);
        private float Radius(float progress) => Mathf.Lerp(startRadius, Mathf.Max(startRadius, maximumRadius), progress);
        private static float RingScale(int index) => 1f - index * .055f;

        private void DrawFlight(float travelled, float fade = 1f)
        {
            BeginMesh();
            float expansion = Expansion(travelled);
            float spacing = Mathf.Lerp(CompressedSpacing, .21f, expansion);
            for (int i = RingCount - 1; i >= 0; i--)
            {
                float ringDistance = travelled - i * spacing;
                float progress = Expansion(ringDistance);
                float opacity = Mathf.Lerp(.76f, minimumOpacity, Mathf.Pow(progress, .72f)) * (1f - i * .14f) * fade;
                Vector3 center = origin + (Vector3)heading * ringDistance;
                float radius = Radius(progress) * RingScale(i);
                float phase = flightAge * 20f - i * 1.7f;
                float wobble = Mathf.Lerp(.13f, .055f, progress);
                DrawRing(center, heading, radius, Mathf.Lerp(.081f, .047f, progress), opacity, phase,
                    flyingWave: true, wobble: wobble);
                QueueNotes(center, heading, radius, phase, wobble, i, Mathf.Clamp01(opacity * 1.24f));
            }

            DrawRelease();
            DrawHitSparks();
            CommitMesh();
        }

        private void QueueNotes(Vector3 center, Vector2 direction, float radius, float phase, float wobble, int ring, float alpha)
        {
            if (alpha <= .005f) return;
            Vector2 side = Vector2.Perpendicular(direction);
            int count = ring == 0 ? 2 : 1;
            for (int i = 0; i < count; i++)
            {
                int glyph = ring == 0 ? i : ring + 1;
                float sign = (glyph & 1) == 0 ? 1f : -1f;
                float sway = Mathf.Sin(phase * .36f + i);
                float angle = sign * (1.05f + ring * .28f + sway * .21f);
                Vector3 edge = RingPoint(center, direction, side, radius, angle, phase, wobble);
                Vector3 point = edge + (Vector3)(side * (sign * (.19f + .045f * sway)) +
                    direction * (.18f - ring * .22f));
                float cell = glyph == 3 ? .034f : .036f;
                float pulse = .88f + .12f * Mathf.Sin(phase - angle);
                notes.Add((point, cell, glyph, sign > 0f ? NoteLilac : NotePeach, alpha * pulse));
            }
        }

        private void DrawNoteGlyph(Vector3 origin, float cell, int kind, Color ink, float alpha)
        {
            string[] glyph = NoteGlyphs[kind];
            // Trace a dark rim before filling the glyph so it reads over the ring's highlights.
            for (int pass = 0; pass < 2; pass++)
            {
                bool outline = pass == 0;
                for (int y = 0; y < glyph.Length; y++)
                    for (int x = 0; x < glyph[y].Length; x++)
                    {
                        if (glyph[y][x] != '#') continue;
                        Vector3 offset = new Vector3(x - (glyph[y].Length - 1) * .5f,
                            (glyph.Length - 1) * .5f - y) * cell;
                        Pixel(origin + offset, outline ? cell * 1.57f : cell, outline ? NoteOutline : ink, alpha);
                    }
            }
        }

        private void DrawRelease()
        {
            float time = flightAge / releaseEffectSeconds;
            if (time >= 1f) return;
            Vector3 bell = origin + (Vector3)heading * (IntakeOffset - ReleaseOffset);
            Vector2 side = Vector2.Perpendicular(heading);
            float expansion = Mathf.SmoothStep(0f, 1f, time);
            float opacity = 1f - expansion;
            DrawResonance(bell, heading, side, startRadius * .68f, expansion, opacity * .9f);
            DrawSideBurst(bell, side, time);
            for (int i = 0; i < 14; i++)
            {
                float angle = i * 2.39996f;
                float reach = (.11f + .29f * expansion) * (.70f + i % 4 * .12f);
                Vector3 point = bell + (Vector3)(side * (Mathf.Sin(angle) * reach) +
                    heading * (Mathf.Cos(angle) * reach * .35f + .19f * expansion));
                Color tint = i % 3 == 0 ? Core : energyColor;
                Pixel(point, Mathf.Lerp(.048f, .012f, expansion), tint, opacity);
            }
        }

        private void DrawSideBurst(Vector3 bell, Vector2 side, float time)
        {
            for (int band = 0; band < 2; band++)
            {
                float progress = Mathf.Clamp01((time - band * .19f) / (1f - band * .19f));
                if (progress <= 0f || progress >= 1f) continue;
                float move = 1f - (1f - progress) * (1f - progress);
                float power = Mathf.Sin(progress * Mathf.PI) * (1f - band * .30f);
                for (int sign = -1; sign <= 1; sign += 2)
                {
                    Vector3 crest = bell + (Vector3)(heading * (.19f + band * .27f + move * .15f) +
                        side * (sign * (.16f + .63f * move)));
                    for (int pixel = -3; pixel <= 3; pixel++)
                    {
                        float tail = Mathf.Abs(pixel) / 3f;
                        Vector3 point = crest + (Vector3)(heading * (pixel * .047f) -
                            side * (sign * tail * tail * .078f));
                        Pixel(point, RingPixelSize * (1.55f - tail * .58f), Halo, power * .62f);
                        Pixel(point, RingPixelSize * (1.20f - tail * .36f),
                            Color.Lerp(Core, AirTint, tail), power * (1f - tail * .55f));
                    }
                }
            }
        }

        private void DrawResonance(Vector3 center, Vector2 forward, Vector2 side, float radius, float progress, float power)
        {
            if (power <= .005f) return;
            float height = radius + Mathf.Lerp(.027f, .22f, progress);
            Vector3 shift = (Vector3)forward * (.065f + progress * .12f);
            for (int sign = -1; sign <= 1; sign += 2)
            {
                Vector3 crest = center + shift + (Vector3)side * (height * sign);
                Pixel(crest, RingPixelSize * 1.25f, Core, power);
                Pixel(crest - (Vector3)forward * .038f, RingPixelSize * 1.25f, energyColor, power * .74f);
                Pixel(crest - (Vector3)forward * .076f - (Vector3)side * (.027f * sign),
                    RingPixelSize, energyColor, power * .44f);
            }
        }

        private void DrawHitSparks()
        {
            for (int i = sparks.Count - 1; i >= 0; i--)
            {
                var spark = sparks[i];
                float t = (flightAge - spark.Time) / SparkLife;
                if (t >= 1f)
                {
                    sparks.RemoveAt(i);
                    continue;
                }

                for (int ray = 0; ray < 7; ray++)
                {
                    float angle = ray * 2.39996f;
                    Vector3 direction = new(Mathf.Cos(angle), Mathf.Sin(angle));
                    Vector3 point = spark.Point + direction * (.06f + t * (.23f + ray % 3 * .09f));
                    Stroke(point, point + direction * (.14f * (1f - t)), .03f, energyColor, 1f - t);
                    Pixel(point, .043f, Core, 1f - t);
                }
            }
        }

        private void DrawRing(Vector3 center, Vector2 direction, float radius, float width, float power,
            float phase, float coverage = 1f, bool flyingWave = false, float wobble = 0f)
        {
            if (power <= .005f) return;
            ringPixels.Clear();
            Vector2 side = Vector2.Perpendicular(direction);
            float coveredSegments = coverage * Segments;
            int outer = width >= .088f ? 2 : 1;
            for (int i = 0; i < coveredSegments; i++)
            {
                float a = Mathf.PI + i * 2f * Mathf.PI / Segments;
                float b = Mathf.PI + Mathf.Min(i + 1, coveredSegments) * 2f * Mathf.PI / Segments;
                Vector2 start = RingPoint(Vector3.zero, direction, side, radius, a, phase, wobble);
                Vector2 end = RingPoint(Vector3.zero, direction, side, radius, b, phase, wobble);
                if (flyingWave)
                {
                    float ripple = radius * .065f;
                    start += direction * (Mathf.Sin(a * 3f - phase) * ripple);
                    end += direction * (Mathf.Sin(b * 3f - phase) * ripple);
                }
                float face = Mathf.Lerp(.54f, 1f, .5f + .5f * Mathf.Cos(a));
                float shimmer = .5f + .5f * Mathf.Sin(a * 3f - phase);
                float alpha = power * face;
                float crest = flyingWave ? .12f + .40f * shimmer : .3f + .65f * shimmer;
                Color core = Color.Lerp(energyColor, flyingWave ? AirTint : Core, crest);
                int steps = Mathf.Max(1, Mathf.CeilToInt((end - start).magnitude / RingPixelSize * 2f));
                for (int step = 0; step <= steps; step++)
                {
                    Vector2Int cell = Vector2Int.RoundToInt(Vector2.Lerp(start, end, step / (float)steps) / RingPixelSize);
                    PlotRingPixel(cell, 2, core, alpha);
                    for (int axis = 0; axis < 4; axis++)
                    {
                        Vector2Int offset = axis switch
                        {
                            0 => Vector2Int.right,
                            1 => Vector2Int.up,
                            2 => Vector2Int.left,
                            _ => Vector2Int.down
                        };
                        PlotRingPixel(cell + offset, 1, energyColor, alpha * (flyingWave ? .66f : .92f));
                        if (outer == 2) PlotRingPixel(cell + offset * outer, 0, Halo, alpha * .65f);
                    }
                }
            }
            foreach (var pixel in ringPixels)
            {
                Vector3 position = center + new Vector3(pixel.Key.x, pixel.Key.y) * RingPixelSize;
                Pixel(position, RingPixelSize, pixel.Value.Tint, pixel.Value.Opacity);
            }
        }

        private void PlotRingPixel(Vector2Int cell, int band, Color tint, float opacity)
        {
            if (ringPixels.TryGetValue(cell, out var existing) &&
                (existing.Band > band || existing.Band == band && existing.Opacity >= opacity)) return;
            ringPixels[cell] = (band, tint, opacity);
        }

        private static Vector3 RingPoint(Vector3 center, Vector2 forward, Vector2 side, float radius,
            float angle, float phase = 0f, float wobble = 0f)
        {
            float contour = radius * (1f + wobble * Mathf.Sin(angle * 3f - phase));
            return center + (Vector3)(forward * (Mathf.Cos(angle) * RingAspect * contour +
                Mathf.Sin(angle * 2f + phase) * radius * wobble * .40f) + side * (Mathf.Sin(angle) * contour));
        }

        private void BeginMesh()
        {
            worldToMesh = transform.worldToLocalMatrix;
            vertices.Clear();
            colors.Clear();
            indices.Clear();
            notes.Clear();
        }

        private void CommitMesh()
        {
            foreach (var note in notes)
                DrawNoteGlyph(note.Origin, note.Cell, note.Glyph, note.Tint, note.Opacity);
            mesh.Clear(false);
            mesh.SetVertices(vertices);
            mesh.SetColors(colors);
            mesh.SetTriangles(indices, 0);
        }

        private void Stroke(Vector3 from, Vector3 to, float width, Color tint, float opacity)
        {
            Vector2 delta = to - from;
            if (delta.sqrMagnitude < .000001f) return;
            Vector3 side = Vector2.Perpendicular(delta.normalized) * (width * .5f);
            Quad(from - side, from + side, to + side, to - side, tint, opacity);
        }

        private void Pixel(Vector3 point, float size, Color tint, float opacity)
        {
            float half = size * .5f;
            Quad(point + new Vector3(-half, -half), point + new Vector3(-half, half),
                point + new Vector3(half, half), point + new Vector3(half, -half), tint, opacity);
        }

        private void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Color tint, float opacity)
        {
            if (opacity <= .005f) return;
            int index = vertices.Count;
            vertices.Add(worldToMesh.MultiplyPoint3x4(a));
            vertices.Add(worldToMesh.MultiplyPoint3x4(b));
            vertices.Add(worldToMesh.MultiplyPoint3x4(c));
            vertices.Add(worldToMesh.MultiplyPoint3x4(d));
            tint.a = Mathf.Clamp01(tint.a * opacity);
            for (int i = 0; i < 4; i++) colors.Add(tint);
            indices.Add(index); indices.Add(index + 1); indices.Add(index + 2);
            indices.Add(index); indices.Add(index + 2); indices.Add(index + 3);
        }
    }
}

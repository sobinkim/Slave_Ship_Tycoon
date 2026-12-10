using System;
using SB.Core;
using SB.Scripts.Projectiles;
using UnityEngine;
using UnityEngine.Serialization;

namespace SB.Scripts
{
    [DisallowMultipleComponent]
    public sealed class FlyingFishAttack : MonoBehaviour, IInterceptableFlight, IIncomingDamageModifier
    {
        private enum Phase { Idle, Preparing, Flying, Falling }

        [SerializeField] private SeaCreatureEnemy owner;
        [SerializeField] private SeaCreatureSurfacePresentation surface;
        [SerializeField] private SpriteRenderer payloadRenderer;
        [SerializeField] private FlyingFishPayload defaultPayload;
        [SerializeField] private Sprite glideSprite;
        [SerializeField] private Sprite diveSprite;
        [SerializeField] private Sprite scaredSprite;
        [SerializeField] private GameObject splashPrefab;
        [SerializeField] private TrailRenderer[] flightTrails = Array.Empty<TrailRenderer>();
        [SerializeField, Min(.1f)] private float launchRange = 2.8f;
        [SerializeField, Min(0f)] private float peekSeconds = .65f;
        [SerializeField, Min(.05f)] private float preparationSeconds = .32f;
        [SerializeField, Min(0f), FormerlySerializedAs("readyHeadLift")] private float peekLiftDistance = .030f;
        [SerializeField, Min(0f)] private float launchCoilDepth = .022f;
        [SerializeField, Min(.1f)] private float flightSeconds = .70f;
        [SerializeField, Min(.03f)] private float takeoffKickSeconds = .10f;
        [SerializeField, Min(.1f)] private float arcHeight = 1.7f;
        [SerializeField, Range(20f, 70f)] private float takeoffPitch = 52f;
        [SerializeField, Range(30f, 80f)] private float divePitch = 64f;
        [SerializeField, Min(.01f)] private float noseReach = .42f;
        [SerializeField, Min(.01f)] private float contactRadius = .13f;
        [SerializeField, Min(.1f)] private float fallSeconds = .52f;
        [SerializeField, Min(.1f)] private float sinkDepth = 1f;

        private const float ApexProgress = .44f;
        private const float StrikeProgress = .75f;
        private const float TailLoad = .045f;
        private const float TailFlutterHz = 8.2f;
        private const float TailFlutterStrength = .15f;

        private Phase phase;
        private FlyingFishPayload payload;
        private SeaCreatureTarget target;
        private ShipProjectileAnchorCompo targetAnchors;
        private InterceptorProjectile reservation;
        private int targetGeneration, lastAdvanceFrame;
        private Vector3 launch, takeoffHandle, apex, apexHandle, diveHandle, flightEnd;
        private Vector3 fallStart, lastTargetPosition;
        private float age, stepDuration, stepEndFraction, facingSign;
        private float launchWaterY, landingWaterY, waterY, fallPitch, fallDrift, fallLift;
        private float fallStartFlightTime;
        private bool splashed;

        public Ship IntendedTarget => target.Ship;
        public int FlightGeneration => owner != null ? owner.SpawnGeneration : 0;
        public bool IsFlying => this != null && phase == Phase.Flying && owner != null && !owner.IsDead;
        public bool CanBeIntercepted => IsFlying && splashed && reservation == null && IsTargetAlive;
        public Vector3 FlightPosition => transform.position;
        public float RemainingPredictionSeconds => Mathf.Max(0f, flightSeconds - age - PredictionOffset);
        public float LastStepImpactFraction => stepEndFraction;
        private event Action<IInterceptableFlight> FlightEnded;
        event Action<IInterceptableFlight> IInterceptableFlight.FlightEnded
        {
            add => FlightEnded += value;
            remove => FlightEnded -= value;
        }
        internal bool IsCommitted => phase != Phase.Idle;
        internal bool IsFalling => phase == Phase.Falling;
        internal float FallSeconds => fallSeconds;
        private bool IsTargetAlive => target.IsAlive && target.Ship.SpawnGeneration == targetGeneration;
        private float PredictionOffset => lastAdvanceFrame == Time.frameCount ? 0f : Time.deltaTime;
        private Vector3 HullPoint => targetAnchors != null ? targetAnchors.HitPosition : target.Ship.transform.position;
        private float ReadyPitch => -Mathf.Max(surface.FlyingFishPeekPitch, Mathf.Min(68f, takeoffPitch + 16f));

        float IIncomingDamageModifier.ModifyIncomingDamage(float incomingDamage) => 0f;

        public void SetPayload(FlyingFishPayload variant)
        {
            if (IsCommitted) return;
            payload = variant != null ? variant : defaultPayload;
            payloadRenderer.sprite = payload != null ? payload.Sprite : null;
            payloadRenderer.transform.localPosition = payload != null ? (Vector3)payload.MountOffset : Vector3.zero;
            payloadRenderer.transform.localScale = Vector3.one * (payload != null ? payload.SpriteScale : 1f);
        }

        internal void ResetForSpawn()
        {
            ResetFlight();
            SetPayload(defaultPayload);
        }

        internal void ResetFlight()
        {
            bool wasFlying = phase == Phase.Flying;
            phase = Phase.Idle;
            if (wasFlying) EndRegistration();
            foreach (TrailRenderer trail in flightTrails)
            {
                if (trail == null) continue;
                trail.emitting = false;
                trail.enabled = false;
                trail.Clear();
            }
            target = default;
            targetAnchors = null;
        }

        private void OnDisable() => ResetFlight();

        internal bool TryPrepare(SeaCreatureTarget candidate, float distance)
        {
            if (payload == null || distance > launchRange) return false;
            target = candidate;
            targetGeneration = target.Ship.SpawnGeneration;
            targetAnchors = target.Ship.GetCompo<ShipProjectileAnchorCompo>();
            facingSign = target.Ship.transform.position.x <= transform.position.x ? 1f : -1f;
            launchWaterY = waterY = surface.WorldWaterY;
            phase = Phase.Preparing;
            age = 0f;
            return true;
        }

        internal void TickAttack(float delta, float flightDelta)
        {
            if (delta <= 0f) return;
            if (phase == Phase.Preparing)
            {
                if (!IsTargetAlive || !owner.CanCommitFlyingFishTarget(target))
                {
                    ResetFlight();
                    return;
                }
                age += delta;
                float peekProgress = Mathf.InverseLerp(0f, peekSeconds, age);
                float peekLift = Mathf.SmoothStep(0f, 1f, peekProgress / .35f)
                    * (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.50f, .95f, peekProgress)));
                float ready = Mathf.Clamp01((age - peekSeconds) / preparationSeconds);
                float tuck = Mathf.SmoothStep(0f, 1f, ready);
                float submerge = Mathf.Max(0f, surface.FlyingFishPeekDepth - peekLiftDistance * peekLift + launchCoilDepth * tuck);
                if (ready < 1f)
                {
                    float pitch = Mathf.Lerp(-surface.FlyingFishPeekPitch, ReadyPitch, tuck) - 10f * peekLift;
                    surface.SetFlightPose(waterY, facingSign, pitch, 1f - tuck * .25f,
                        tuck: Mathf.Max(tuck, .25f * peekLift), tailBend: TailLoad * tuck,
                        submerge: submerge, chargeProgress: ready);
                    return;
                }

                // Transfer the submerged render offset to the flight root without a visible jump.
                Vector3 swimmingPosition = transform.position;
                launch = swimmingPosition + transform.TransformVector(Vector3.down * submerge);
                transform.position = launch;
                surface.SetFlightPose(waterY, facingSign, ReadyPitch, .75f, tuck: 1f, tailBend: TailLoad);
                lastTargetPosition = HullPoint;
                BuildFlightPath(lastTargetPosition, swimmingPosition.y);
                landingWaterY = targetAnchors != null
                    ? Mathf.Min(targetAnchors.WaterImpactPosition.y, lastTargetPosition.y - .10f)
                    : lastTargetPosition.y - .25f;
                age = 0f;
                splashed = false;
                lastAdvanceFrame = Time.frameCount;
                phase = Phase.Flying;
                InterceptableCreatureFlights.Register(this);
                return;
            }

            if (phase == Phase.Flying) AdvanceFlight(flightDelta);
        }

        private void AdvanceFlight(float delta)
        {
            float previousAge = age;
            age += delta;
            lastAdvanceFrame = Time.frameCount;
            stepDuration = delta;
            stepEndFraction = Mathf.Clamp01((flightSeconds - previousAge) / delta);
            float contact = 0f;
            bool hullHit = false;
            if (IsTargetAlive && owner.CanCommitFlyingFishTarget(target))
            {
                var currentHull = HullPoint;
                float lower = Mathf.Clamp01((flightSeconds * StrikeProgress - previousAge) / delta);
                if (lower <= stepEndFraction && age >= flightSeconds * StrikeProgress)
                {
                    float upper = stepEndFraction;
                    Vector3 tipStart = NoseAt(previousAge + delta * lower);
                    Vector3 tipEnd = NoseAt(previousAge + delta * upper);
                    Vector3 hullStart = Vector3.Lerp(lastTargetPosition, currentHull, lower);
                    Vector3 hullEnd = Vector3.Lerp(lastTargetPosition, currentHull, upper);
                    hullHit = FirstContact(tipStart - hullStart, tipEnd - hullEnd, out float fraction);
                    contact = Mathf.Lerp(lower, upper, fraction);
                }
                lastTargetPosition = currentHull;
            }

            if (hullHit) stepEndFraction = contact;
            Vector3 previous = transform.position;
            transform.position = EvaluateLastStepPosition(stepEndFraction);
            float progress = Mathf.Clamp01((previousAge + delta * stepEndFraction) / flightSeconds);
            if (!splashed && transform.position.y >= launchWaterY)
            {
                splashed = true;
                float crossing = Mathf.InverseLerp(previous.y, transform.position.y, launchWaterY);
                float tailX = Mathf.Lerp(previous.x, transform.position.x, crossing) - NoseOffset(FlightPitchAt(progress)).x;
                Splash(new Vector3(tailX, launchWaterY, launch.z));
            }
            waterY = Mathf.Lerp(launchWaterY, landingWaterY, progress);
            if (reservation != null && reservation.TryInterceptStep(previous, transform.position, true)) return;

            if (hullHit)
            {
                BeginFall(PitchAt(progress), .46f * facingSign, .10f);
                owner.ResolveFlyingFishImpact(target, payload, lastTargetPosition, facingSign);
            }
            else if (progress >= 1f)
            {
                BeginFall(PitchAt(1f), -.28f * facingSign, 0f);
                owner.RetireFlyingFish();
            }
            else
            {
                PoseInFlight(progress);
            }
        }

        private float KickDuration => Mathf.Min(takeoffKickSeconds, flightSeconds * ApexProgress * .65f);

        private void PoseInFlight(float progress)
        {
            float elapsed = progress * flightSeconds;
            float kick = Mathf.Clamp01(elapsed / KickDuration);
            // Keep the fins folded until the push off the water is finished.
            owner.SetBodySprite(kick < 1f ? null : progress < .24f || progress >= .62f ? diveSprite : glideSprite);
            float release = Mathf.SmoothStep(0f, 1f, kick * 2.5f);
            float stretch = Mathf.Sin(Mathf.PI * Mathf.InverseLerp(.18f, 1f, kick)) * .24f;
            float tailBend = Mathf.Lerp(TailLoad, -.055f, release) * (1f - Mathf.SmoothStep(0f, 1f, kick));
            surface.SetFlightPose(waterY, facingSign, FlightPitchAt(progress), .75f * (1f - release),
                tuck: 1f - release - stretch, tailBend: tailBend, tailFlutter: FlutterAt(elapsed));
            UpdateFlightTrails(splashed && kick >= 1f);
        }

        private void UpdateFlightTrails(bool airborne)
        {
            foreach (TrailRenderer trail in flightTrails)
            {
                if (trail == null) continue;
                bool emit = airborne && trail.transform.position.y > waterY;
                if (emit && !trail.emitting)
                {
                    trail.Clear();
                    trail.enabled = true;
                }
                trail.emitting = emit;
            }
        }

        private Vector2 FlutterAt(float elapsed, float strength = 1f)
        {
            float onset = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(KickDuration * .55f, KickDuration * 1.35f, elapsed));
            return new Vector2(TailFlutterStrength * onset * strength, elapsed * (2f * Mathf.PI * TailFlutterHz));
        }

        private bool FirstContact(Vector3 start, Vector3 end, out float fraction)
        {
            fraction = 0f;
            Vector2 difference = end - start;
            Vector2 origin = start;
            float c = origin.sqrMagnitude - contactRadius * contactRadius;
            if (c <= 0f) return true;
            float a = difference.sqrMagnitude;
            if (a < .000001f) return false;
            float b = Vector2.Dot(origin, difference);
            float discriminant = b * b - a * c;
            if (discriminant < 0f) return false;
            fraction = (-b - Mathf.Sqrt(discriminant)) / a;
            return fraction >= 0f && fraction <= 1f;
        }

        private void BuildFlightPath(Vector3 hull, float swimmingY)
        {
            flightEnd = hull - NoseOffset(divePitch);
            float horizontal = flightEnd.x - launch.x;
            apex = Vector3.Lerp(launch, flightEnd, .44f);
            apex.y = Mathf.Max(swimmingY, flightEnd.y) + arcHeight;
            apexHandle = Vector3.right * (horizontal * .14f);

            Vector3 launchDirection = NoseOffset(-takeoffPitch).normalized;
            takeoffHandle = launch + launchDirection * (Mathf.Abs(horizontal) * .24f /
                Mathf.Cos(takeoffPitch * Mathf.Deg2Rad));
            Vector3 impactDirection = NoseOffset(divePitch).normalized;
            float diveLead = Mathf.Min((apex.y - flightEnd.y) * .78f / Mathf.Sin(divePitch * Mathf.Deg2Rad),
                Mathf.Abs(horizontal) * .34f / Mathf.Cos(divePitch * Mathf.Deg2Rad));
            diveHandle = flightEnd - impactDirection * diveLead;
        }

        private Vector3 Evaluate(float elapsed) => SamplePath(elapsed / flightSeconds, out _);

        private Vector3 SamplePath(float progress, out Vector3 tangent)
        {
            float t = Mathf.Clamp01(progress);
            if (t < ApexProgress)
            {
                float ascent = t / ApexProgress;
                float remainingKick = 1f - Mathf.Clamp01(t * flightSeconds / KickDuration);
                // Ease into the kick, then meet the original ascent with matching velocity.
                ascent *= 1f - .72f * remainingKick * remainingKick;
                return Cubic(launch, takeoffHandle, apex - apexHandle, apex, ascent, out tangent);
            }

            // Match horizontal velocity at the join even though ascent and descent use different durations.
            var exitHandle = apex + apexHandle * ((1f - ApexProgress) / ApexProgress);
            return Cubic(apex, exitHandle, diveHandle, flightEnd,
                (t - ApexProgress) / (1f - ApexProgress), out tangent);
        }

        private static Vector3 Cubic(Vector3 start, Vector3 first, Vector3 second, Vector3 end, float t, out Vector3 tangent)
        {
            float u = 1f - t;
            tangent = u * u * (first - start) + 2f * u * t * (second - first) + t * t * (end - second);
            return u * u * u * start + 3f * u * u * t * first + 3f * u * t * t * second + t * t * t * end;
        }

        private float PitchAt(float progress)
        {
            SamplePath(progress, out Vector3 tangent);
            return PitchFromTangent(tangent);
        }

        private float FlightPitchAt(float progress)
        {
            float pitch = PitchAt(progress);
            if (progress < ApexProgress)
            {
                // Let the body level as the fins open, ahead of the change in travel direction.
                float level = Mathf.InverseLerp(.24f, ApexProgress, progress);
                pitch *= 1f - Mathf.SmoothStep(0f, 1f, level);
            }
            return Mathf.SmoothStep(ReadyPitch, pitch, progress * flightSeconds / KickDuration);
        }

        private float PitchFromTangent(Vector3 tangent) =>
            Mathf.Clamp(Mathf.Atan2(-tangent.y, Mathf.Abs(tangent.x)) * Mathf.Rad2Deg, -takeoffPitch, divePitch);

        private Vector3 NoseOffset(float pitch) =>
            Quaternion.Euler(0f, 0f, pitch * facingSign) * (Vector3.left * (noseReach * facingSign));

        private Vector3 NoseAt(float elapsed)
        {
            var position = SamplePath(elapsed / flightSeconds, out Vector3 tangent);
            return position + NoseOffset(PitchFromTangent(tangent));
        }

        public bool TryPredictPosition(float secondsFromNow, out Vector3 position)
        {
            position = FlightPosition;
            if (!IsFlying || secondsFromNow < 0f || secondsFromNow > RemainingPredictionSeconds) return false;
            position = Evaluate(age + PredictionOffset + secondsFromNow);
            return true;
        }

        public Vector3 EvaluateLastStepPosition(float fraction) => Evaluate(age - stepDuration + stepDuration * fraction);

        public bool TryReserveInterception(InterceptorProjectile interceptor)
        {
            if (interceptor == null || !CanBeIntercepted) return false;
            reservation = interceptor;
            return true;
        }

        public void ReleaseInterceptionReservation(InterceptorProjectile interceptor)
        {
            if (reservation == interceptor) reservation = null;
        }

        public bool TryIntercept(InterceptorProjectile interceptor, int generation, Vector3 targetPosition)
        {
            if (!IsFlying || generation != FlightGeneration || reservation != interceptor) return false;
            transform.position = targetPosition;
            waterY = Mathf.Lerp(launchWaterY, landingWaterY, age / flightSeconds);
            BeginFall(FlightPitchAt(age / flightSeconds), .23f * facingSign, 0f);
            owner.RetireFlyingFish();
            return true;
        }

        internal void FallOnDefeat()
        {
            if (phase == Phase.Flying) BeginFall(FlightPitchAt(age / flightSeconds), -.20f * facingSign, 0f);
        }

        private void BeginFall(float pitch, float drift, float lift)
        {
            phase = Phase.Falling;
            UpdateFlightTrails(false);
            EndRegistration();
            fallStart = transform.position;
            fallPitch = pitch;
            fallDrift = drift;
            fallLift = lift;
            fallStartFlightTime = Mathf.Min(age, flightSeconds);
            age = 0f;
            splashed = false;
            owner.SetBodySprite(scaredSprite);
            surface.SetFlightPose(waterY, facingSign, pitch, 0f, tailFlutter: FlutterAt(fallStartFlightTime));
        }

        internal void TickFall(float delta)
        {
            age += delta;
            float t = Mathf.Clamp01(age / fallSeconds);
            float drift = t * (2f - t);
            transform.position = fallStart + new Vector3(fallDrift * drift,
                (waterY - sinkDepth - fallStart.y) * t * t + fallLift * Mathf.Sin(Mathf.PI * t), 0f);
            float flutterFade = 1f - Mathf.SmoothStep(0f, 1f, t);
            surface.SetFlightPose(waterY, facingSign, Mathf.SmoothStep(fallPitch, 62f, t), 0f,
                tailFlutter: FlutterAt(fallStartFlightTime + age, flutterFade));
            if (splashed || transform.position.y > waterY) return;
            splashed = true;
            Splash(new Vector3(transform.position.x, waterY, transform.position.z));
        }

        private void EndRegistration()
        {
            InterceptableCreatureFlights.Unregister(this);
            reservation = null;
            FlightEnded?.Invoke(this);
        }

        private void Splash(Vector3 position)
        {
            if (splashPrefab != null && PoolingManager.Instance != null)
                PoolingManager.Instance.Get(splashPrefab, position, Quaternion.identity);
        }
    }
}

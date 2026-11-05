using System.Collections.Generic;
using SB.Core;
using SB.Scripts.AttackCompo;
using SB.Scripts.Projectiles;
using UnityEngine;

namespace SB.Scripts
{
    public enum SeaCreatureKind { Swarmer, Charger, Cannonfish, Urchin, Sailfish, Marlin, Puffer }
    public enum SeaCreatureState { Swimming, Biting, WindingUp, Charging, Recovering, Dying, Cruising, Entering }

    internal readonly struct SeaCreatureTarget
    {
        public readonly Ship Ship;
        public readonly EntityHealth Health;
        public bool IsAlive => Ship != null && Ship.isActiveAndEnabled && !Ship.IsDead;
        public SeaCreatureTarget(Ship ship)
        {
            Ship = ship;
            Health = ship.GetCompo<EntityHealth>();
        }
    }

    public sealed class SeaCreatureEnemy : Enemy
    {
        [Header("Creature")]
        [SerializeField] private SeaCreatureKind kind;
        [SerializeField] private AttackImpactType impactType;
        [SerializeField] private Transform visual;
        [SerializeField] private SpriteRenderer bodyRenderer;
        [SerializeField] private SeaCreatureSurfacePresentation surfacePresentation;
        [SerializeField, Tooltip("원본 그림의 머리가 오른쪽을 향할 때 켭니다.")]
        private bool artFacesRight;
        [SerializeField, Min(0f), Tooltip("조우 전에는 항로 위에 머무릅니다. 이 값은 그 자리에서 움직이는 유영 폭입니다.")]
        private float idleDriftAmplitude = 0.025f;
        [SerializeField, Min(0f), Tooltip("첫 조우 전 항로를 향해 천천히 다가오는 속도입니다. 기존 수면 물살도 이동에 반응합니다.")]
        private float encounterDriftSpeed = 0.35f;
        [SerializeField, Min(1f)] private float maxHealth = 20f;

        [Header("Swimming and bite")]
        [SerializeField, Min(0.01f)] private float swimSpeed = 1.15f;
        [SerializeField, Min(0.01f)] private float bodyRadius = 0.22f;
        [SerializeField, Min(0.01f)] private float biteRange = 0.65f;
        [SerializeField, Min(0f)] private float biteDamage = 3f;
        [SerializeField, Min(0.1f)] private float biteIntervalSeconds = 1.1f;
        [SerializeField, Min(0.1f)] private float biteDurationSeconds = 0.42f;
        [SerializeField, Range(0f, 1f)] private float biteHitProgress = 0.55f;
        [SerializeField, Min(0f)] private float swimWeave = 0.18f;
        [SerializeField, Min(0.01f)] private float swimCyclesPerSecond = 1.5f;
        [SerializeField, Min(0f)] private float separationStrength = 1f;
        [SerializeField, Min(0f)] private float hitStunSeconds = 0.07f;
        [SerializeField, Min(0f)] private float hitKnockback = 0.09f;

        [Header("Charger")]
        [SerializeField, Min(0.1f)] private float chargeStartRange = 3.2f;
        [SerializeField, Min(0.1f)] private float chargeWindupSeconds = 0.5f;
        [SerializeField, Min(0.1f)] private float chargeSpeed = 5.5f;
        [SerializeField, Min(0.1f)] private float maximumChargeDistance = 3.6f;
        [SerializeField, Min(0f)] private float chargeDamage = 11f;
        [SerializeField, Min(0.1f)] private float chargeCooldownSeconds = 4f;
        [SerializeField, Min(0.01f)] private float chargeRecoverySeconds = 0.65f;
        [SerializeField, Min(0.01f)] private float shipContactRadius = 0.35f;

        [Header("Marlin")]
        [SerializeField, Min(0.1f)] private float runUpDistance = 1.25f;
        [SerializeField, Min(0f)] private float lanceReach = 0.65f;
        [SerializeField, Min(1f)] private float chargeDamageMultiplier = 2f;

        [Header("Puffer")]
        [SerializeField] private TimedPoolEffect pufferBurstEffect;
        [SerializeField, Min(0.1f)] private float pufferBlastRadius = 1.15f;
        [SerializeField, Min(0f)] private float pufferBlastDamage = 16f;
        [SerializeField, Min(0.1f), Tooltip("Seconds between full inflation and bursting.")]
        private float pufferWarningSeconds = 0.55f;
        [SerializeField] private AudioSource pufferWarningAudio;
        [SerializeField] private AudioClip pufferWarningTick;
        internal const float PufferSecondBeat = 0.45f;
        internal const float PufferThirdBeat = 0.77f;
        private float pufferInflation;
        private float pufferApproachRange;
        private float pufferWarningElapsed = -1f;
        private bool pufferBurst;

        [Header("Presentation")]
        [SerializeField] private Sprite extendedSpinesSprite;
        [SerializeField, Min(0f)] private float bobAmplitude = 0.035f;
        [SerializeField, Min(0.01f)] private float deathSeconds = 0.28f;

        [Header("Cannonfish")]
        [SerializeField] private BaseProjectile cannonballPrefab;
        [SerializeField] private Transform muzzle;
        [SerializeField] private ShipMuzzleEffect cannonMuzzleEffect;
        [SerializeField, Min(0.1f)] private float cannonRange = 4.5f;

        private IReadOnlyList<SeaCreatureTarget> fleet;
        private IReadOnlyList<SeaCreatureEnemy> creatures;
        private readonly HashSet<Ship> chargeVictims = new HashSet<Ship>();
        private SeaCreatureTarget target;
        private Vector2 verticalBounds;
        private Vector3 visualBasePosition;
        private Vector3 visualBaseScale;
        private Vector3 chargeDirection;
        private float chargeDistance;
        private float chargeTravelled;
        private float runUpTravelled;
        private Ship runUpTarget;
        private float stateRemaining;
        private float biteCooldown;
        private float chargeCooldown;
        private float staggerRemaining;
        private float targetRefreshRemaining;
        private float swimPhase;
        private float deathElapsed;
        private bool encounterActive;
        private Vector3 encounterPosition;
        private Vector3 previousPosition;
        private bool biteApplied;
        private float hitPulse;
        private float entryDestinationX;
        private float entrySwimSpeed;

        public SeaCreatureKind Kind => kind;
        public SeaCreatureState State { get; private set; }
        public float BodyRadius => bodyRadius;
        public float DeathSeconds => deathSeconds;
        public int ContactHitCount { get; private set; }
        public int ChargeCount { get; private set; }
        public bool IsEngaged { get; private set; }
        private Sprite defaultBodySprite;

        public void SetBodySprite(Sprite sprite)
        {
            if (bodyRenderer == null) return;
            if (defaultBodySprite == null) defaultBodySprite = bodyRenderer.sprite;
            Sprite source = sprite != null ? sprite : defaultBodySprite;
            if (surfacePresentation != null) surfacePresentation.SetBodySprite(source);
            else bodyRenderer.sprite = source;
        }

        public float VisualHalfWidth => bodyRenderer != null && bodyRenderer.sprite != null
            ? bodyRenderer.sprite.bounds.extents.x * Mathf.Abs(bodyRenderer.transform.lossyScale.x) : bodyRadius;
        private float AttackRange => kind == SeaCreatureKind.Cannonfish ? cannonRange : biteRange;

        protected override void InitializeComponents()
        {
            base.InitializeComponents();
            if (visual != null)
            {
                visualBasePosition = visual.localPosition;
                visualBaseScale = visual.localScale;
            }
            OnHitEvent.AddListener(HandleHit);
        }

        public override void OnSpawnedFromPool()
        {
            base.OnSpawnedFromPool();
            _shipStatCompo.SetBaseValue(_shipStatCompo.GetCommonStatSO(ShipCommonStatType.Health), maxHealth);
            _healthCompo.ResetHealth();
            State = SeaCreatureState.Cruising;
            target = default;
            encounterActive = false;
            IsEngaged = false;
            biteCooldown = 0f;
            chargeCooldown = 0f;
            staggerRemaining = 0f;
            targetRefreshRemaining = 0f;
            deathElapsed = 0f;
            hitPulse = 0f;
            entryDestinationX = 0f;
            entrySwimSpeed = 0f;
            swimPhase = Random.Range(0f, Mathf.PI * 2f);
            ContactHitCount = 0;
            ChargeCount = 0;
            chargeVictims.Clear();
            pufferInflation = 0f;
            pufferApproachRange = 0f;
            pufferWarningElapsed = -1f;
            if (pufferWarningAudio != null) pufferWarningAudio.Stop();
            pufferBurst = false;
            ResetRunUp();
            SetBodySprite(null);
            if (bodyRenderer != null)
            {
                bodyRenderer.enabled = true;
                bodyRenderer.color = Color.white;
            }
            ResetVisual();
            surfacePresentation?.ResetPresentation(Vector2.left);
        }

        internal void BeginEncounter(IReadOnlyList<SeaCreatureTarget> playerFleet,
            IReadOnlyList<SeaCreatureEnemy> reservedCreatures, Vector2 yBounds, bool engageImmediately = false,
            Color? seaColor = null)
        {
            fleet = playerFleet;
            creatures = reservedCreatures;
            verticalBounds = yBounds;
            surfacePresentation?.SetSeaColor(seaColor);
            encounterActive = true;
            encounterPosition = transform.position;
            previousPosition = transform.position;
            for (int i = 0; i < reservedCreatures.Count; i++)
            {
                if (reservedCreatures[i] != this) continue;
                int sortingOffset = (i + 1) * 8;
                surfacePresentation?.SetSortingOffset(sortingOffset);
                break;
            }
            if (engageImmediately) Engage();
            UpdateVisual();
        }

        public void Engage()
        {
            if (IsDead || !encounterActive) return;
            IsEngaged = true;
            target = SelectTarget();
            State = SeaCreatureState.Swimming;
            targetRefreshRemaining = 0f;
        }

        public void BeginReinforcementEntry(float viewportRightX, float speed)
        {
            if (IsDead || !encounterActive) return;
            IsEngaged = false;
            State = SeaCreatureState.Entering;
            entryDestinationX = viewportRightX - VisualHalfWidth;
            entrySwimSpeed = Mathf.Max(0.1f, speed);
            UpdateVisual();
        }

        public void BeginDying()
        {
            State = SeaCreatureState.Dying;
            deathElapsed = 0f;
        }

        protected override void Update()
        {
            if (!encounterActive)
                return;

            float delta = Time.deltaTime;
            if (IsDead)
            {
                deathElapsed += delta;
                float fade = Mathf.Clamp01(deathElapsed / deathSeconds);
                if (surfacePresentation != null)
                {
                    surfacePresentation.TickPresentation(State, delta, swimPhase,
                        Vector2.zero, Vector2.left, fade, kind: kind, pufferInflation: pufferInflation);
                }
                else if (visual != null)
                {
                    visual.localPosition = visualBasePosition + Vector3.down * (fade * 0.18f);
                    visual.localScale = visualBaseScale * (1f - fade * 0.35f);
                }
                if (surfacePresentation == null && bodyRenderer != null) bodyRenderer.color = new Color(1f, 1f, 1f, 1f - fade);
                if (pufferBurst && bodyRenderer != null) bodyRenderer.enabled = false;
                return;
            }

            biteCooldown -= delta;
            chargeCooldown -= delta;
            staggerRemaining -= delta;
            targetRefreshRemaining -= delta;
            if (pufferWarningElapsed >= 0f)
            {
                float previous = pufferWarningElapsed / pufferWarningSeconds;
                pufferWarningElapsed += delta;
                if (pufferWarningElapsed >= pufferWarningSeconds) BurstPuffer();
                else
                {
                    float next = pufferWarningElapsed / pufferWarningSeconds;
                    if (previous < PufferThirdBeat && next >= PufferThirdBeat) PlayPufferTick(1.15f);
                    else if (previous < PufferSecondBeat && next >= PufferSecondBeat) PlayPufferTick(1f);
                    UpdateVisual();
                }
                return;
            }
            if (State != SeaCreatureState.WindingUp && State != SeaCreatureState.Charging && State != SeaCreatureState.Biting &&
                (!target.IsAlive || targetRefreshRemaining <= 0f))
            {
                target = SelectTarget();
                targetRefreshRemaining = 0.3f;
            }

            switch (State)
            {
                case SeaCreatureState.Entering:
                    Vector3 entryPosition = transform.position;
                    entryPosition.x = Mathf.MoveTowards(entryPosition.x, entryDestinationX, entrySwimSpeed * delta);
                    transform.position = entryPosition;
                    if (Mathf.Approximately(entryPosition.x, entryDestinationX)) Engage();
                    break;
                case SeaCreatureState.Cruising:
                    encounterPosition += Vector3.left * (encounterDriftSpeed * delta);
                    transform.position = encounterPosition + Vector3.up * (Mathf.Sin(Time.time + swimPhase) * idleDriftAmplitude);
                    break;
                case SeaCreatureState.WindingUp:
                    stateRemaining -= delta;
                    if (stateRemaining <= 0f)
                    {
                        if (kind == SeaCreatureKind.Marlin && !PrepareMarlinLaunch())
                        {
                            EndCharge();
                            break;
                        }
                        State = SeaCreatureState.Charging;
                    }
                    break;
                case SeaCreatureState.Charging:
                    AdvanceCharge(delta);
                    break;
                case SeaCreatureState.Biting:
                    stateRemaining -= delta;
                    if (!biteApplied && 1f - stateRemaining / biteDurationSeconds >= biteHitProgress)
                    {
                        biteApplied = true;
                        ResolveAttack();
                    }
                    if (stateRemaining <= 0f) State = SeaCreatureState.Swimming;
                    break;
                case SeaCreatureState.Recovering:
                    if (kind == SeaCreatureKind.Marlin && staggerRemaining <= 0f)
                    {
                        // Make room for the next run-up while the charge recovers.
                        float retreatStep = runUpDistance * Mathf.Min(delta, stateRemaining) / chargeRecoverySeconds;
                        float retreatDirection = chargeDirection.x < 0f ? 1f : -1f;
                        transform.position += Vector3.right * (retreatDirection * retreatStep);
                    }
                    stateRemaining -= delta;
                    if (stateRemaining <= 0f) State = SeaCreatureState.Swimming;
                    break;
                default:
                    if (target.IsAlive && staggerRemaining <= 0f) SwimOrAttack(delta);
                    break;
            }
            UpdateVisual();
        }

        private SeaCreatureTarget SelectTarget()
        {
            SeaCreatureTarget selected = default;
            float nearest = float.PositiveInfinity;
            bool hasLivingEscort = false;
            foreach (SeaCreatureTarget candidate in fleet)
                hasLivingEscort |= candidate.IsAlive && candidate.Ship.myShipData.ShipType != ShipType.MainShip;
            foreach (SeaCreatureTarget candidate in fleet)
            {
                if (!candidate.IsAlive || candidate.Ship.IsDirectTargetProtected || !IsExposed(candidate)) continue;
                bool isEscort = candidate.Ship.myShipData.ShipType != ShipType.MainShip;
                if (hasLivingEscort && !isEscort) continue;
                float distance = (candidate.Ship.transform.position - transform.position).sqrMagnitude;
                if (distance < nearest)
                {
                    selected = candidate;
                    nearest = distance;
                }
            }
            return selected;
        }

        private void SwimOrAttack(float delta)
        {
            Vector3 toTarget = target.Ship.transform.position - transform.position;
            toTarget.z = 0f;
            float distance = toTarget.magnitude;
            if (kind == SeaCreatureKind.Puffer)
            {
                if (pufferApproachRange <= 0f)
                    pufferApproachRange = Mathf.Max(biteRange + 0.6f, Mathf.Min(chargeStartRange, distance));
                float desiredInflation = Mathf.InverseLerp(pufferApproachRange, biteRange, distance);
                pufferInflation = Mathf.MoveTowards(pufferInflation, Mathf.Max(pufferInflation, desiredInflation), delta * 0.95f);
                if (distance <= biteRange)
                {
                    pufferInflation = Mathf.MoveTowards(pufferInflation, 1f, delta * 4f);
                    if (pufferInflation >= 1f)
                    {
                        pufferWarningElapsed = 0f;
                        PlayPufferTick(0.87f);
                    }
                    return;
                }
            }
            if (kind == SeaCreatureKind.Marlin && runUpTarget != target.Ship)
            {
                runUpTravelled = 0f;
                runUpTarget = target.Ship;
            }
            bool canDash = kind == SeaCreatureKind.Charger || (kind == SeaCreatureKind.Sailfish && distance > biteRange);
            if (canDash && chargeCooldown <= 0f && distance <= chargeStartRange)
            {
                chargeDirection = distance > 0.01f ? toTarget / distance : Vector3.left;
                float desiredTravel = kind == SeaCreatureKind.Sailfish
                    ? distance - biteRange * 0.8f : distance + bodyRadius + shipContactRadius;
                chargeDistance = Mathf.Min(maximumChargeDistance, desiredTravel);
                chargeTravelled = 0f;
                stateRemaining = chargeWindupSeconds;
                chargeVictims.Clear();
                State = SeaCreatureState.WindingUp;
                ChargeCount++;
                return;
            }
            if (kind == SeaCreatureKind.Marlin && distance <= chargeStartRange)
            {
                float launchSpacing = Mathf.Min(chargeStartRange, lanceReach + shipContactRadius + 0.35f);
                if (distance < launchSpacing)
                {
                    // Back away horizontally so the creature can make room even at the vertical bounds.
                    float retreatDirection = toTarget.x > 0f ? -1f : 1f;
                    transform.position += Vector3.right * (retreatDirection * swimSpeed * delta);
                    return;
                }
                if (chargeCooldown > 0f) return;
                if (runUpTravelled >= runUpDistance || distance <= launchSpacing + 0.15f)
                {
                    chargeDirection = toTarget / distance;
                    chargeVictims.Clear();
                    ResetRunUp();
                    stateRemaining = chargeWindupSeconds;
                    State = SeaCreatureState.WindingUp;
                    return;
                }
            }
            if (kind != SeaCreatureKind.Marlin && kind != SeaCreatureKind.Puffer && distance <= AttackRange)
            {
                ResetRunUp();
                Vector3 spacing = SeparationVelocity();
                transform.position += spacing * delta;
                if (biteCooldown <= 0f)
                {
                    biteCooldown = biteIntervalSeconds;
                    State = SeaCreatureState.Biting;
                    stateRemaining = biteDurationSeconds;
                    biteApplied = false;
                }
                return;
            }

            Vector3 direction = toTarget.normalized;
            Vector3 perpendicular = new Vector3(-direction.y, direction.x, 0f);
            float weave = Mathf.Sin(Time.time * swimCyclesPerSecond * Mathf.PI * 2f + swimPhase) * swimWeave;
            Vector3 velocity = direction * swimSpeed + perpendicular * weave + SeparationVelocity();
            Vector3 next = transform.position + velocity * delta;
            next.y = Mathf.Clamp(next.y, verticalBounds.x, verticalBounds.y);
            if (kind == SeaCreatureKind.Marlin)
                runUpTravelled = Mathf.Min(runUpDistance, runUpTravelled +
                    Mathf.Max(0f, Vector3.Dot(next - transform.position, direction)));
            transform.position = next;
        }

        private void ResolveAttack()
        {
            float reach = AttackRange + shipContactRadius;
            if (!target.IsAlive || !IsExposed(target) ||
                (target.Ship.transform.position - transform.position).sqrMagnitude > reach * reach)
                return;

            if (kind == SeaCreatureKind.Cannonfish)
            {
                FireCannonball();
                return;
            }

            if (ApplyContactDamage(target, biteDamage)) AttackImpactFeedback.ReportHit(impactType);
            ContactHitCount++;
        }

        private void FireCannonball()
        {
            if (cannonballPrefab == null || muzzle == null || PoolingManager.Instance == null)
                return;

            Vector3 origin = muzzle.position;
            ShipProjectileAnchorCompo anchors = target.Ship.GetCompo<ShipProjectileAnchorCompo>();
            Vector3 hit = anchors != null ? anchors.HitPosition : target.Ship.transform.position;
            Vector3 splash = anchors != null ? anchors.WaterImpactPosition : hit + Vector3.down * 0.25f;
            BaseProjectile projectile = PoolingManager.Instance.Get(cannonballPrefab, origin, Quaternion.identity);
            if (projectile == null) return;

            ProjectileFlightData flight = ProjectileFlightData.Default;
            flight.ArcHeight = 0.25f;
            projectile.Launch(new ProjectileLaunchData(target.Ship, origin, hit, splash, flight,
                biteDamage, hitChanceMultiplier: OutgoingHitChanceMultiplier, impactType: impactType));
            surfacePresentation?.PlayCannonRecoil();
            if (cannonMuzzleEffect != null)
            {
                ShipMuzzleEffect effect = PoolingManager.Instance.Get(cannonMuzzleEffect, origin, Quaternion.identity);
                if (effect != null) effect.Play(muzzle, hit - origin, 1.25f);
            }
        }

        private Vector3 SeparationVelocity()
        {
            Vector3 separation = Vector3.zero;
            foreach (SeaCreatureEnemy other in creatures)
            {
                if (other == this || other == null || !other.isActiveAndEnabled || other.IsDead) continue;
                Vector3 offset = transform.position - other.transform.position;
                float distance = offset.magnitude;
                float spacing = bodyRadius + other.bodyRadius;
                if (distance >= spacing) continue;
                Vector3 direction = distance > 0.001f ? offset / distance :
                    GetInstanceID() < other.GetInstanceID() ? Vector3.up : Vector3.down;
                separation += direction * (1f - distance / spacing);
            }
            return Vector3.ClampMagnitude(separation, 1f) * separationStrength;
        }

        private bool PrepareMarlinLaunch()
        {
            if (!target.IsAlive || target.Ship.IsDirectTargetProtected) return false;
            Vector2 toTarget = target.Ship.transform.position - transform.position;
            float distance = toTarget.magnitude;
            if (distance <= Mathf.Max(0.001f, lanceReach - shipContactRadius) ||
                distance > maximumChargeDistance + lanceReach) return false;
            chargeDirection = toTarget / distance;
            chargeDistance = Mathf.Min(maximumChargeDistance, distance + shipContactRadius);
            chargeTravelled = 0f;
            ChargeCount++;
            return true;
        }

        private void AdvanceCharge(float delta)
        {
            Vector3 previous = transform.position;
            float step = Mathf.Min(chargeSpeed * delta, chargeDistance - chargeTravelled);
            transform.position += chargeDirection * step;
            chargeTravelled += step;
            SeaCreatureTarget firstHit = default;
            float firstProgress = float.PositiveInfinity;
            foreach (SeaCreatureTarget candidate in fleet)
            {
                if (!candidate.IsAlive || chargeVictims.Contains(candidate.Ship)) continue;
                Vector3 segment = transform.position - previous;
                if (kind == SeaCreatureKind.Marlin)
                {
                    if (candidate.Ship.IsDirectTargetProtected) continue;
                    if (candidate.Ship.myShipData.ShipType == ShipType.MainShip && !CanHitMainShip()) continue;
                    Vector2 fromLance = (Vector2)(previous + chargeDirection * lanceReach) -
                        (Vector2)candidate.Ship.transform.position;
                    float along = Vector2.Dot(fromLance, chargeDirection);
                    float radiusSquared = shipContactRadius * shipContactRadius;
                    float perpendicularSquared = fromLance.sqrMagnitude - along * along;
                    if (perpendicularSquared > radiusSquared) continue;
                    float halfChord = Mathf.Sqrt(radiusSquared - perpendicularSquared);
                    float entryDistance = -along - halfChord;
                    if (along > halfChord || entryDistance > step) continue;
                    float entryProgress = step > 0f ? Mathf.Max(0f, entryDistance) / step : 0f;
                    if (entryProgress < firstProgress)
                    {
                        firstProgress = entryProgress;
                        firstHit = candidate;
                    }
                    continue;
                }
                float progress = segment.sqrMagnitude > 0f
                    ? Mathf.Clamp01(Vector3.Dot(candidate.Ship.transform.position - previous, segment) / segment.sqrMagnitude) : 0f;
                float radius = bodyRadius + shipContactRadius;
                float missSquared = (previous + segment * progress - candidate.Ship.transform.position).sqrMagnitude;
                if (missSquared > radius * radius) continue;
                float entry = segment.magnitude > 0.001f
                    ? Mathf.Clamp01(progress - Mathf.Sqrt(radius * radius - missSquared) / segment.magnitude) : 0f;
                if (entry < firstProgress) { firstProgress = entry; firstHit = candidate; }
            }
            if (firstHit.IsAlive)
            {
                transform.position = Vector3.Lerp(previous, transform.position, firstProgress);
                chargeVictims.Add(firstHit.Ship);
                if (kind == SeaCreatureKind.Charger)
                {
                    if (ApplyContactDamage(firstHit, chargeDamage)) AttackImpactFeedback.ReportHit(impactType);
                    ContactHitCount++;
                }
                else if (kind == SeaCreatureKind.Marlin)
                {
                    if (ApplyContactDamage(firstHit, biteDamage * chargeDamageMultiplier))
                        AttackImpactFeedback.ReportHit(impactType);
                    ContactHitCount++;
                }
                chargeTravelled = chargeDistance;
            }
            if (chargeTravelled >= chargeDistance)
            {
                EndCharge();
            }
        }

        private void EndCharge()
        {
            State = SeaCreatureState.Recovering;
            stateRemaining = chargeRecoverySeconds;
            chargeCooldown = chargeCooldownSeconds;
            encounterPosition = transform.position;
        }

        private void ResetRunUp()
        {
            runUpTravelled = 0f;
            runUpTarget = null;
        }

        private void UpdateVisual()
        {
            if (kind == SeaCreatureKind.Urchin && extendedSpinesSprite != null)
                SetBodySprite(State == SeaCreatureState.Biting && biteApplied ? extendedSpinesSprite : null);

            Vector3 facing = State == SeaCreatureState.Cruising || State == SeaCreatureState.Entering ? Vector3.left
                : State == SeaCreatureState.Charging || State == SeaCreatureState.WindingUp
                ? chargeDirection : target.IsAlive ? target.Ship.transform.position - transform.position : Vector3.left;
            if (surfacePresentation != null)
            {
                float progress = State == SeaCreatureState.WindingUp ? 1f - stateRemaining / chargeWindupSeconds
                    : State == SeaCreatureState.Charging && kind == SeaCreatureKind.Marlin
                        ? chargeTravelled / (chargeSpeed * 0.18f)
                    : State == SeaCreatureState.Biting ? 1f - stateRemaining / biteDurationSeconds
                    : State == SeaCreatureState.Recovering ? 1f - stateRemaining / chargeRecoverySeconds : 0f;
                Vector2 velocity = Time.deltaTime > 0f ? (Vector2)(transform.position - previousPosition) / Time.deltaTime : Vector2.zero;
                surfacePresentation.TickPresentation(State, Time.deltaTime, swimPhase,
                    velocity, facing, Mathf.Clamp01(progress), hitPulse, kind, biteHitProgress, pufferInflation,
                    Mathf.Clamp01(pufferWarningElapsed / pufferWarningSeconds));
                previousPosition = transform.position;
                hitPulse = 0f;
                return;
            }
            if (visual == null) return;
            Vector3 offset = Vector3.up * (Mathf.Sin(Time.time * swimCyclesPerSecond * Mathf.PI * 2f + swimPhase) * bobAmplitude);
            if (State == SeaCreatureState.Biting && target.IsAlive)
                offset += (target.Ship.transform.position - transform.position).normalized * (stateRemaining * 0.5f);
            visual.localPosition = visualBasePosition + offset;
            float squash = State == SeaCreatureState.WindingUp ? 0.8f : 1f;
            visual.localScale = Vector3.Scale(visualBaseScale, new Vector3(1f / squash, squash, 1f));
            if (bodyRenderer != null)
            {
                bodyRenderer.flipX = artFacesRight ? facing.x < 0f : facing.x > 0f;
            }
        }

        private void PlayPufferTick(float pitch)
        {
            if (pufferWarningAudio == null || pufferWarningTick == null) return;
            pufferWarningAudio.pitch = pitch;
            pufferWarningAudio.PlayOneShot(pufferWarningTick);
        }

        private void BurstPuffer()
        {
            if (pufferBurst) return;
            pufferBurst = true;
            if (bodyRenderer != null) bodyRenderer.enabled = false;
            Vector3 center = transform.position;
            if (pufferBurstEffect != null)
                PoolingManager.Instance.Get(pufferBurstEffect, center, Quaternion.identity);
            bool canHitFlagship = CanHitMainShip();
            SeaCreatureTarget flagship = default;
            bool damagedEscort = false;
            foreach (SeaCreatureTarget victim in fleet)
            {
                if (!victim.IsAlive || Vector2.Distance(center, victim.Ship.transform.position) > pufferBlastRadius)
                    continue;
                if (victim.Ship is MainShip)
                {
                    if (canHitFlagship) flagship = victim;
                    continue;
                }
                damagedEscort |= ApplyContactDamage(victim, pufferBlastDamage);
                ContactHitCount++;
            }
            if (damagedEscort) AttackImpactFeedback.ReportHit(impactType);
            if (!IsDead) _healthCompo.Kill();
            if (flagship.IsAlive)
            {
                ContactHitCount++;
                ApplyContactDamage(flagship, pufferBlastDamage);
            }
        }

        private bool ApplyContactDamage(SeaCreatureTarget victim, float damage)
        {
            if (victim.Ship is MainShip mainShip && mainShip.Destruction != null)
            {
                if (!CanHitMainShip()) return false;
                mainShip.Destruction.PlayImpact(mainShip.transform.position);
                mainShip.Destruction.PlayDefeatShake();
                mainShip.Destruction.CompleteDefeat();
                return false; // The flagship defeat already plays its own shake.
            }
            if (victim.Health == null) return false;
            float previousHealth = victim.Health.CurrentHealth;
            victim.Health.ApplyDamage(damage, victim.Ship.transform.position);
            return victim.Health.CurrentHealth < previousHealth;
        }

        private bool CanHitMainShip()
        {
            foreach (SeaCreatureTarget escort in fleet)
                if (escort.IsAlive && escort.Ship.myShipData.ShipType != ShipType.MainShip)
                    return false;
            return true;
        }

        private void HandleHit()
        {
            if (!encounterActive || IsDead) return;
            if (State == SeaCreatureState.Charging)
            {
                if (kind != SeaCreatureKind.Marlin) return;
                EndCharge();
            }
            ResetRunUp();
            staggerRemaining = hitStunSeconds;
            hitPulse = 1f;
            Vector3 away = target.IsAlive ? (transform.position - target.Ship.transform.position).normalized : Vector3.right;
            transform.position += away * hitKnockback;
        }

        private bool IsExposed(SeaCreatureTarget candidate)
        {
            Vector2 from = transform.position;
            Vector2 segment = (Vector2)candidate.Ship.transform.position - from;
            float lengthSquared = segment.sqrMagnitude;
            if (lengthSquared < 0.001f) return true;
            foreach (SeaCreatureTarget blocker in fleet)
            {
                if (!blocker.IsAlive || blocker.Ship == candidate.Ship) continue;
                Vector2 offset = (Vector2)blocker.Ship.transform.position - from;
                float progress = Vector2.Dot(offset, segment) / lengthSquared;
                if (progress <= 0f || progress >= 1f) continue;
                if ((offset - segment * progress).sqrMagnitude <= shipContactRadius * shipContactRadius) return false;
            }
            return true;
        }

        private void ResetVisual()
        {
            if (visual == null) return;
            visual.localPosition = visualBasePosition;
            visual.localScale = visualBaseScale;
        }

        public override void OnDespawnedToPool()
        {
            base.OnDespawnedToPool();
            encounterActive = false;
            IsEngaged = false;
            entryDestinationX = 0f;
            entrySwimSpeed = 0f;
            fleet = null;
            creatures = null;
            ResetRunUp();
            ResetVisual();
            surfacePresentation?.ResetPresentation(Vector2.left);
        }
    }
}

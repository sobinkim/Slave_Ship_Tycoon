using System.Collections.Generic;
using SB.Core;
using SB.Scripts.AttackCompo;
using SB.Scripts.Fleet.Effects;
using SB.Scripts.Projectiles;
using UnityEngine;

namespace SB.Scripts
{
    public enum SeaCreatureKind
    {
        Swarmer, Charger, Cannonfish, Urchin, Sailfish, Marlin, Puffer, FlyingFish,
        Anglerfish, Hammerhead, BombJellyfish, Cormorant
    }
    public enum SeaCreatureState { Swimming, Biting, WindingUp, Charging, Recovering, Dying, Cruising, Entering }

    internal readonly struct SeaCreatureTarget
    {
        public readonly Ship Ship;
        public readonly EntityHealth Health;
        public readonly LanternLure Lantern;
        public bool IsAlive => Ship != null && Ship.isActiveAndEnabled && !Ship.IsDead;
        public SeaCreatureTarget(Ship ship)
        {
            Ship = ship;
            Health = ship.GetCompo<EntityHealth>();
            Lantern = ship.GetComponent<LanternLure>();
        }
    }

    public sealed class SeaCreatureEnemy : Enemy, IIncomingDamageModifier
    {
        [Header("Creature")]
        [SerializeField] private SeaCreatureKind kind;
        [SerializeField] private AttackImpactType impactType;
        [SerializeField] private Transform visual;
        [SerializeField] private SpriteRenderer bodyRenderer;
        [SerializeField] private SeaCreatureSurfacePresentation surfacePresentation;
        [SerializeField] private FlyingFishAttack flyingFish;
        [SerializeField, Tooltip("원본 그림의 머리가 오른쪽을 향할 때 켭니다.")]
        private bool artFacesRight;
        [SerializeField, Tooltip("몸 스프라이트에서 눈의 앞쪽 위치입니다. 원본 방향 기준이며 좌하단이 (0, 0)입니다.")]
        private Vector2 lanternEyeAnchor = new Vector2(.23f, .57f);
        [SerializeField, Min(0f), Tooltip("조우 전에는 항로 위에 머무릅니다. 이 값은 그 자리에서 움직이는 유영 폭입니다.")]
        private float idleDriftAmplitude = 0.025f;
        [SerializeField, Min(0f), Tooltip("첫 조우 전 항로를 향해 천천히 다가오는 속도입니다. 기존 수면 물살도 이동에 반응합니다.")]
        private float encounterDriftSpeed = 0.35f;
        [SerializeField, Min(1f)] private float maxHealth = 20f;

        [Header("Swimming and bite")]
        [SerializeField, Min(0.01f)] private float swimSpeed = 1.15f;
        [SerializeField, Min(1f), Tooltip("Multiplier applied only to vertical movement while pursuing a target.")]
        private float verticalSwimSpeedMultiplier = 1.20f;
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
        [SerializeField] private Sprite anticipationSprite;
        [SerializeField] private Sprite strikeSprite;
        [SerializeField, Min(0f)] private float bobAmplitude = 0.035f;
        [SerializeField, Min(0.01f)] private float deathSeconds = 0.28f;
        [SerializeField, Min(0f), Tooltip("Distance travelled after a lethal hit, while sinking.")]
        private float lethalKnockbackDistance = 0.8f;

        [Header("Cannonfish")]
        [SerializeField] private BaseProjectile cannonballPrefab;
        [SerializeField] private Transform muzzle;
        [SerializeField] private ShipMuzzleEffect cannonMuzzleEffect;
        [SerializeField, Min(0.1f)] private float cannonRange = 4.5f;

        [Header("Anglerfish")]
        [SerializeField, Min(1)] private int burstShotCount = 4;
        [SerializeField, Min(0.01f)] private float burstShotInterval = 0.13f;

        [Header("Cormorant")]
        [SerializeField, Min(0.1f)] private float flightHeight = 1.3f;
        [SerializeField, Min(0.1f)] private float fishFlightSpeed = 5f;
        [SerializeField, Min(0.1f)] private float aerialWingbeatsPerSecond = 3f;
        [SerializeField] private Sprite[] wingbeatFrames;
        [SerializeField] private SpriteRenderer heldFish;

        private IReadOnlyList<SeaCreatureTarget> fleet;
        private IReadOnlyList<SeaCreatureEnemy> creatures;
        private readonly HashSet<Ship> chargeVictims = new HashSet<Ship>();
        private SeaCreatureTarget target;
        private LanternLure attractingLantern;
        private SpriteRenderer lanternMarker;
        private float lanternMarkedAt;
        private MaterialPropertyBlock lanternBodyProperties;
        private bool hasLanternReflection;
        private static readonly int LanternReflectionId = Shader.PropertyToID("_LanternReflection");
        private Vector2 verticalBounds;
        private Vector3 visualBasePosition;
        private Vector3 visualBaseScale;
        private Quaternion visualBaseRotation;
        private Vector3 chargeDirection;
        private float chargeDistance;
        private float chargeTravelled;
        private float runUpTravelled;
        private Ship runUpTarget;
        private float stateRemaining;
        private float biteCooldown;
        private float chargeCooldown;
        private float staggerRemaining;
        private float netRootUntil;
        private float undertowTugPending;
        private float targetRefreshRemaining;
        private float swimPhase;
        private float deathElapsed;
        private Vector3 lethalKnockbackStart;
        private Vector3 lethalKnockbackDirection;
        private bool lethalHitPending;
        private bool encounterActive;
        private float swimTimeOffset;
        private float SwimTime => Time.time - swimTimeOffset;
        private Vector3 encounterPosition;
        private Vector3 previousPosition;
        private bool biteApplied;
        private float hitPulse;
        private float entryDestinationX;
        private float entrySwimSpeed;
        private float entryStartX;
        private bool engageAfterEmergence;

        public SeaCreatureKind Kind => kind;
        internal bool IsInterceptionOnly => flyingFish != null || kind == SeaCreatureKind.Cormorant;
        internal Transform VisualRoot => visual;
        internal SeaCreatureSurfacePresentation SurfacePresentation => surfacePresentation;
        internal float RewardWaterY => surfacePresentation != null
            ? surfacePresentation.WorldWaterY
            : transform.position.y - (kind == SeaCreatureKind.Cormorant ? flightHeight : 0f);
        internal SpriteRenderer BodyRenderer => bodyRenderer;
        internal bool FacesRight => artFacesRight ^ bodyRenderer.flipX ^ (bodyRenderer.transform.lossyScale.x < 0f);
        internal FrontlineBulwark FrontlineBulwark { get; set; }
        internal SpriteRenderer HeldFishRenderer => heldFish;
        internal bool IsSurfacing => State == SeaCreatureState.Entering || surfacePresentation?.IsEmerging == true;
        internal bool IsPetrificationTarget => encounterActive && !IsFlyingFishSinking &&
            bodyRenderer != null && bodyRenderer.enabled && bodyRenderer.sprite != null &&
            (IsEngaged || State == SeaCreatureState.Cruising || TryGetEmergingHitPosition(out _));
        public SeaCreatureState State { get; private set; }
        public float BodyRadius => bodyRadius;
        public float DeathSeconds => flyingFish != null && flyingFish.IsFalling ? flyingFish.FallSeconds : deathSeconds;
        internal bool IsFlyingFishSinking => flyingFish != null && flyingFish.IsFalling;
        public int ContactHitCount { get; private set; }
        public int ChargeCount { get; private set; }
        public bool IsEngaged { get; private set; }
        private Sprite defaultBodySprite;
        private int burstShotsFired;
        private CormorantAirTarget airTarget;
        private bool receivingInterceptorDamage;
        private float aerialRecoil;
        private float shotPoseRemaining;
        private MaterialPropertyBlock aerialProperties;
        private static readonly int FinMotionId = Shader.PropertyToID("_FinMotion");

        private bool UsesRam => kind == SeaCreatureKind.Marlin || kind == SeaCreatureKind.Hammerhead;
        private bool UsesSelfDestruct => kind == SeaCreatureKind.Puffer || kind == SeaCreatureKind.BombJellyfish;
        private bool UsesProjectiles => kind == SeaCreatureKind.Cannonfish ||
                                        kind == SeaCreatureKind.Anglerfish || kind == SeaCreatureKind.Cormorant;

        internal bool TryGetEmergingHitPosition(out Vector3 position)
        {
            position = default;
            if (State != SeaCreatureState.Entering || bodyRenderer == null ||
                !bodyRenderer.enabled || bodyRenderer.sprite == null)
                return false;

            Bounds body = bodyRenderer.bounds;
            float visibleBottom = surfacePresentation != null
                ? Mathf.Max(body.min.y, surfacePresentation.WorldWaterY)
                : body.min.y;
            if (body.max.y <= visibleBottom)
                return false;

            position = body.center;
            position.y = (visibleBottom + body.max.y) * 0.5f;
            return true;
        }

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
        internal float EncounterDriftSpeed => encounterDriftSpeed;
        private float AttackRange => UsesProjectiles ? cannonRange : biteRange;

        float IIncomingDamageModifier.ModifyIncomingDamage(float damage) =>
            kind == SeaCreatureKind.Cormorant && !receivingInterceptorDamage ? 0f : damage;

        internal bool ApplyInterceptorDamage(float damage, Vector3 point)
        {
            if (kind != SeaCreatureKind.Cormorant || !IsEngaged || IsDead) return false;
            float previous = _healthCompo.CurrentHealth;
            receivingInterceptorDamage = true;
            try
            {
                _healthCompo.ApplyDamage(damage, point);
            }
            finally
            {
                receivingInterceptorDamage = false;
            }
            return _healthCompo.CurrentHealth < previous;
        }

        protected override void InitializeComponents()
        {
            base.InitializeComponents();
            if (visual != null)
            {
                visualBasePosition = visual.localPosition;
                visualBaseScale = visual.localScale;
                visualBaseRotation = visual.localRotation;
            }
            OnHitEvent.AddListener(HandleHit);
            if (kind == SeaCreatureKind.Cormorant)
            {
                airTarget = new CormorantAirTarget(this);
                aerialProperties = new MaterialPropertyBlock();
            }
        }

        public override void OnSpawnedFromPool()
        {
            base.OnSpawnedFromPool();
            swimTimeOffset = 0f;
            _shipStatCompo.SetBaseValue(_shipStatCompo.GetCommonStatSO(ShipCommonStatType.Health), maxHealth);
            _healthCompo.ResetHealth();
            State = SeaCreatureState.Cruising;
            target = default;
            SetAttractingLantern(null);
            encounterActive = false;
            IsEngaged = false;
            biteCooldown = 0f;
            chargeCooldown = 0f;
            staggerRemaining = 0f;
            netRootUntil = 0f;
            targetRefreshRemaining = 0f;
            deathElapsed = 0f;
            lethalHitPending = false;
            hitPulse = 0f;
            entryDestinationX = 0f;
            entrySwimSpeed = 0f;
            entryStartX = 0f;
            engageAfterEmergence = false;
            swimPhase = Random.Range(0f, Mathf.PI * 2f);
            ContactHitCount = 0;
            ChargeCount = 0;
            chargeVictims.Clear();
            pufferInflation = 0f;
            pufferApproachRange = 0f;
            pufferWarningElapsed = -1f;
            if (pufferWarningAudio != null) pufferWarningAudio.Stop();
            pufferBurst = false;
            burstShotsFired = 0;
            aerialRecoil = 0f;
            shotPoseRemaining = 0f;
            if (heldFish != null) heldFish.enabled = false;
            ResetRunUp();
            SetBodySprite(null);
            if (bodyRenderer != null)
            {
                bodyRenderer.enabled = true;
                bodyRenderer.color = Color.white;
            }
            ResetVisual();
            surfacePresentation?.ResetPresentation(Vector2.left);
            flyingFish?.ResetForSpawn();
        }

        internal void BeginEncounter(IReadOnlyList<SeaCreatureTarget> playerFleet,
            IReadOnlyList<SeaCreatureEnemy> reservedCreatures, Vector2 yBounds, bool engageImmediately = false,
            Color? seaColor = null, FlyingFishPayload payload = null)
        {
            fleet = playerFleet;
            creatures = reservedCreatures;
            verticalBounds = yBounds;
            surfacePresentation?.SetSeaColor(seaColor);
            if (payload != null) flyingFish?.SetPayload(payload);
            if (kind == SeaCreatureKind.Cormorant) transform.position += Vector3.up * flightHeight;
            surfacePresentation?.BeginEmergence();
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
            if (surfacePresentation != null && surfacePresentation.IsEmerging)
            {
                engageAfterEmergence = true;
                return;
            }
            engageAfterEmergence = false;
            IsEngaged = true;
            State = SeaCreatureState.Swimming;
            targetRefreshRemaining = 0f;
            RefreshTarget();
            airTarget?.Activate();
        }

        public void BeginReinforcementEntry(float viewportRightX, float speed)
        {
            if (IsDead || !encounterActive) return;
            IsEngaged = false;
            State = SeaCreatureState.Entering;
            entryStartX = transform.position.x;
            entryDestinationX = entryStartX - (surfacePresentation != null ? surfacePresentation.EmergenceForwardDistance : 0.45f);
            surfacePresentation?.BeginEmergence();
            entrySwimSpeed = Mathf.Max(0.1f, speed);
            UpdateVisual();
        }

        public void BeginDying()
        {
            lethalKnockbackStart = transform.position;
            SetAttractingLantern(null);
            State = SeaCreatureState.Dying;
            if (heldFish != null) heldFish.enabled = false;
            deathElapsed = 0f;
            airTarget?.Deactivate();
            if (pufferWarningAudio != null) pufferWarningAudio.Stop();
            flyingFish?.FallOnDefeat();
        }

        internal bool CanCommitFlyingFishTarget(SeaCreatureTarget candidate) =>
            candidate.IsAlive && (!candidate.Ship.IsDirectTargetProtected ||
                (candidate.Ship == target.Ship && attractingLantern != null && candidate.Lantern == attractingLantern)) &&
            (candidate.Ship.myShipData.ShipType != ShipType.MainShip || CanHitMainShip());

        internal void ResolveFlyingFishImpact(SeaCreatureTarget victim, FlyingFishPayload payload, Vector3 point, float facingSign)
        {
            ContactHitCount++;
            bool flagshipDefeat = victim.Ship is MainShip mainShip && mainShip.Destruction != null;
            RetireFlyingFish();
            ApplyContactDamage(victim, payload.ContactDamage);
            payload.ApplyImpact(victim.Ship, point);
            if (victim.IsAlive && victim.Ship.TryGetComponent<ShipHullFeedback>(out var hull))
                hull.PlayHeavyPress(.09f, .22f, 3.5f * facingSign);
            if (!flagshipDefeat) AttackImpactFeedback.ReportHit(impactType);
        }

        internal void RetireFlyingFish()
        {
            IsEngaged = false;
            _healthCompo.KillWithoutDamage();
        }

        protected override void Update()
        {
            if (!encounterActive)
                return;

            float speed = IsDead ? 1f : CombatMotionSpeed;
            float presentationSpeed = IsDead ? 1f : CombatPresentationSpeed;
            swimTimeOffset += Time.deltaTime * (1f - presentationSpeed * FrostMovementMultiplier);
            float tugDistance = undertowTugPending;
            undertowTugPending = 0f;
            if (speed <= 0f)
            {
                if (IsPulledUnderwater && presentationSpeed > 0f)
                    UpdateVisual();
                return;
            }

            float delta = Time.deltaTime * speed;
            float attackDelta = delta * FrostAttackSpeedMultiplier;
            shotPoseRemaining = Mathf.Max(0f, shotPoseRemaining - attackDelta);
            aerialRecoil = Mathf.MoveTowards(aerialRecoil, 0f, attackDelta * 5f);
            if (engageAfterEmergence && surfacePresentation?.IsEmerging != true) Engage();
            if (flyingFish != null && flyingFish.IsFalling)
            {
                flyingFish.TickFall(delta);
                return;
            }
            if (IsDead)
            {
                deathElapsed += delta;
                float fade = Mathf.Clamp01(deathElapsed / deathSeconds);
                if (lethalHitPending && !pufferBurst)
                {
                    float movement = 1f - (1f - fade) * (1f - fade);
                    transform.position = lethalKnockbackStart + lethalKnockbackDirection * (lethalKnockbackDistance * movement);
                }
                if (surfacePresentation != null)
                {
                    surfacePresentation.TickPresentation(State, delta, swimPhase,
                        Vector2.zero, Vector2.left, fade, kind: kind, pufferInflation: pufferInflation);
                }
                else if (visual != null)
                {
                    float fallDistance = kind == SeaCreatureKind.Cormorant ? flightHeight : 0.18f;
                    visual.localPosition = visualBasePosition + Vector3.down * (fade * fallDistance);
                    if (kind == SeaCreatureKind.Cormorant)
                        visual.localRotation = visualBaseRotation * Quaternion.Euler(0f, 0f, 28f * fade);
                    visual.localScale = visualBaseScale * (1f - fade * 0.35f);
                }
                if (surfacePresentation == null && bodyRenderer != null) bodyRenderer.color = new Color(1f, 1f, 1f, 1f - fade);
                if (pufferBurst && bodyRenderer != null) bodyRenderer.enabled = false;
                return;
            }

            float movementMultiplier = FrontlineBulwark != null
                ? FrontlineBulwark.GetCreatureMovementMultiplier(bodyRenderer) : 1f;
            bool isNetRooted = Time.time < netRootUntil;
            if (isNetRooted) movementMultiplier = 0f;
            movementMultiplier *= FrostMovementMultiplier;
            bool tugging = tugDistance > 0f && !isNetRooted;
            if (tugging)
            {
                ApplyUndertowTug(tugDistance);
                movementMultiplier = 0f;
            }
            float movementDelta = delta * movementMultiplier;
            if (flyingFish != null && flyingFish.IsCommitted)
            {
                flyingFish.TickAttack(delta, movementDelta);
                return;
            }

            biteCooldown -= attackDelta;
            chargeCooldown -= attackDelta;
            staggerRemaining -= delta;
            targetRefreshRemaining -= delta;
            if (pufferWarningElapsed >= 0f)
            {
                float previous = pufferWarningElapsed / pufferWarningSeconds;
                pufferWarningElapsed += attackDelta;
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
            if (IsEngaged && State != SeaCreatureState.WindingUp &&
                State != SeaCreatureState.Charging && State != SeaCreatureState.Biting)
                RefreshTarget();

            switch (State)
            {
                case SeaCreatureState.Entering:
                    Vector3 entryPosition = transform.position;
                    entryPosition.x = surfacePresentation != null
                        ? Mathf.Lerp(entryStartX, entryDestinationX, surfacePresentation.EmergenceProgress)
                        : Mathf.MoveTowards(entryPosition.x, entryDestinationX, entrySwimSpeed * movementDelta);
                    transform.position = entryPosition;
                    if (Mathf.Approximately(entryPosition.x, entryDestinationX) && surfacePresentation?.IsEmerging != true) Engage();
                    break;
                case SeaCreatureState.Cruising:
                    encounterPosition += Vector3.left * (encounterDriftSpeed * movementDelta);
                    transform.position = encounterPosition + Vector3.up * (Mathf.Sin(SwimTime + swimPhase) * idleDriftAmplitude);
                    break;
                case SeaCreatureState.WindingUp:
                    stateRemaining -= attackDelta;
                    if (stateRemaining <= 0f)
                    {
                        if (UsesRam && !PrepareRamLaunch())
                        {
                            EndCharge();
                            break;
                        }
                        State = SeaCreatureState.Charging;
                    }
                    break;
                case SeaCreatureState.Charging:
                    if (!isNetRooted && !tugging) AdvanceCharge(movementDelta);
                    break;
                case SeaCreatureState.Biting:
                    stateRemaining -= attackDelta;
                    float attackElapsed = biteDurationSeconds - stateRemaining;
                    int shotCount = kind == SeaCreatureKind.Anglerfish ? burstShotCount : 1;
                    while (burstShotsFired < shotCount &&
                           attackElapsed >= biteDurationSeconds * biteHitProgress + burstShotsFired * burstShotInterval)
                    {
                        biteApplied = true;
                        burstShotsFired++;
                        ResolveAttack();
                    }
                    if (stateRemaining <= 0f && burstShotsFired >= shotCount) State = SeaCreatureState.Swimming;
                    break;
                case SeaCreatureState.Recovering:
                    if (UsesRam && staggerRemaining <= 0f)
                    {
                        // Make room for the next run-up while the charge recovers.
                        float retreatStep = runUpDistance * Mathf.Min(delta, stateRemaining / FrostAttackSpeedMultiplier) *
                            movementMultiplier / chargeRecoverySeconds;
                        float retreatDirection = chargeDirection.x < 0f ? 1f : -1f;
                        transform.position += Vector3.right * (retreatDirection * retreatStep);
                    }
                    stateRemaining -= attackDelta;
                    if (stateRemaining <= 0f) State = SeaCreatureState.Swimming;
                    break;
                default:
                    if (target.IsAlive && staggerRemaining <= 0f) SwimOrAttack(attackDelta, movementDelta);
                    break;
            }
            UpdateVisual(State == SeaCreatureState.Entering ? movementMultiplier : 1f);
        }

        internal void QueueUndertowTug(float distance) => undertowTugPending += distance;

        internal void ClearUndertowTug() => undertowTugPending = 0f;

        private void ApplyUndertowTug(float distance)
        {
            Vector3 forward = State == SeaCreatureState.Charging ? chargeDirection
                : State != SeaCreatureState.Cruising && target.IsAlive ? target.Ship.transform.position - transform.position
                : Vector3.left;
            float direction = Mathf.Abs(forward.x) > 0.001f ? Mathf.Sign(forward.x) : FacesRight ? 1f : -1f;
            Vector3 displacement = Vector3.left * (direction * distance);
            transform.position += displacement;
            if (State == SeaCreatureState.Cruising)
                encounterPosition += displacement;
        }

        private void RefreshTarget()
        {
            SeaCreatureTarget luredTarget = default;
            float nearest = float.PositiveInfinity;
            foreach (SeaCreatureTarget candidate in fleet)
            {
                LanternLure lantern = candidate.Lantern;
                if (!candidate.IsAlive || lantern == null || !lantern.Covers(transform.position)) continue;
                float distance = lantern.DistanceSquared(transform.position);
                if (distance >= nearest) continue;
                nearest = distance;
                luredTarget = candidate;
            }
            if (luredTarget.IsAlive)
            {
                target = luredTarget;
                SetAttractingLantern(luredTarget.Lantern);
                return;
            }
            if (attractingLantern == null && target.IsAlive && targetRefreshRemaining > 0f) return;
            SetAttractingLantern(null);
            target = SelectTarget();
            targetRefreshRemaining = .3f;
        }

        private void SetAttractingLantern(LanternLure source)
        {
            if (attractingLantern == source) return;
            attractingLantern = source;
            lanternMarkedAt = Time.time;
            ClearLanternPresentation();
        }

        private bool HasLanternTarget => target.IsAlive && attractingLantern != null &&
            attractingLantern.Covers(transform.position);

        private void LateUpdate()
        {
            if (!encounterActive || !IsEngaged || IsDead || !HasLanternTarget ||
                bodyRenderer == null || !bodyRenderer.enabled || bodyRenderer.sprite == null)
            {
                ClearLanternPresentation();
                return;
            }

            Bounds body = bodyRenderer.bounds;
            float direction = FacesRight ? 1f : -1f;
            float age = Time.time - lanternMarkedAt;
            const float riseSeconds = .72f;
            float fadeIn = Mathf.SmoothStep(0f, 1f, age / riseSeconds);
            float phase = Mathf.Repeat(Mathf.Max(0f, age - riseSeconds), 1.5f);
            Bounds spriteBounds = bodyRenderer.sprite.bounds;
            Vector3 spriteEye = new Vector3(
                Mathf.Lerp(spriteBounds.min.x, spriteBounds.max.x, lanternEyeAnchor.x),
                Mathf.Lerp(spriteBounds.min.y, spriteBounds.max.y, lanternEyeAnchor.y), 0f);
            if (bodyRenderer.flipX) spriteEye.x = -spriteEye.x;
            if (bodyRenderer.flipY) spriteEye.y = -spriteEye.y;
            Vector3 eyeFront = bodyRenderer.transform.TransformPoint(spriteEye);
            if (attractingLantern.CreatureMarker != null)
                UpdateLanternMarker(eyeFront, direction, Mathf.Clamp(body.size.x * .32f, .20f, .33f), age);
            Vector2 toLamp = attractingLantern.Center - body.center;
            Vector2 lightDirection = toLamp.normalized;
            float reflectionRadius = Mathf.Clamp(body.size.x * .56f, .22f, .66f);
            float reflectionX = body.center.x + lightDirection.x * body.extents.x * .78f;
            float reflectionY = body.center.y + lightDirection.y * body.extents.y * .86f;
            float contactPulse = Mathf.SmoothStep(0f, 1f, (phase - .27f) / .17f) *
                (1f - Mathf.SmoothStep(0f, 1f, (phase - .48f) / .24f));
            float reflectionIntensity = (1.14f + .32f * contactPulse) * fadeIn;
            SetLanternReflection(new Vector4(reflectionX, reflectionY, reflectionRadius, reflectionIntensity));
        }

        private void UpdateLanternMarker(Vector3 eyeFront, float direction, float width, float age)
        {
            if (lanternMarker == null)
            {
                var item = new GameObject("Lantern aggro indicator");
                item.transform.SetParent(transform, false);
                lanternMarker = item.AddComponent<SpriteRenderer>();
            }

            const float drawSeconds = .085f;
            const float hideAt = .57f;
            float phase = Mathf.Repeat(age, .70f);
            lanternMarker.sprite = attractingLantern.GetCreatureMarkerFrame(phase / drawSeconds);
            lanternMarker.flipX = direction > 0f;
            float scale = width / attractingLantern.CreatureMarker.bounds.size.x;
            Vector3 parentScale = transform.lossyScale;
            lanternMarker.transform.localScale = new Vector3(scale / Mathf.Abs(parentScale.x),
                scale / Mathf.Abs(parentScale.y), 1f);
            Vector3 offset = Vector3.right * (direction * (width * .50f + .065f));
            lanternMarker.transform.SetPositionAndRotation(eyeFront + offset, Quaternion.identity);
            // A short emphasis confirms the target switch. While lured, leave time to read the mark.
            float entryPulse = Mathf.Sin(Mathf.PI * Mathf.Clamp01((age - drawSeconds) / .16f));
            float repeatPulse = Mathf.Sin(Mathf.PI * Mathf.Clamp01((phase - drawSeconds) / .20f));
            float opacity = Mathf.Lerp(.94f, 1f, Mathf.Max(entryPulse, .62f * repeatPulse));
            lanternMarker.color = new Color(1f, 1f, 1f, opacity);
            lanternMarker.sortingLayerID = bodyRenderer.sortingLayerID;
            lanternMarker.sortingOrder = bodyRenderer.sortingOrder + 2;
            lanternMarker.enabled = phase < hideAt;
        }

        private void SetLanternReflection(Vector4 reflection)
        {
            if (bodyRenderer == null) return;
            lanternBodyProperties ??= new MaterialPropertyBlock();
            bodyRenderer.GetPropertyBlock(lanternBodyProperties);
            lanternBodyProperties.SetVector(LanternReflectionId, reflection);
            bodyRenderer.SetPropertyBlock(lanternBodyProperties);
            hasLanternReflection = reflection.w > 0f;
        }

        private void ClearLanternPresentation()
        {
            if (lanternMarker != null) lanternMarker.enabled = false;
            if (hasLanternReflection) SetLanternReflection(Vector4.zero);
        }

        private SeaCreatureTarget SelectTarget()
        {
            SeaCreatureTarget selected = default;
            float nearest = float.PositiveInfinity;
            bool selectedDefender = false;
            bool hasLivingEscort = false;
            foreach (SeaCreatureTarget candidate in fleet)
                hasLivingEscort |= candidate.IsAlive && candidate.Ship.myShipData.ShipType != ShipType.MainShip;
            foreach (SeaCreatureTarget candidate in fleet)
            {
                if (!candidate.IsAlive || candidate.Ship.IsDirectTargetProtected ||
                    (kind != SeaCreatureKind.Cormorant && !IsExposed(candidate))) continue;
                bool isEscort = candidate.Ship.myShipData.ShipType != ShipType.MainShip;
                if (hasLivingEscort && !isEscort) continue;
                float distance = (candidate.Ship.transform.position - transform.position).sqrMagnitude;
                bool defender = kind == SeaCreatureKind.Hammerhead &&
                    (candidate.Ship.myShipData.Role & ShipRole.Tanker) != 0;
                if ((defender && !selectedDefender) || (defender == selectedDefender && distance < nearest))
                {
                    selected = candidate;
                    nearest = distance;
                    selectedDefender = defender;
                }
            }
            return selected;
        }

        internal void ApplyNetRoot(float seconds)
        {
            if (IsEngaged && !IsDead && !IsInvincible && !IsInterceptionOnly)
                netRootUntil = Mathf.Max(netRootUntil, Time.time + seconds);
        }

        private void SwimOrAttack(float attackDelta, float movementDelta)
        {
            Vector3 toTarget = target.Ship.transform.position - transform.position;
            toTarget.z = 0f;
            if (kind == SeaCreatureKind.Cormorant) toTarget.y = 0f;
            float distance = toTarget.magnitude;
            if (flyingFish != null && flyingFish.TryPrepare(target, distance)) return;
            if (UsesSelfDestruct)
            {
                if (pufferApproachRange <= 0f)
                    pufferApproachRange = Mathf.Max(biteRange + 0.6f, Mathf.Min(chargeStartRange, distance));
                float desiredInflation = Mathf.InverseLerp(pufferApproachRange, biteRange, distance);
                pufferInflation = Mathf.MoveTowards(pufferInflation, Mathf.Max(pufferInflation, desiredInflation), attackDelta * 0.95f);
                if (distance <= biteRange)
                {
                    pufferInflation = Mathf.MoveTowards(pufferInflation, 1f, attackDelta * 4f);
                    if (pufferInflation >= 1f)
                    {
                        pufferWarningElapsed = 0f;
                        PlayPufferTick(0.87f);
                    }
                    return;
                }
            }
            if (UsesRam && runUpTarget != target.Ship)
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
            if (UsesRam && distance <= chargeStartRange)
            {
                float launchSpacing = Mathf.Min(chargeStartRange, lanceReach + shipContactRadius + 0.35f);
                if (distance < launchSpacing)
                {
                    // Back away horizontally so the creature can make room even at the vertical bounds.
                    float retreatDirection = toTarget.x > 0f ? -1f : 1f;
                    transform.position += Vector3.right * (retreatDirection * swimSpeed * movementDelta);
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
            if (flyingFish == null && !UsesRam && !UsesSelfDestruct && distance <= AttackRange)
            {
                ResetRunUp();
                Vector3 spacing = SeparationVelocity();
                if (kind != SeaCreatureKind.Cormorant) transform.position += spacing * movementDelta;
                if (biteCooldown <= 0f)
                {
                    biteCooldown = biteIntervalSeconds;
                    State = SeaCreatureState.Biting;
                    stateRemaining = biteDurationSeconds;
                    biteApplied = false;
                    burstShotsFired = 0;
                }
                return;
            }

            Vector3 direction = toTarget.normalized;
            if (kind == SeaCreatureKind.Cormorant)
            {
                direction.y *= verticalSwimSpeedMultiplier;
                transform.position += direction * Mathf.Min(movementDelta * swimSpeed, distance - AttackRange);
                return;
            }
            Vector3 perpendicular = new Vector3(-direction.y, direction.x, 0f);
            float weave = Mathf.Sin(SwimTime * swimCyclesPerSecond * Mathf.PI * 2f + swimPhase) * swimWeave;
            Vector3 velocity = direction * swimSpeed + perpendicular * weave + SeparationVelocity();
            velocity.y *= verticalSwimSpeedMultiplier;
            Vector3 next = transform.position + velocity * movementDelta;
            next.y = Mathf.Clamp(next.y, verticalBounds.x, verticalBounds.y);
            if (UsesRam)
                runUpTravelled = Mathf.Min(runUpDistance, runUpTravelled +
                    Mathf.Max(0f, Vector3.Dot(next - transform.position, direction)));
            transform.position = next;
        }

        private void ResolveAttack()
        {
            float reach = AttackRange + shipContactRadius;
            if (!target.IsAlive) return;
            Vector3 toTarget = target.Ship.transform.position - transform.position;
            if (kind == SeaCreatureKind.Cormorant) toTarget.y = 0f;
            if ((kind != SeaCreatureKind.Cormorant && !HasLanternTarget && !IsExposed(target)) ||
                toTarget.sqrMagnitude > reach * reach)
                return;

            if (UsesProjectiles)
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
            bool fishShot = kind == SeaCreatureKind.Cormorant;
            flight.ArcHeight = fishShot ? 0f : 0.25f;
            if (fishShot) flight.FlightSpeed = fishFlightSpeed;
            projectile.Launch(new ProjectileLaunchData(target.Ship, origin, hit, splash, flight,
                biteDamage, hitChanceMultiplier: OutgoingHitChanceMultiplier, impactType: impactType,
                prioritizeInterception: fishShot));
            if (fishShot) aerialRecoil = 1f;
            if (fishShot || kind == SeaCreatureKind.Anglerfish)
                shotPoseRemaining = fishShot ? 0.19f : burstShotInterval + 0.045f;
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

        private bool PrepareRamLaunch()
        {
            if (!target.IsAlive || (target.Ship.IsDirectTargetProtected && !HasLanternTarget)) return false;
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
                if (UsesRam)
                {
                    if (candidate.Ship.IsDirectTargetProtected &&
                        (candidate.Ship != target.Ship || !HasLanternTarget)) continue;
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
                else if (UsesRam)
                {
                    float damage = kind == SeaCreatureKind.Hammerhead ? chargeDamage : biteDamage * chargeDamageMultiplier;
                    if (ApplyContactDamage(firstHit, damage))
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

        private void UpdateVisual(float emergenceSpeedMultiplier = 1f)
        {
            if (kind == SeaCreatureKind.Cormorant && visual != null)
            {
                bool preparing = State == SeaCreatureState.Biting && !biteApplied;
                float phase = SwimTime * aerialWingbeatsPerSecond * Mathf.PI * 2f + swimPhase;
                float stroke = (1f - Mathf.Cos(phase)) * 0.5f;
                Sprite wing = wingbeatFrames != null && wingbeatFrames.Length > 0
                    ? wingbeatFrames[Mathf.RoundToInt(stroke * (wingbeatFrames.Length - 1))] : null;
                SetBodySprite(shotPoseRemaining > 0f ? strikeSprite : wing);
                if (heldFish != null) heldFish.enabled = preparing;
                float load = preparing ? Mathf.SmoothStep(0f, 1f,
                    (biteDurationSeconds - stateRemaining) / Mathf.Max(0.01f, biteDurationSeconds * biteHitProgress)) : 0f;
                float beat = Mathf.Sin(phase);
                visual.localPosition = visualBasePosition + new Vector3(
                    load * 0.08f + aerialRecoil * 0.055f, beat * bobAmplitude, 0f);
                visual.localRotation = visualBaseRotation * Quaternion.Euler(0f, 0f,
                    beat * 2.5f - load * 8f + aerialRecoil * 11f);
                if (bodyRenderer != null)
                {
                    bodyRenderer.GetPropertyBlock(aerialProperties);
                    aerialProperties.SetVector(FinMotionId, new Vector4((float)kind, 0f, 0f, 0f));
                    bodyRenderer.SetPropertyBlock(aerialProperties);
                }
                return;
            }
            if (kind == SeaCreatureKind.Urchin && extendedSpinesSprite != null)
                SetBodySprite(State == SeaCreatureState.Biting && biteApplied ? extendedSpinesSprite : null);
            if (anticipationSprite != null && strikeSprite != null)
            {
                Sprite pose = null;
                switch (kind)
                {
                    case SeaCreatureKind.Anglerfish:
                        pose = shotPoseRemaining > 0f ? strikeSprite :
                            State == SeaCreatureState.Biting && !biteApplied ? anticipationSprite : null;
                        break;
                    case SeaCreatureKind.Hammerhead:
                        if (State == SeaCreatureState.WindingUp) pose = anticipationSprite;
                        if (State == SeaCreatureState.Charging ||
                            (State == SeaCreatureState.Recovering && stateRemaining > chargeRecoverySeconds - 0.1f))
                            pose = strikeSprite;
                        break;
                    case SeaCreatureKind.BombJellyfish:
                        if (pufferWarningElapsed >= 0f) pose = strikeSprite;
                        else if (pufferInflation > 0.35f) pose = anticipationSprite;
                        break;
                }
                SetBodySprite(pose);
            }

            Vector3 facing = State == SeaCreatureState.Cruising || State == SeaCreatureState.Entering ? Vector3.left
                : State == SeaCreatureState.Charging || State == SeaCreatureState.WindingUp
                ? chargeDirection : target.IsAlive ? target.Ship.transform.position - transform.position : Vector3.left;
            if (surfacePresentation != null)
            {
                float progress = State == SeaCreatureState.WindingUp ? 1f - stateRemaining / chargeWindupSeconds
                    : State == SeaCreatureState.Charging && UsesRam
                        ? chargeTravelled / (chargeSpeed * 0.18f)
                    : State == SeaCreatureState.Biting ? 1f - stateRemaining / biteDurationSeconds
                    : State == SeaCreatureState.Recovering ? 1f - stateRemaining / chargeRecoverySeconds : 0f;
                Vector2 velocity = Time.deltaTime > 0f ? (Vector2)(transform.position - previousPosition) / Time.deltaTime : Vector2.zero;
                float frostMotion = State is SeaCreatureState.Biting or SeaCreatureState.WindingUp or SeaCreatureState.Recovering
                    || pufferWarningElapsed >= 0f ? FrostAttackSpeedMultiplier : FrostMovementMultiplier;
                surfacePresentation.TickPresentation(State, Time.deltaTime * CombatPresentationSpeed * frostMotion * emergenceSpeedMultiplier, swimPhase,
                    velocity, facing, Mathf.Clamp01(progress), hitPulse, kind, biteHitProgress, pufferInflation,
                    Mathf.Clamp01(pufferWarningElapsed / pufferWarningSeconds));
                previousPosition = transform.position;
                hitPulse = 0f;
                return;
            }
            if (visual == null) return;
            Vector3 offset = Vector3.up * (Mathf.Sin(SwimTime * swimCyclesPerSecond * Mathf.PI * 2f + swimPhase) * bobAmplitude);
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
            foreach (SeaCreatureTarget victim in fleet)
            {
                if (!victim.IsAlive || Vector2.Distance(center, victim.Ship.transform.position) > pufferBlastRadius)
                    continue;
                if (victim.Ship is MainShip)
                {
                    if (canHitFlagship) flagship = victim;
                    continue;
                }
                ApplyContactDamage(victim, pufferBlastDamage);
                ContactHitCount++;
            }
            if (!IsDead) _healthCompo.Kill();
            if (flagship.IsAlive)
            {
                ContactHitCount++;
                ApplyContactDamage(flagship, pufferBlastDamage);
                if (flagship.Ship is MainShip { Destruction: not null }) return;
            }

            AttackImpactFeedback.ReportHit(impactType);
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
            if (_healthCompo.CurrentHealth <= 0f && !pufferBurst && flyingFish == null && kind != SeaCreatureKind.Cormorant)
            {
                Vector3 lethalAway = target.IsAlive ? transform.position - target.Ship.transform.position : Vector3.right;
                lethalAway.y = 0f;
                lethalAway.z = 0f;
                lethalKnockbackDirection = lethalAway.sqrMagnitude > 0.0001f ? lethalAway.normalized : Vector3.right;
                lethalHitPending = true;
                return;
            }
            if (kind == SeaCreatureKind.Cormorant)
            {
                aerialRecoil = 1f;
                return;
            }
            // The air path is committed for the interception predictor. Damage still resolves normally.
            if (flyingFish != null && flyingFish.IsFlying) return;
            // Keep impact feedback while a net or Undertow holds the creature in place.
            if (IsPulledUnderwater || Time.time < netRootUntil)
            {
                hitPulse = 1f;
                return;
            }
            if (State == SeaCreatureState.Charging)
            {
                if (!UsesRam) return;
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
            visual.localRotation = visualBaseRotation;
        }

        public override void OnDespawnedToPool()
        {
            base.OnDespawnedToPool();
            SetAttractingLantern(null);
            if (heldFish != null) heldFish.enabled = false;
            airTarget?.Deactivate();
            encounterActive = false;
            IsEngaged = false;
            netRootUntil = 0f;
            entryDestinationX = 0f;
            entrySwimSpeed = 0f;
            fleet = null;
            creatures = null;
            ResetRunUp();
            ResetVisual();
            surfacePresentation?.ResetPresentation(Vector2.left);
            flyingFish?.ResetFlight();
        }
    }
}

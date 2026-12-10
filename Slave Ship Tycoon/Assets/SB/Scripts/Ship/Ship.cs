using System;
using SB.Core;
using SB.Scripts.AttackCompo;
using UnityEngine;
using UnityEngine.Serialization;

namespace SB.Scripts
{
    public enum ShipType
    {
        MainShip,
        EscortShip,
        Enemy
    }

    public enum ShipStateType
    {
        Idle,
        Move,
        Attack,
        Dead
    }

    public enum EscortFormationType
    {
        Normal,
        Defense,
        Raid,
        Support
    }

    [System.Flags]
    public enum ShipRole
    {
        None = 0,
        Tanker = 1 << 0,
        Dealer = 1 << 1,
        Support = 1 << 2,
        Speedster = 1 << 3,
        AoE = 1 << 4,
        Piercer = 1 << 5
    }

    public struct MyShipData
    {
        public ShipType ShipType;
        public ShipRole Role;
        public Vector2Int SpawnSlot;
    }

    public class Ship : Entity, IPoolable
    {
        [FormerlySerializedAs("myShipType")] [SerializeField]
        private ShipType _myShipType;

        [SerializeField] private ShipRole _shipRole;
        [SerializeField, Tooltip("함대 타입 시너지에 사용하는 호위함 분류입니다.")]
        private EscortFormationType escortFormationType;
        [Header("Targeting")]
        [SerializeField, Tooltip("습격함·연막함처럼 보호 중인 함선도 직접 겨냥할 수 있는 함선에 사용합니다.")]
        private bool canTargetProtectedShips;

        protected EntityAnimator _animator;
        protected EntityAnimatorTrigger _animatorTrigger;
        protected ShipStatCompo _statCompo;
        protected ShipStatCompo _shipStatCompo;
        protected EntityHealth _healthCompo;
        protected Base_ShipAttackCompo _attackCompo;
        private ShipStateMachine _stateMachine;
        private Fleet.Effects.FleetEffectReceiver effectReceiver;
        public bool IsDirectTargetProtected => effectReceiver != null && effectReceiver.BlocksDirectTargeting;

        public ShipRole Role => _shipRole;
        public EscortFormationType FormationType => escortFormationType;
        public MyShipData myShipData;
        public bool HasSailingPresentationOverride { get; private set; }
        public float SailingPresentationStrength { get; private set; }
        public bool HasSailingSpeedOverride { get; private set; }
        public float SailingSpeed { get; private set; }
        public float SailingReferenceSpeed { get; private set; }
        public bool CanEngageOpponents { get; private set; } = true;

        public void SetPursuitAttackRange(bool inRange) => CanEngageOpponents = inRange;

        public void SetSailingPresentation(float strength)
        {
            ClearSailingSpeed();
            HasSailingPresentationOverride = true;
            SailingPresentationStrength = Mathf.Clamp01(strength);
        }

        public void SetSailingPresentation(float strength, float speed, float referenceSpeed)
        {
            SetSailingPresentation(strength);
            SetSailingSpeed(speed, referenceSpeed);
        }

        public void SetSailingSpeed(float speed, float referenceSpeed)
        {
            HasSailingSpeedOverride = true;
            SailingSpeed = Mathf.Max(0f, speed);
            SailingReferenceSpeed = Mathf.Max(.01f, referenceSpeed);
        }

        public void ClearSailingSpeed()
        {
            HasSailingSpeedOverride = false;
            SailingSpeed = 0f;
            SailingReferenceSpeed = 0f;
        }

        public void ClearSailingPresentation()
        {
            ClearSailingSpeed();
            HasSailingPresentationOverride = false;
            SailingPresentationStrength = 0f;
        }
        public ShipStatCompo ShipStatCompo => _shipStatCompo;
        public int SpawnGeneration { get; private set; }
        public Projectiles.SmokeCloudEffect SmokeCloud { get; internal set; }
        public float OutgoingHitChanceMultiplier => SmokeCloud != null && SmokeCloud.IsAffecting(this)
            ? SmokeCloud.HitChanceMultiplier : 1f;
        public bool FinishesAttackAnimationWithoutTarget => _attackCompo != null && _attackCompo.FinishesAnimationWithoutTarget;
        public bool TicksAttackCooldownWithoutTarget => _attackCompo != null && _attackCompo.TicksCooldownWithoutTarget;
        public bool CanAttack => CombatMotionSpeed > 0f && _attackCompo != null && _attackCompo.CanAttack;
        private float combatMotionSpeed = 1f;
        internal float PassiveFreezeUntil { get; set; }
        internal bool IsFrostFrozen { get; private set; }
        internal float FrostMovementMultiplier { get; private set; } = 1f;
        internal float FrostAttackSpeedMultiplier { get; private set; } = 1f;
        private float netSnareUntil;

        internal void ApplyNetSnare(float seconds) =>
            netSnareUntil = Mathf.Max(netSnareUntil, Time.time + seconds);
        protected float CombatPresentationSpeed =>
            IsFrostFrozen || Time.time < Mathf.Max(PassiveFreezeUntil, netSnareUntil) ? 0f : combatMotionSpeed;

        internal float CombatMotionSpeed
        {
            get => this is Enemy { IsPulledUnderwater: true } ? 0f : CombatPresentationSpeed;
            set => combatMotionSpeed = value;
        }
        public bool CanTargetProtectedShips => canTargetProtectedShips;
        
        
        protected virtual void OnEnable()
        {
            PassiveFreezeUntil = 0f;
            ClearFrost();
            netSnareUntil = 0f;
            ClearSailingPresentation();
            CanEngageOpponents = true;
            myShipData = new MyShipData();
            myShipData.Role = _shipRole;
            myShipData.ShipType = _myShipType;
        }

        public void SetSpawnSlot(Vector2Int spawnSlot)
        {
            myShipData.SpawnSlot = spawnSlot;
        }


        protected override void InitializeComponents()
        {
            base.InitializeComponents();
            effectReceiver = GetCompo<Fleet.Effects.FleetEffectReceiver>();
            _animator = GetCompo<EntityAnimator>();
            _animatorTrigger = GetCompo<EntityAnimatorTrigger>();
            _statCompo = GetCompo<ShipStatCompo>();
            _shipStatCompo = GetCompo<ShipStatCompo>();
            _healthCompo = GetCompo<EntityHealth>();
            _attackCompo = GetCompo<Base_ShipAttackCompo>();
            _stateMachine = new ShipStateMachine(this);
        }

        protected virtual void Update()
        {
            UpdateShipState();
        }

        protected void UpdateShipState()
        {
            if (CombatMotionSpeed > 0f || IsDead)
                _stateMachine?.Update();
        }

        public void ChangeState(ShipStateType state)
        {
            _stateMachine?.ChangeState(state);
        }

        public void PrepareEncounterState()
        {
            _attackCompo?.ResetAttackState();
            ChangeState(ShipStateType.Move);
        }

        public bool EnsureAttackTarget()
        {
            return _attackCompo != null && _attackCompo.EnsureTarget();
        }

        public bool EnterAttack()
        {
            return _attackCompo != null && _attackCompo.EnterAttack();
        }

        public void TickAttackCooldown(float deltaTime)
        {
            _attackCompo?.TickCooldown(deltaTime * CombatMotionSpeed);
        }

        public void ApplyAttackAnimationSpeed()
        {
            _attackCompo?.ApplyAttackAnimationSpeed();
        }

        public void RefreshAttackSpeed(float previousAttackSpeed)
        {
            _attackCompo?.RefreshAttackSpeed(previousAttackSpeed);
        }

        public void ResetAttackAnimationSpeed()
        {
            _attackCompo?.ResetAttackAnimationSpeed();
        }

        public virtual void OnSpawnedFromPool()
        {
            ClearFrost();
            CanEngageOpponents = true;
            ClearSailingPresentation();
            SmokeCloud?.Release();
            unchecked
            {
                SpawnGeneration++;
            }

            IsDead = false;
            _healthCompo?.ResetHealth();
            PrepareEncounterState();
        }

        public void PrepareForRecovery(bool wonBattle = true)
        {
            if (wonBattle) _attackCompo?.FinishPendingAttackOnVictory();
            _attackCompo?.ResetAttackState();

            if (IsDead)
                return;

            ChangeState(ShipStateType.Idle);
        }

        internal void ReviveForFormation(float healthRatio)
        {
            if (!IsDead) return;

            _healthCompo.ResetHealth(healthRatio);
            var animator = _animator?.RuntimeAnimator;
            if (animator != null)
            {
                animator.Rebind();
                animator.Update(0f);
            }
            ChangeState(ShipStateType.Idle);
        }

        public virtual void OnDespawnedToPool()
        {
            ClearFrost();
            CanEngageOpponents = true;
            ClearSailingPresentation();
            SmokeCloud?.Release();
            var combatStats = GetCompo<ShipCombatStatCompo>();
            combatStats?.SetCommanderAttackSpeedMultiplier(1f);
            combatStats?.SetPassiveAttackSpeedMultiplier(1f);
            combatStats?.SetOrchestraAttackSpeedMultiplier(1f);
            combatStats?.SetCommanderProjectileSpeedMultiplier(1f);
            _attackCompo?.ResetAttackState();
        }

        internal void SetFrostState(bool frozen, float movementMultiplier, float attackSpeedMultiplier)
        {
            FrostMovementMultiplier = movementMultiplier;
            if (IsFrostFrozen == frozen && FrostAttackSpeedMultiplier == attackSpeedMultiplier)
                return;

            float previousAttackSpeed = _attackCompo?.FinalAttackSpeed ?? 1f;
            IsFrostFrozen = frozen;
            FrostAttackSpeedMultiplier = attackSpeedMultiplier;
            _attackCompo?.RefreshAttackSpeed(previousAttackSpeed);
        }

        internal virtual void ClearFrost() => SetFrostState(false, 1f, 1f);
        
        
    }
}



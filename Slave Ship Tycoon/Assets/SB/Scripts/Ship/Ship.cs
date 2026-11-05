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
        public bool CanAttack => _attackCompo != null && _attackCompo.CanAttack;
        public bool CanTargetProtectedShips => canTargetProtectedShips;
        
        
        protected virtual void OnEnable()
        {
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
            _attackCompo?.TickCooldown(deltaTime);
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

        public void SetCommanderTargetColumn(int targetColumn)
        {
            TargetSelector targetSelector = GetCompo<TargetSelector>();
            targetSelector?.SetCommanderTargetColumn(targetColumn);
            _attackCompo?.ForceRetarget();
        }

        public void ClearCommanderTargetCommand()
        {
            TargetSelector targetSelector = GetCompo<TargetSelector>();
            targetSelector?.ClearCommanderTargetCommand();
            _attackCompo?.ForceRetarget();
        }

        public virtual void OnSpawnedFromPool()
        {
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

        public void PrepareForRecovery()
        {
            _attackCompo?.ResetAttackState();

            if (IsDead)
                return;

            ChangeState(ShipStateType.Idle);
        }

        public void PrepareForNextBattle()
        {
            if (IsDead)
            {
                _healthCompo.ResetHealth();
                var animator = _animator.RuntimeAnimator;
                if (animator != null)
                {
                    animator.Rebind();
                    animator.Update(0f);
                }
            }

            PrepareEncounterState();
        }

        public virtual void OnDespawnedToPool()
        {
            CanEngageOpponents = true;
            ClearSailingPresentation();
            SmokeCloud?.Release();
            ClearCommanderTargetCommand();
            GetCompo<ShipCombatStatCompo>()?.ClearCommanderModifiers();
            _attackCompo?.ResetAttackState();
        }
        
        
    }
}



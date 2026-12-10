using SB.Core;
using SB.Scripts.Fleet.Effects;
using SB.Scripts.Projectiles;
using UnityEngine;

namespace SB.Scripts.AttackCompo
{
    public sealed class HealingProjectileAttackCompo : ArcProjectileAttackCompo
    {
        [Header("Healing")]
        [SerializeField, Min(0f), Tooltip("회복 캡슐 한 발이 적중했을 때 회복할 체력")]
        private float healAmount = 30f;
        [SerializeField] private bool healByMaxHealth;
        [SerializeField, Range(0f, 1f), Tooltip("대상 최대 체력에 비례하는 회복량입니다.")]
        private float maxHealthHealRatio = 0.12f;
        [SerializeField, Min(1f), Tooltip("기본 함선의 발사 주기 대비 배율. 3이면 같은 공격 속도에서 3배 간격으로 발사합니다.")]
        private float attackIntervalMultiplier = 3f;
        [SerializeField, Min(0f), Tooltip("공격 클립 시작부터 AttackEnd 이벤트까지의 원본 시간. 클립을 바꾸면 이벤트 시간에 맞춥니다.")]
        private float baselineAttackAnimationDurationSeconds = 0.45833334f;
        [SerializeField, Range(0f, 1f)] private float criticalHealthRatio = 0.4f;
        [SerializeField, Range(0f, 1f)] private float splitHealingHealthRatio = 0.6f;

        [Header("Support status")]
        [SerializeField] private FleetEffectProvider supportEffectProvider;
        [SerializeField] private FleetEffectDefinition supportEffect;

        private Ship sourceShip;
        public float HealAmount => healAmount;
        public bool HealByMaxHealth => healByMaxHealth;
        public float MaxHealthHealRatio => maxHealthHealRatio;
        public float AttackIntervalMultiplier => attackIntervalMultiplier;
        public override bool TicksCooldownWithoutTarget => true;
        public override bool FinishesAnimationWithoutTarget => true;
        protected override float ProjectileAmount => healAmount;
        protected override ProjectileHitMode HitMode => ProjectileHitMode.Guaranteed;
        protected override float FinalAttackCooldown =>
            base.FinalAttackCooldown * attackIntervalMultiplier +
            baselineAttackAnimationDurationSeconds / FinalAttackSpeed * (attackIntervalMultiplier - 1f);

        public override void Initialize(Entity entity)
        {
            base.Initialize(entity);
            sourceShip = entity as Ship;
            TargetChanged += HandleTargetChanged;
            if (supportEffectProvider == null || supportEffect == null)
                Debug.LogError("Healing support requires a status provider and effect reference.", this);
        }

        protected override void Fire()
        {
            // Pick once at the firing event so the support icon follows the committed recipient.
            if (TryAcquireTarget()) base.Fire();
        }

        protected override Ship SelectAttackTarget(System.Predicate<Ship> candidateFilter, Ship retainedTarget) =>
            TargetSelector.GetHealingTarget(criticalHealthRatio, splitHealingHealthRatio);

        protected override void OnProjectileLaunched(BaseProjectile projectile)
        {
            if (projectile is HealingProjectile capsule) capsule.TrackIncomingHealing();
        }

        protected override bool PrepareProjectile(BaseProjectile projectile)
        {
            if (projectile is HealingProjectile capsule)
            {
                capsule.ConfigureSource(sourceShip, healByMaxHealth, maxHealthHealRatio);
                return true;
            }
            Debug.LogError("Healing support requires a HealingProjectile prefab.", this);
            return false;
        }

        private void HandleTargetChanged(Ship target)
        {
            if (supportEffectProvider != null)
                supportEffectProvider.SetExplicitTarget(target, supportEffect);
        }

        protected override void OnDestroy()
        {
            TargetChanged -= HandleTargetChanged;
            base.OnDestroy();
        }
    }
}


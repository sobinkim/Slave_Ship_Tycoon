using SB.Scripts.AttackCompo;
using UnityEngine;

namespace SB.Scripts.Projectiles
{
    public sealed class InfectionSyringeProjectile : NormalProjectile
    {
        [SerializeField] private CreatureInfection infectionPrefab;
        [SerializeField] private TimedPoolEffect liquidBurst;
        [SerializeField, Min(0f), Tooltip("주사기 탄이 직접 적중했을 때 주는 기본 피해")]
        private float impactDamage = 3f;

        protected override void OnTargetImpact(Ship target, float damage, Vector3 impactPosition)
        {
            if (target is not SeaCreatureEnemy creature)
            {
                base.OnTargetImpact(target, impactDamage, impactPosition);
                return;
            }

            TargetSelector selector = LaunchData.Source != null
                ? LaunchData.Source.GetCompo<TargetSelector>()
                : null;
            if (liquidBurst != null && PoolingManager.Instance != null)
                PoolingManager.Instance.Get(liquidBurst, impactPosition, Quaternion.identity);
            infectionPrefab?.Infect(creature, selector, damage, impactPosition);
            base.OnTargetImpact(target, impactDamage, impactPosition);
        }
    }
}

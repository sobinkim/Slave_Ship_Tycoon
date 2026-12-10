using System.Collections.Generic;
using SB.Core;
using UnityEngine;

namespace SB.Scripts.Projectiles
{
    [RequireComponent(typeof(SpriteRenderer))]
    public sealed class HealingProjectile : BaseProjectile
    {
        [Header("Healing effects")]
        [SerializeField] private HealingImpactEffect healingImpactEffectPrefab;
        [SerializeField] private GameObject waterSplashEffectPrefab;

        private bool isEnemySource;
        private bool hasSource;
        private bool healByMaxHealth;
        private float maxHealthHealRatio;
        protected override bool RegistersIncomingDamage => false;
        private static readonly HashSet<HealingProjectile> incomingCapsules = new();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetIncomingHealing() => incomingCapsules.Clear();

        internal void TrackIncomingHealing()
        {
            if (!IsFlying) return;
            incomingCapsules.Add(this);
            Resolved += StopTrackingIncomingHealing;
        }

        private void StopTrackingIncomingHealing(BaseProjectile projectile, ProjectileResolution resolution)
        {
            Resolved -= StopTrackingIncomingHealing;
            incomingCapsules.Remove(this);
        }

        internal static bool HasIncomingHealingFromOtherShip(Ship target, Ship healer)
        {
            foreach (HealingProjectile capsule in incomingCapsules)
            {
                if (capsule == null || !capsule.IsFlying) continue;
                ProjectileLaunchData launch = capsule.LaunchData;
                if (launch.Target == target && launch.TargetSpawnGeneration == target.SpawnGeneration &&
                    (launch.Source != healer || launch.SourceSpawnGeneration != healer.SpawnGeneration))
                    return true;
            }
            return false;
        }

        public void ConfigureSource(Ship source, bool useMaxHealth = false, float healthRatio = 0f)
        {
            hasSource = source != null;
            isEnemySource = source != null && (source is Enemy || source.myShipData.ShipType == ShipType.Enemy);
            healByMaxHealth = useMaxHealth;
            maxHealthHealRatio = Mathf.Clamp01(healthRatio);
        }

        protected override void OnTargetImpact(Ship target, float amount, Vector3 impactPosition)
        {
            if (!hasSource || target == null || target.IsDead)
                return;
            bool isEnemyTarget = target is Enemy || target.myShipData.ShipType == ShipType.Enemy;
            bool isSameTeam = isEnemySource == isEnemyTarget;
            // Line priority belongs to TargetSelector; a committed capsule can heal any allied line.
            if (!isSameTeam)
                return;

            EntityHealth health = target.GetCompo<EntityHealth>();
            if (health == null)
                return;
            float previousHealth = health.CurrentHealth;
            health.ApplyHeal(healByMaxHealth ? health.MaxHealth * maxHealthHealRatio : amount);
            float appliedHealing = health.CurrentHealth - previousHealth;
            if (appliedHealing <= 0f || healingImpactEffectPrefab == null || PoolingManager.Instance == null)
                return;

            HealingImpactEffect effect = PoolingManager.Instance.Get(
                healingImpactEffectPrefab, impactPosition, Quaternion.identity);
            effect?.Play(appliedHealing);
        }

        protected override void OnWaterImpact(Vector3 impactPosition)
        {
            if (waterSplashEffectPrefab != null && PoolingManager.Instance != null)
                PoolingManager.Instance.Get(waterSplashEffectPrefab, impactPosition, Quaternion.identity);
        }
    }
}


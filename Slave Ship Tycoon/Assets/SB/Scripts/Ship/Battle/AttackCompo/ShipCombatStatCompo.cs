using SB.Core;
using SB.Scripts.Upgrade;
using UnityEngine;

namespace SB.Scripts.AttackCompo
{
    public class ShipCombatStatCompo : EntityComponent
    {
        private const float PercentMultiplier = 0.01f;
        private const float MinAttackSpeed = 0.01f;

        [Header("Luck")]
        [SerializeField, Min(0f), Tooltip("함선 고유 운. 아군에는 함대 운 강화가 더해집니다. 적은 이 값만 사용합니다.")]
        private float baseLuck;
        public float FinalLuck => Mathf.Max(0f, baseLuck +
            (UsesPlayerFleetUpgrade && playerFleetUpgradeProvider != null ? playerFleetUpgradeProvider.Luck : 0f));

        private Ship ownerShip;
        private ShipStatCompo shipStatCompo;
        private PlayerFleetUpgradeProvider playerFleetUpgradeProvider;
        private float commanderAttackSpeedMultiplier = 1f;
        private float passiveAttackSpeedMultiplier = 1f;
        private float orchestraAttackSpeedMultiplier = 1f;
        private float commanderProjectileSpeedMultiplier = 1f;

        internal float ProjectileSpeedMultiplier => UsesPlayerFleetUpgrade ? commanderProjectileSpeedMultiplier : 1f;

        internal void SetCommanderProjectileSpeedMultiplier(float multiplier)
        {
            commanderProjectileSpeedMultiplier = Mathf.Max(1f, multiplier);
        }

        private bool UsesPlayerFleetUpgrade =>
            ownerShip != null &&
            (ownerShip.myShipData.ShipType == ShipType.MainShip ||
             ownerShip.myShipData.ShipType == ShipType.EscortShip);

        public float FinalAttackDamage
        {
            get
            {
                float damage = GetCommonStatValue(ShipCommonStatType.AttackDamage, 0f);

                if (UsesPlayerFleetUpgrade)
                {
                    float attackPowerPercent = GetPlayerFleetAttackPowerPercent();
                    damage *= 1f + attackPowerPercent * PercentMultiplier;
                }

                return Mathf.Max(0f, damage);
            }
        }

        public float FinalAttackSpeed
        {
            get
            {
                float attackSpeed = GetCommonStatValue(ShipCommonStatType.AttackSpeed, 1f);

                if (UsesPlayerFleetUpgrade)
                {
                    float attackSpeedPercent = GetPlayerFleetAttackSpeedPercent();
                    attackSpeed *= 1f + attackSpeedPercent * PercentMultiplier;
                    attackSpeed *= commanderAttackSpeedMultiplier * passiveAttackSpeedMultiplier * orchestraAttackSpeedMultiplier;
                }

                return Mathf.Max(MinAttackSpeed, attackSpeed) * (ownerShip?.FrostAttackSpeedMultiplier ?? 1f);
            }
        }

        public override void Initialize(Entity entity)
        {
            base.Initialize(entity);

            ownerShip = entity as Ship;
            shipStatCompo = GetCompo<ShipStatCompo>();
        }

        public void SetPlayerFleetUpgradeProvider(PlayerFleetUpgradeProvider upgradeProvider)
        {
            playerFleetUpgradeProvider = upgradeProvider;
        }

        internal void SetCommanderAttackSpeedMultiplier(float multiplier)
        {
            if (commanderAttackSpeedMultiplier == multiplier)
                return;

            float previousSpeed = FinalAttackSpeed;
            commanderAttackSpeedMultiplier = multiplier;
            ownerShip?.RefreshAttackSpeed(previousSpeed);
        }

        internal void SetPassiveAttackSpeedMultiplier(float multiplier)
        {
            if (passiveAttackSpeedMultiplier == multiplier)
                return;

            float previousSpeed = FinalAttackSpeed;
            passiveAttackSpeedMultiplier = multiplier;
            ownerShip?.RefreshAttackSpeed(previousSpeed);
        }

        internal void SetOrchestraAttackSpeedMultiplier(float multiplier)
        {
            if (orchestraAttackSpeedMultiplier == multiplier) return;
            float previousSpeed = FinalAttackSpeed;
            orchestraAttackSpeedMultiplier = multiplier;
            ownerShip?.RefreshAttackSpeed(previousSpeed);
        }

        private float GetCommonStatValue(ShipCommonStatType statType, float defaultValue)
        {
            if (shipStatCompo == null)
                return defaultValue;

            StatSO stat = shipStatCompo.GetCommonStatSO(statType);
            return shipStatCompo.GetValue(stat, defaultValue);
        }

        private float GetPlayerFleetAttackPowerPercent()
        {
            return playerFleetUpgradeProvider != null ? playerFleetUpgradeProvider.AttackPowerPercent : 0f;
        }

        private float GetPlayerFleetAttackSpeedPercent()
        {
            return playerFleetUpgradeProvider != null ? playerFleetUpgradeProvider.AttackSpeedPercent : 0f;
        }
    }
}

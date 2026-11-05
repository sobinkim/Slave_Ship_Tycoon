using System;
using SB.Core.EventBus;
using SB.Scripts.Currency;
using SB.Scripts.Progression;
using UnityEngine;
using UnityEngine.Serialization;

namespace SB.Scripts.Upgrade
{
    public enum MainShipUpgradeType
    {
        Health,
        AttackPowerPercent,
        AttackSpeedPercent,
        CargoCapacity,
        Luck,
        CommanderGaugeMax,
        CommanderGaugeRecoveryPerSecond,
        HealthRecoveryPerSecond,
        PursuitMaxSpeed,
        PursuitAcceleration
    }

    [Serializable]
    public class MainShipUpgradeData
    {
        public float health;
        [FormerlySerializedAs("attackPower")] public float attackPowerPercent;
        public float attackSpeedPercent;
        public float cargoCapacity;
        public float luck;
        public float commanderGaugeMax;
        public float commanderGaugeRecoveryPerSecond;
        public float healthRecoveryPerSecond;
        [Min(0f), Tooltip("현상금 추적 중 본선의 최고 이동 속도(월드 단위/초)")]
        public float pursuitMaxSpeed = 4.8f;
        [Min(0f), Tooltip("현상금 추적 중 본선의 가속도(월드 단위/초²)")]
        public float pursuitAcceleration = 1.8f;
    }

    [Serializable]
    public class UpgradeGrowthData
    {
        public MainShipUpgradeType upgradeType;
        public CurrencyType currencyType = CurrencyType.Gold;
        public int level = 0;
        [SerializeField, InspectorName("Current Cost")] private long _currentCost;
        public float costGrowthRate;
        public float IncreaseValue;
        public float increaseGrowthRate;

        public long CurrentCost
        {
            get => _currentCost;
            set => _currentCost = value;
        }
    }

    public class ShipUpgradeManager : MonoBehaviour
    {
        [SerializeField] private UpgradeGrowthData[] upgradeGrowthDatas;
        [SerializeField] private MainShipUpgradeData _mainShipUpgradeData;
        [SerializeField] private CurrencyManager currencyManager;
        [SerializeField] private PlayerProgressionManager playerProgression;

        public MainShipUpgradeData MainShipUpgradeData => _mainShipUpgradeData;

        private void Awake()
        {
            Bus<UpgradeEvent>.Raise(new UpgradeEvent(_mainShipUpgradeData));
        }

        private void Start()
        {
            if (playerProgression == null) return;
            SyncContentUpgrades();
            Bus<UpgradeEvent>.Raise(new UpgradeEvent(MainShipUpgradeData));
        }

        public static bool IsContentUpgrade(MainShipUpgradeType type) =>
            type == MainShipUpgradeType.PursuitMaxSpeed || type == MainShipUpgradeType.PursuitAcceleration;

        private void SyncContentUpgrades()
        {
            RestoreContentUpgrade(MainShipUpgradeType.PursuitMaxSpeed);
            RestoreContentUpgrade(MainShipUpgradeType.PursuitAcceleration);
        }

        private void RestoreContentUpgrade(MainShipUpgradeType type)
        {
            UpgradeGrowthData growth = GetTargetUpdateData(type);
            if (growth == null) return;
            int targetLevel = playerProgression.GetAllocatedPoints(type);
            int difference = targetLevel - growth.level;
            if (difference == 0) return;
            double rate = growth.increaseGrowthRate > 0f && !float.IsInfinity(growth.increaseGrowthRate)
                ? growth.increaseGrowthRate : 1d;
            double multiplier = Math.Pow(rate, difference);
            double increase = Math.Abs(rate - 1d) < 0.000001d
                ? growth.IncreaseValue * (double)difference
                : growth.IncreaseValue * (multiplier - 1d) / (rate - 1d);
            AddUpgradeValue(type, (float)increase);
            growth.IncreaseValue = (float)(growth.IncreaseValue * multiplier);
            growth.level = targetLevel;
        }

        private void OnEnable()
        {
            Bus<RefreshMainShipStatsEvent>.OnEvent += HandleRefreshStatsEvent;
        }

        private void OnDisable()
        {
            Bus<RefreshMainShipStatsEvent>.OnEvent -= HandleRefreshStatsEvent;
        }

        public bool TryUpgrade(MainShipUpgradeType upgradeType)
        {
            return Upgrade(upgradeType);
        }

        private bool Upgrade(MainShipUpgradeType upgradeType)
        {
            ResolveReferences();

            UpgradeGrowthData currentTargetUpdateData = GetTargetUpdateData(upgradeType);

            if (currentTargetUpdateData == null)
                return false;

            if (IsContentUpgrade(upgradeType))
            {
                if (playerProgression == null || !playerProgression.TryAllocatePoint(upgradeType)) return false;
                SyncContentUpgrades();
                Bus<UpgradeEvent>.Raise(new UpgradeEvent(MainShipUpgradeData));
                return true;
            }

            if (currencyManager == null)
            {
                Debug.LogError($"{nameof(ShipUpgradeManager)} needs a {nameof(CurrencyManager)}.", this);
                return false;
            }

            long cost = currentTargetUpdateData.CurrentCost;
            if (cost <= 0)
            {
                Debug.LogError($"{upgradeType} upgrade cost must be greater than zero.", this);
                return false;
            }

            if (!currencyManager.TrySpendCurrency(currentTargetUpdateData.currencyType, cost))
                return false;

            currentTargetUpdateData.level++;
            AddUpgradeValue(upgradeType, currentTargetUpdateData.IncreaseValue);

            currentTargetUpdateData.CurrentCost = CalculateNextCost(
                currentTargetUpdateData.CurrentCost,
                currentTargetUpdateData.costGrowthRate);
            currentTargetUpdateData.IncreaseValue *= currentTargetUpdateData.increaseGrowthRate;

            Bus<UpgradeEvent>.Raise(new UpgradeEvent(MainShipUpgradeData));

            return true;
        }

        public UpgradeGrowthData GetTargetUpdateData(MainShipUpgradeType upgradeType)
        {
            foreach (UpgradeGrowthData data in upgradeGrowthDatas)
            {
                if (data.upgradeType == upgradeType)
                    return data;
            }

            return null;
        }

        private void DebugUpgrade(MainShipUpgradeType upgradeType)
        {
            UpgradeGrowthData currentTargetUpdateData = GetTargetUpdateData(upgradeType);

            if (currentTargetUpdateData == null)
            {
                Debug.LogWarning($"Debug upgrade data not found: {upgradeType}", this);
                return;
            }

            currentTargetUpdateData.level++;
            AddUpgradeValue(upgradeType, currentTargetUpdateData.IncreaseValue);

            currentTargetUpdateData.CurrentCost = CalculateNextCost(
                currentTargetUpdateData.CurrentCost,
                currentTargetUpdateData.costGrowthRate);
            currentTargetUpdateData.IncreaseValue *= currentTargetUpdateData.increaseGrowthRate;

            Bus<UpgradeEvent>.Raise(new UpgradeEvent(MainShipUpgradeData));
            Debug.Log(
                $"Debug Upgrade {upgradeType} / AttackPower: {_mainShipUpgradeData.attackPowerPercent}% / AttackSpeed: {_mainShipUpgradeData.attackSpeedPercent}%",
                this);
        }

        private void AddUpgradeValue(MainShipUpgradeType upgradeType, float value)
        {
            switch (upgradeType)
            {
                case MainShipUpgradeType.Health:
                    _mainShipUpgradeData.health += value;
                    break;

                case MainShipUpgradeType.AttackPowerPercent:
                    _mainShipUpgradeData.attackPowerPercent += value;
                    break;

                case MainShipUpgradeType.AttackSpeedPercent:
                    _mainShipUpgradeData.attackSpeedPercent += value;
                    break;

                case MainShipUpgradeType.CargoCapacity:
                    _mainShipUpgradeData.cargoCapacity += value;
                    break;

                case MainShipUpgradeType.Luck:
                    _mainShipUpgradeData.luck += value;
                    break;

                case MainShipUpgradeType.CommanderGaugeMax:
                    _mainShipUpgradeData.commanderGaugeMax += value;
                    break;

                case MainShipUpgradeType.CommanderGaugeRecoveryPerSecond:
                    _mainShipUpgradeData.commanderGaugeRecoveryPerSecond += value;
                    break;

                case MainShipUpgradeType.HealthRecoveryPerSecond:
                    _mainShipUpgradeData.healthRecoveryPerSecond += value;
                    break;

                case MainShipUpgradeType.PursuitMaxSpeed:
                    _mainShipUpgradeData.pursuitMaxSpeed += value;
                    break;

                case MainShipUpgradeType.PursuitAcceleration:
                    _mainShipUpgradeData.pursuitAcceleration += value;
                    break;

                default:
                    throw new ArgumentOutOfRangeException(nameof(upgradeType), upgradeType, null);
            }
        }

        private void HandleRefreshStatsEvent(RefreshMainShipStatsEvent evt)
        {
            Bus<UpgradeEvent>.Raise(new UpgradeEvent(MainShipUpgradeData));
        }

        private void ResolveReferences()
        {
            if (currencyManager == null)
                currencyManager = CurrencyManager.Instance;
        }

        private static long CalculateNextCost(long currentCost, float growthRate)
        {
            if (currentCost <= 0)
                return 1;

            if (float.IsNaN(growthRate) || float.IsInfinity(growthRate) || growthRate < 1f)
                return currentCost;

            double nextCost = Math.Ceiling(currentCost * (double)growthRate);

            if (double.IsInfinity(nextCost) || nextCost >= long.MaxValue)
                return long.MaxValue;

            return Math.Max(currentCost, (long)nextCost);
        }
    }
}

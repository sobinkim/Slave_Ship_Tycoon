using System;
using SB.Core.EventBus;
using SB.Scripts.Upgrade;
using UnityEngine;

namespace SB.Scripts.Progression
{
    [DisallowMultipleComponent]
    public sealed class PlayerProgressionManager : MonoBehaviour
    {
        [Header("Experience curve")]
        [SerializeField, Min(1), Tooltip("레벨 1에서 2로 오르는 데 필요한 경험치")]
        private long firstLevelExperience = 100;
        [SerializeField, Min(1f), Tooltip("레벨마다 필요 경험치에 곱하는 배율")]
        private float experienceGrowthRate = 1.2f;
        [Header("Progress")]
        [SerializeField, Min(1)] private int level = 1;
        [SerializeField, Min(0)] private long experience;
        [SerializeField, Min(0)] private int availablePoints;
        [SerializeField, Min(0)] private int pursuitSpeedPoints;
        [SerializeField, Min(0)] private int pursuitAccelerationPoints;
        public int Level => level;
        public long Experience => experience;
        public int AvailablePoints => availablePoints;
        public long RequiredExperience => GetRequiredExperience(level);

        private void Awake()
        {
            level = Math.Max(1, level);
            availablePoints = Math.Max(0, availablePoints);
            pursuitSpeedPoints = Math.Max(0, pursuitSpeedPoints);
            pursuitAccelerationPoints = Math.Max(0, pursuitAccelerationPoints);
            experience = Math.Max(0, Math.Min(experience, RequiredExperience - 1));
        }

        public long GetRequiredExperience(int targetLevel)
        {
            double rate = float.IsNaN(experienceGrowthRate) || float.IsInfinity(experienceGrowthRate)
                ? 1d : Math.Round(Math.Max(1d, experienceGrowthRate), 6);
            double required = Math.Max(1L, firstLevelExperience) * Math.Pow(rate, Math.Max(0, targetLevel - 1));
            return double.IsInfinity(required) || required >= long.MaxValue ? long.MaxValue : (long)Math.Ceiling(required);
        }

        public void AddExperience(long amount)
        {
            if (amount <= 0 || level == int.MaxValue) return;
            int previousLevel = level;
            while (amount > 0 && level < int.MaxValue)
            {
                long remaining = RequiredExperience - experience;
                if (amount < remaining)
                {
                    experience += amount;
                    break;
                }
                amount -= remaining;
                experience = 0;
                level++;
                if (availablePoints < int.MaxValue) availablePoints++;
            }
            RaiseChanged(level - previousLevel);
        }

        public int GetAllocatedPoints(MainShipUpgradeType type) => type switch
        {
            MainShipUpgradeType.PursuitMaxSpeed => pursuitSpeedPoints,
            MainShipUpgradeType.PursuitAcceleration => pursuitAccelerationPoints,
            _ => 0
        };

        public bool TryAllocatePoint(MainShipUpgradeType type)
        {
            if (availablePoints <= 0 || GetAllocatedPoints(type) == int.MaxValue) return false;
            switch (type)
            {
                case MainShipUpgradeType.PursuitMaxSpeed: pursuitSpeedPoints++; break;
                case MainShipUpgradeType.PursuitAcceleration: pursuitAccelerationPoints++; break;
                default: return false;
            }
            availablePoints--;
            RaiseChanged(0);
            return true;
        }

        private void RaiseChanged(int levelsGained) => Bus<PlayerProgressionChangedEvent>.Raise(
            new PlayerProgressionChangedEvent(level, experience, RequiredExperience, availablePoints, levelsGained));

    }
}

using SB.Scripts.Reward;
using SB.Scripts;
using SB.Scripts.Commander;
using UnityEngine;

namespace SB.Core.EventBus
{
    public readonly struct EnemyRewardDropRequestedEvent : IEvent
    {
        public readonly EnemyRewardType RewardType;
        public readonly Vector3 DropPosition;
        public readonly bool DropCurrency;
        public readonly float SurfaceY;
        public readonly bool DropFruitKey;

        public EnemyRewardDropRequestedEvent(EnemyRewardType rewardType, Vector3 dropPosition,
            bool dropCurrency = true, float? surfaceY = null, bool dropFruitKey = false)
        {
            RewardType = rewardType;
            DropPosition = dropPosition;
            DropCurrency = dropCurrency;
            SurfaceY = surfaceY ?? dropPosition.y;
            DropFruitKey = dropFruitKey;
        }
    }

    public readonly struct SeaCreatureSpawnedEvent : IEvent
    {
        public readonly SeaCreatureEnemy Creature;

        public SeaCreatureSpawnedEvent(SeaCreatureEnemy creature) => Creature = creature;
    }

    public readonly struct FruitKeyDroppedEvent : IEvent
    {
        public readonly Vector3 Origin;
        public readonly float SurfaceY;

        public FruitKeyDroppedEvent(Vector3 origin, float surfaceY)
        {
            Origin = origin;
            SurfaceY = surfaceY;
        }
    }

    public readonly struct CaptainFruitAcquiredEvent : IEvent
    {
        public readonly CommanderSkillData Fruit;

        public CaptainFruitAcquiredEvent(CommanderSkillData fruit) => Fruit = fruit;
    }

    public readonly struct SeaCreatureEncounterClearedEvent : IEvent
    {
    }
}

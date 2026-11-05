using SB.Scripts.Reward;
using UnityEngine;

namespace SB.Core.EventBus
{
    public readonly struct EnemyRewardDropRequestedEvent : IEvent
    {
        public readonly EnemyRewardType RewardType;
        public readonly Vector3 DropPosition;
        public readonly bool DropCurrency;

        public EnemyRewardDropRequestedEvent(EnemyRewardType rewardType, Vector3 dropPosition, bool dropCurrency = true)
        {
            RewardType = rewardType;
            DropPosition = dropPosition;
            DropCurrency = dropCurrency;
        }
    }
}

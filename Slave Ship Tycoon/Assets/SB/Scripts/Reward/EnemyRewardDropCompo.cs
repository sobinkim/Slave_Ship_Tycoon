using SB.Core;
using SB.Core.EventBus;
using SB.Scripts.Currency;
using UnityEngine;

namespace SB.Scripts.Reward
{
    public class EnemyRewardDropCompo : EntityComponent
    {
        [SerializeField] private EnemyRewardType rewardType;
        [SerializeField] private Transform dropPosition;
        [SerializeField, Tooltip("끄면 같은 보상표의 경험치만 지급하고 재화는 지급하지 않습니다.")]
        private bool dropCurrency = true;
        
        private bool hasDropped;
        private static readonly int FruitGlowId = Shader.PropertyToID("_FruitCarrierGlow");
        private SpriteRenderer[] fruitRenderers;
        private MaterialPropertyBlock fruitProperties;
        private bool carriesFruitKey;
        internal bool CanCarryFruitKey => dropCurrency && rewardType != EnemyRewardType.Boss &&
            !hasDropped && !carriesFruitKey;
        
        public EnemyRewardType RewardType => rewardType;

        private void OnEnable()
        {
            hasDropped = false;
        }

        private void OnDisable() => ClearFruit();

        internal void TryCarryFruitKey()
        {
            if (!CanCarryFruitKey || Owner == null) return;
            carriesFruitKey = true;
            fruitRenderers = Owner.GetComponentsInChildren<SpriteRenderer>(true);
            SetFruitGlow(Time.time + 1f);
        }

        private void SetFruitGlow(float startedAt)
        {
            fruitProperties ??= new MaterialPropertyBlock();
            foreach (SpriteRenderer renderer in fruitRenderers)
            {
                if (renderer == null || renderer.sharedMaterial == null ||
                    !renderer.sharedMaterial.HasProperty(FruitGlowId)) continue;
                renderer.GetPropertyBlock(fruitProperties);
                fruitProperties.SetFloat(FruitGlowId, startedAt);
                renderer.SetPropertyBlock(fruitProperties);
            }
        }

        private void ClearFruit()
        {
            if (fruitRenderers != null) SetFruitGlow(0f);
            fruitRenderers = null;
            carriesFruitKey = false;
        }

        public void DropReward()
        {
            if (hasDropped)
                return;

            hasDropped = true;
            bool dropFruitKey = carriesFruitKey;
            ClearFruit();
            
            Vector3 position = dropPosition != null ? dropPosition.position : transform.position;
            var water = GetComponentInChildren<ShipWaterContact>();
            float surfaceY = GetComponentInParent<SeaCreatureEnemy>() is SeaCreatureEnemy creature
                ? creature.RewardWaterY
                : water != null && water.isActiveAndEnabled ? water.SurfaceWorldY : transform.position.y;
            Bus<EnemyRewardDropRequestedEvent>.Raise(
                new EnemyRewardDropRequestedEvent(rewardType, position, dropCurrency, surfaceY, dropFruitKey));
        }
    }
}

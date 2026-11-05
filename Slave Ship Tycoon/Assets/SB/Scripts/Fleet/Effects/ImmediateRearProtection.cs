using System.Collections.Generic;
using UnityEngine;

namespace SB.Scripts.Fleet.Effects
{
    [CreateAssetMenu(menuName = "Fleet/Effects/Immediate Rear Protection")]
    public sealed class ImmediateRearProtection : FleetEffectDefinition
    {
        [SerializeField, Tooltip("전열에 배치된 공급 함선만 보호를 제공합니다.")]
        private bool requireFrontLine = true;
        [SerializeField, Range(0.01f, 1f), Tooltip("보호 중인 함선이 받는 피해 배율입니다. 0.7은 피해 30% 감소입니다.")]
        private float protectedDamageMultiplier = .7f;
        public override bool BlocksDirectTargeting => true;
        public override float IncomingDamageMultiplier => protectedDamageMultiplier;
        public override string FormationDescription =>
            (requireFrontLine ? "전열 배치 시 " : string.Empty) + $"같은 행 바로 뒤 한 칸 보호 · 받는 피해 {(1f - protectedDamageMultiplier) * 100f:0.#}% 감소";

        public override bool AffectsFormationSlot(Vector2Int sourceSlot, Vector2Int targetSlot, bool sourceIsEnemy)
        {
            int frontColumn = sourceIsEnemy ? 0 : PlayerFleetLoadout.ColumnCount - 1;
            if (sourceSlot.x < 0 || sourceSlot.y < 0 || (requireFrontLine && sourceSlot.x != frontColumn)) return false;
            return targetSlot == sourceSlot + new Vector2Int(sourceIsEnemy ? 1 : -1, 0);
        }

        public override void CollectTargets(Ship source, IReadOnlyList<Ship> allies, List<Ship> targets)
        {
            Vector2Int slot = source.myShipData.SpawnSlot;
            bool isEnemy = source.myShipData.ShipType == ShipType.Enemy;
            foreach (Ship ally in allies)
            {
                if (ally == null || ally == source || !ally.isActiveAndEnabled || ally.IsDead) continue;
                if (AffectsFormationSlot(slot, ally.myShipData.SpawnSlot, isEnemy))
                {
                    targets.Add(ally);
                    return; // Never skip an empty slot or protect another row.
                }
            }
        }
    }
}

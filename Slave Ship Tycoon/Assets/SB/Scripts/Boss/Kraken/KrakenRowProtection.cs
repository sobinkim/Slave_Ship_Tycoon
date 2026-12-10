using System.Collections.Generic;
using SB.Scripts.Fleet.Effects;
using UnityEngine;

namespace SB.Scripts.Boss.Kraken
{
    [CreateAssetMenu(menuName = "SB/Boss/Kraken Row Protection")]
    public sealed class KrakenRowProtection : FleetEffectDefinition
    {
        [SerializeField, Range(.1f, 1f)] private float damageMultiplier = .8f;
        public override bool BlocksDirectTargeting => true;
        public override float IncomingDamageMultiplier => damageMultiplier;
        public override string FormationDescription => "같은 줄 뒤쪽의 크라켄 부위를 보호";
        public override bool AffectsFormationSlot(Vector2Int source, Vector2Int target, bool enemy)
            => enemy && source.x == 0 && source.y == target.y && target.x > source.x;
        public override void CollectTargets(Ship source, IReadOnlyList<Ship> allies, List<Ship> targets)
        {
            foreach (Ship candidate in allies)
                if (candidate is KrakenPartEnemy && candidate != source && !candidate.IsDead &&
                    AffectsFormationSlot(source.myShipData.SpawnSlot, candidate.myShipData.SpawnSlot, true))
                    targets.Add(candidate);
        }
    }
}

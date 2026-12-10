using UnityEngine;

namespace SB.Scripts.Commander
{
    [CreateAssetMenu(fileName = "FleetIronclad", menuName = "SB/Commander/Skill/Fleet Ironclad")]
    public sealed class FleetIroncladSkillData : CommanderSkillData
    {
        [SerializeField, Range(0.05f, 1f)] private float incomingDamageMultiplier = 0.5f;
        [SerializeField] private FleetIroncladShield shieldPrefab;
        [SerializeField, Range(0.2f, 1f)] private float shieldDiameterRatio = 0.58f;
        [SerializeField, Range(-0.5f, 0.5f)] private float shieldForwardOffset;
        [SerializeField, Range(0f, 1f)] private float shieldHeightAboveWaterline = 0.48f;

        public override CommanderSkillType SkillType => CommanderSkillType.FleetIronclad;
        public override CommanderSkillCategory Category => CommanderSkillCategory.Support;
        public override string Description => $"살아 있는 아군 함대 전체가 {Duration:0.#}초 동안 받는 피해 {(1f - incomingDamageMultiplier) * 100f:0.#}% 감소.";
        internal float IncomingDamageMultiplier => incomingDamageMultiplier;
        internal FleetIroncladShield ShieldPrefab => shieldPrefab;
        internal float ShieldDiameterRatio => shieldDiameterRatio;
        internal float ShieldForwardOffset => shieldForwardOffset;
        internal float ShieldHeightAboveWaterline => shieldHeightAboveWaterline;
        internal override ICommanderSkillEffect CreateEffect() => new FleetIroncladSkillEffect(this);
    }
}

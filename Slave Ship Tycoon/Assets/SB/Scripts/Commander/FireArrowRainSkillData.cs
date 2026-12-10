using UnityEngine;

namespace SB.Scripts.Commander
{
    [CreateAssetMenu(fileName = "FireArrowRain", menuName = "SB/Commander/Skill/Fire Arrow Rain")]
    public sealed class FireArrowRainSkillData : CommanderSkillData
    {
        [SerializeField] private Sprite arrowSprite;
        [SerializeField] private Material effectsMaterial;
        [SerializeField, Min(0.01f)] private float trailSeconds = 0.10f;
        [SerializeField, Min(0.01f)] private float impactSeconds = 0.30f;
        [SerializeField, Min(1)] private int arrowCount = 16;
        [SerializeField, Min(0f)] private float dropWindow = 0.085f;
        [SerializeField, Min(0.01f)] private float fallSeconds = 0.32f;
        [SerializeField, Range(0f, 0.5f)] private float fallTimeVariation = 0.2f;
        [SerializeField, Min(0.1f)] private float fallHeight = 4.5f;
        [SerializeField, Range(-75f, 75f)] private float fallAngleFromVertical = 28f;
        [SerializeField, Min(0.1f)] private float arrowSize = 0.9f;
        [SerializeField, Min(0.1f)] private float flameSize = 1.32f;
        [SerializeField, Min(0f)] private float damagePerHit = 105f;
        [SerializeField, Min(0.01f)] private float hitRadius = 0.5f;
        [SerializeField, Min(0f)] private float impactShakeDistance = 0.085f;
        [SerializeField, Min(0f)] private float impactShakeDuration = 0.15f;

        public override CommanderSkillType SkillType => CommanderSkillType.FireArrowRain;
        public override CommanderSkillCategory Category => CommanderSkillCategory.Attack;
        internal Sprite ArrowSprite => arrowSprite;
        internal Material EffectsMaterial => effectsMaterial;
        internal float TrailSeconds => trailSeconds;
        internal float ImpactSeconds => impactSeconds;
        internal int ArrowCount => arrowCount;
        internal float DropWindow => dropWindow;
        internal float FallSeconds => fallSeconds;
        internal float FallTimeVariation => fallTimeVariation;
        internal float FallHeight => fallHeight;
        internal float FallAngleFromVertical => fallAngleFromVertical;
        internal float ArrowSize => arrowSize;
        internal float FlameSize => flameSize;
        internal float DamagePerHit => damagePerHit;
        internal float HitRadius => hitRadius;
        internal float ImpactShakeDistance => impactShakeDistance;
        internal float ImpactShakeDuration => impactShakeDuration;
        internal override ICommanderSkillEffect CreateEffect() => new FireArrowRainSkillEffect(this);
    }
}

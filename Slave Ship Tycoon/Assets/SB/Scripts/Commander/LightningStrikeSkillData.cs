using UnityEngine;

namespace SB.Scripts.Commander
{
    [CreateAssetMenu(fileName = "LightningStrike", menuName = "SB/Commander/Skill/Lightning Strike")]
    public sealed class LightningStrikeSkillData : CommanderSkillData
    {
        [Header("Lightning")]
        [SerializeField, Min(0f), Tooltip("적 한 대상에 적용할 기본 피해량입니다.")]
        private float damage = 35f;
        [SerializeField, Min(0.01f), Tooltip("번개 한 줄이 내려오는 시간입니다.")]
        private float descentDuration = 0.08f;
        [SerializeField, Min(0.01f), Tooltip("낙뢰 묶음 사이의 시간입니다.")]
        private float volleyInterval = 0.12f;
        [SerializeField, Min(0.01f)] private float boltFadeDuration = 0.10f;
        [SerializeField, Min(0f)] private float impactShakeDistance = 0.14f;
        [SerializeField, Min(0f)] private float impactShakeDuration = 0.085f;
        [SerializeField, Min(0.1f), Tooltip("피격점에서 번개 시작점까지의 월드 높이입니다.")]
        private float strikeHeight = 9f;
        [SerializeField, Min(0.01f)] private float impactVisualDuration = 0.19f;
        [SerializeField, Min(0.1f), Tooltip("착탄 스프라이트 캔버스의 월드 너비입니다.")]
        private float impactVisualWidth = 2.2f;
        [SerializeField] private Sprite[] descentFrames = System.Array.Empty<Sprite>();
        [SerializeField] private Sprite[] boltFadeFrames = System.Array.Empty<Sprite>();
        [SerializeField] private Sprite[] impactFrames = System.Array.Empty<Sprite>();
        [SerializeField, Min(0.01f), Tooltip("낙뢰에 맞은 적의 몸을 타고 전기가 흐르는 시간입니다.")]
        private float hitArcDuration = 0.17f;
        [SerializeField, Min(0.1f), Tooltip("적 몸체 크기에 대한 피격 전기 캔버스의 배율입니다.")]
        private float hitArcBodyScale = 1.65f;
        [SerializeField] private Sprite[] hitArcFrames = System.Array.Empty<Sprite>();

        public float Damage => damage;
        public override string Description => $"{base.Description} 대상당 피해 {Damage:0.#}.";
        internal float DescentDuration => descentDuration;
        internal float VolleyInterval => volleyInterval;
        internal float BoltFadeDuration => boltFadeDuration;
        internal float ImpactShakeDistance => impactShakeDistance;
        internal float ImpactShakeDuration => impactShakeDuration;
        internal float StrikeHeight => strikeHeight;
        internal float ImpactVisualDuration => impactVisualDuration;
        internal float ImpactVisualWidth => impactVisualWidth;
        internal float AfterImpactDuration => Mathf.Max(
            Mathf.Max(BoltFadeDuration, ImpactVisualDuration), hitArcFrames.Length > 0 ? hitArcDuration : 0f);
        internal Sprite[] DescentFrames => descentFrames;
        internal Sprite[] BoltFadeFrames => boltFadeFrames;
        internal Sprite[] ImpactFrames => impactFrames;
        internal float HitArcDuration => hitArcDuration;
        internal float HitArcBodyScale => hitArcBodyScale;
        internal Sprite[] HitArcFrames => hitArcFrames;

        public override CommanderSkillType SkillType => CommanderSkillType.LightningStrike;
        public override CommanderSkillCategory Category => CommanderSkillCategory.Attack;

        internal override ICommanderSkillEffect CreateEffect() => new LightningStrikeSkillEffect(this);
    }
}

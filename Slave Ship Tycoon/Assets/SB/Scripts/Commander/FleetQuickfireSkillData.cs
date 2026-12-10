using UnityEngine;

namespace SB.Scripts.Commander
{
    [CreateAssetMenu(fileName = "FleetQuickfire", menuName = "SB/Commander/Skill/Fleet Quickfire")]
    public sealed class FleetQuickfireSkillData : CommanderSkillData
    {
        [SerializeField, Min(1f)] private float attackSpeedMultiplier = 3f;
        [SerializeField, Min(1f), Tooltip("Flight speed multiplier captured when a buffed ship fires.")]
        private float projectileSpeedMultiplier = 1.5f;
        [Header("Activation feedback")]
        [SerializeField, Min(0f)] private float activationFocusDuration = 0.32f;
        [Header("Hull effect")]
        [SerializeField, Tooltip("Looping upward streaks shown on each buffed ship.")]
        private Sprite[] effectFrames = System.Array.Empty<Sprite>();
        [SerializeField, Min(1f)] private float effectFramesPerSecond = 28f;
        [SerializeField, Min(1f)] private float effectBodyScale = 1.25f;
        [SerializeField, Min(1f)] private float streakHeightMultiplier = 1.3f;
        [SerializeField, Min(0.01f), Tooltip("Time for the hull streaks to fade after Quickfire expires.")]
        private float effectFadeOutSeconds = 0.36f;
        [SerializeField] private Material streakMaterial;
        [SerializeField] private ParticleSystem sparksPrefab;

        public override CommanderSkillType SkillType => CommanderSkillType.FleetQuickfire;
        public override CommanderSkillCategory Category => CommanderSkillCategory.Support;
        public override string Description => $"{base.Description} 공격 속도 {attackSpeedMultiplier:0.##}배.";

        internal float AttackSpeedMultiplier => attackSpeedMultiplier;
        internal float ProjectileSpeedMultiplier => projectileSpeedMultiplier;
        internal float ActivationFocusDuration => activationFocusDuration;
        internal Sprite[] EffectFrames => effectFrames;
        internal float EffectFramesPerSecond => effectFramesPerSecond;
        internal float EffectBodyScale => effectBodyScale;
        internal float StreakHeightMultiplier => streakHeightMultiplier;
        internal float EffectFadeOutSeconds => effectFadeOutSeconds;
        internal Material StreakMaterial => streakMaterial;
        internal ParticleSystem SparksPrefab => sparksPrefab;

        internal override ICommanderSkillEffect CreateEffect() => new FleetQuickfireSkillEffect(this);
    }
}

using UnityEngine;
using UnityEngine.Serialization;

namespace SB.Scripts.Commander
{
    [CreateAssetMenu(fileName = "Frost", menuName = "SB/Commander/Skill/Frost")]
    public sealed class FrostSkillData : CommanderSkillData
    {
        [Header("Ice Armor Passive")]
        [SerializeField, Range(0f, 0.95f), Tooltip("Fraction of incoming damage prevented on the equipped ship.")]
        private float armorDamageReduction = 0.2f;
        [SerializeField, Range(0f, 0.95f), Tooltip("Fraction of attack speed lost by the equipped ship while the armor is active.")]
        private float armorAttackSpeedReduction = 0.2f;

        [Header("Thaw")]
        [SerializeField, Min(0f), Tooltip("How long remaining ice takes to melt and enemy speeds take to recover.")]
        private float slowSeconds = 2.4f;
        [SerializeField, Min(0f), Tooltip("Time for the full ice coat to recede to patches when the enemy breaks free.")]
        private float iceReleaseSeconds = 0.16f;
        [SerializeField, Min(0f), Tooltip("Time the remaining ice holds its shape before melting.")]
        private float iceHoldSeconds = 0.38f;
        [SerializeField, Range(0.05f, 1f), Tooltip("Creature movement speed immediately after breaking free, as a fraction of normal.")]
        private float slowMovementMultiplier = 0.55f;
        [SerializeField, Range(0.05f, 1f), Tooltip("Enemy attack speed immediately after breaking free, as a fraction of normal.")]
        private float slowAttackSpeedMultiplier = 0.55f;
        [SerializeField, Min(0.01f)] private float thawFadeSeconds = 0.75f;

        [Header("Battle Camera")]
        [SerializeField] private Shader frostBorderShader;
        [SerializeField, Range(0f, 1f), Tooltip("Desaturation of the water during the casting blackout and the start of the freeze wave.")]
        private float castSeaDesaturation = 0.72f;
        [SerializeField, Min(0.01f)] private float freezeInSeconds = 0.72f;
        [SerializeField, Min(0f), Tooltip("Distance in world units between the frontmost allied hull and the freezing wave.")]
        private float fleetFrontClearance = 0.02f;
        [SerializeField, Tooltip("Visible battle area in camera viewport coordinates, measured from the bottom.")]
        private Rect battleViewport = new(0f, 0.41f, 1f, 0.55f);
        [SerializeField, Range(0f, 1f)] private float borderOpacity = 0.72f;
        [SerializeField, Range(0f, 1f)] private float seaIceStrength = 0.66f;
        [FormerlySerializedAs("seaGlintStrength")]
        [SerializeField, Range(0f, 1f), Tooltip("Strength of the light emitted by the ice and its spreading wave.")]
        private float seaGlowStrength = 0.8f;

        public override CommanderSkillType SkillType => CommanderSkillType.Frost;
        public override CommanderSkillCategory Category => CommanderSkillCategory.Attack;
        public override string Description => $"{base.Description} 빙결 {Duration:0.##}초. 해빙 후 {SlowSeconds:0.##}초 동안 공격속도가 회복됩니다. 크리쳐는 이동속도도 함께 회복됩니다.";

        internal float ArmorDamageReduction => armorDamageReduction;
        internal float ArmorAttackSpeedReduction => armorAttackSpeedReduction;
        internal float SlowSeconds => Mathf.Max(0f, slowSeconds);
        internal float IceReleaseSeconds => iceReleaseSeconds;
        internal float IceHoldSeconds => iceHoldSeconds;
        internal float SlowMovementMultiplier => slowMovementMultiplier;
        internal float SlowAttackSpeedMultiplier => Mathf.Clamp(slowAttackSpeedMultiplier, 0.05f, 1f);
        internal float ThawFadeSeconds => Mathf.Max(0.01f, thawFadeSeconds);
        internal Shader FrostBorderShader => frostBorderShader;
        internal override float CastSeaDesaturation => castSeaDesaturation;
        internal float FreezeInSeconds => Mathf.Max(0.01f, freezeInSeconds);
        internal float FleetFrontClearance => fleetFrontClearance;
        internal Rect BattleViewport => battleViewport;
        internal float BorderOpacity => borderOpacity;
        internal float SeaIceStrength => seaIceStrength;
        internal float SeaGlowStrength => seaGlowStrength;

        internal override ICommanderSkillEffect CreateEffect() => new FrostSkillEffect(this);
    }
}

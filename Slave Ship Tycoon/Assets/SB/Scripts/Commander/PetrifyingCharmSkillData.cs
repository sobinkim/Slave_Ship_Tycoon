using UnityEngine;

namespace SB.Scripts.Commander
{
    [CreateAssetMenu(fileName = "PetrifyingCharm", menuName = "SB/Commander/Skill/Petrifying Charm")]
    public sealed class PetrifyingCharmSkillData : CommanderSkillData
    {
        [Header("Charm Cast")]
        [SerializeField, Range(0f, 1f)] private float heartOpacity = 0.80f;
        [SerializeField, Min(0.01f)] private float heartGrowthSeconds = 0.42f;
        [SerializeField, Min(1)] private int heartPulseCount = 3;
        [SerializeField, Min(0f), Tooltip("Camera displacement in world units at the strongest heartbeat during charge.")]
        private float chargeShakeDistance = 0.21f;
        [SerializeField, Min(0.01f), Tooltip("Seconds the burst core flashes at the moment the heart ruptures.")]
        private float burstFlashSeconds = 0.2f;
        [SerializeField, Min(0f)] private float burstShakeDistance = 0.65f;
        [SerializeField, Min(0f)] private float burstShakeSeconds = 0.13f;
        [SerializeField, Min(0f), Tooltip("Hold the initial burst pose before launching the small hearts.")]
        private float burstHitStopSeconds = 1f / 30f;
        [SerializeField, Range(0f, 0.2f), Tooltip("Camera magnification added before the large heart bursts.")]
        private float burstZoomAmount = 0.08f;
        [SerializeField, Min(0.01f)] private float burstZoomInSeconds = 0.08f;
        [SerializeField, Min(0.01f)] private float burstZoomOutSeconds = 0.14f;
        [SerializeField] private Vector2 heartFlightSeconds = new(0.15f, 0.26f);
        [Header("Petrification")]
        [SerializeField, Min(0.01f)] private float petrifySeconds = 0.5f;
        [SerializeField, Min(0f)] private float petrifyTimingVariation = 0.1f;
        [SerializeField, Min(0f)] private float minimumFreezeInterval = 0.065f;
        [SerializeField, Min(0.01f)] private float releaseSeconds = 0.3f;
        [SerializeField] private Sprite heartSprite;
        [SerializeField] private Sprite stoneShardSprite;
        [SerializeField] private Material plainSpriteStoneMaterial;
        [SerializeField, Min(0f), Tooltip("Camera kick distance when the first target finishes petrifying.")]
        private float impactShakeDistance = 0.065f;
        [SerializeField, Min(0f)] private float impactShakeSeconds = 0.10f;

        public override CommanderSkillType SkillType => CommanderSkillType.PetrifyingCharm;
        public override CommanderSkillCategory Category => CommanderSkillCategory.Attack;
        internal float HeartGrowthSeconds => Mathf.Max(0.01f, heartGrowthSeconds);
        internal float HeartOpacity => heartOpacity;
        internal int HeartPulseCount => Mathf.Max(1, heartPulseCount);
        internal float ChargeShakeDistance => chargeShakeDistance;
        internal float BurstFlashSeconds => Mathf.Max(0.01f, burstFlashSeconds);
        internal float BurstShakeDistance => burstShakeDistance;
        internal float BurstShakeSeconds => burstShakeSeconds;
        internal float BurstHitStopSeconds => Mathf.Max(0f, burstHitStopSeconds);
        internal float BurstZoomAmount => burstZoomAmount;
        internal float BurstZoomInSeconds => Mathf.Max(0.01f, burstZoomInSeconds);
        internal float BurstZoomOutSeconds => Mathf.Max(0.01f, burstZoomOutSeconds);
        internal Vector2 HeartFlightSeconds => new(Mathf.Max(0.01f, heartFlightSeconds.x),
            Mathf.Max(0.01f, heartFlightSeconds.x, heartFlightSeconds.y));
        internal float PetrifySeconds => Mathf.Max(0.01f, petrifySeconds);
        internal float PetrifyTimingVariation => petrifyTimingVariation;
        internal float MinimumFreezeInterval => minimumFreezeInterval;
        internal float ReleaseSeconds => Mathf.Max(0.01f, releaseSeconds);
        internal Sprite HeartSprite => heartSprite;
        internal Sprite StoneShardSprite => stoneShardSprite;
        internal Material PlainSpriteStoneMaterial => plainSpriteStoneMaterial;
        public override string Description => $"{base.Description} 정지 {Duration:0.##}초.";
        internal float ImpactShakeDistance => impactShakeDistance;
        internal float ImpactShakeSeconds => impactShakeSeconds;

        internal override ICommanderSkillEffect CreateEffect() => new PetrifyingCharmSkillEffect(this);
    }
}

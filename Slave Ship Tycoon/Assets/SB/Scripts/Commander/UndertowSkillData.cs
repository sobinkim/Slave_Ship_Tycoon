using UnityEngine;
using UnityEngine.Serialization;

namespace SB.Scripts.Commander
{
    [CreateAssetMenu(fileName = "Undertow", menuName = "SB/Commander/Skill/Undertow")]
    public sealed class UndertowSkillData : CommanderSkillData
    {
        [SerializeField, Range(0.01f, 1f), Tooltip("Fraction of eligible visible enemies grabbed per cast, rounded to the nearest enemy.")]
        private float targetFraction = 0.7f;
        [SerializeField, Min(0.2f)] private float tugInterval = 0.58f;
        [SerializeField, Min(0f)] private float weakTugDistance = 0.23f;
        [SerializeField, Min(0f)] private float strongTugDistance = 0.62f;
        [SerializeField, Min(0f)] private float targetStagger = 0.075f;
        [SerializeField, Min(0.01f)] private float warningSeconds = 0.22f;
        [SerializeField, Min(0.01f)] private float reachSeconds = 0.30f;
        [SerializeField, Min(0f), Tooltip("How long the raised hand gestures before reaching for the target.")]
        private float gestureSeconds = 0.44f;
        [SerializeField, Min(0.01f), Tooltip("How long the raised hand takes to reach down to the target.")]
        private float grabReachSeconds = 0.14f;
        [SerializeField, Min(0f), Tooltip("Extra height at the top of the reach, in hand heights.")]
        private float extraReachHeight = 0.32f;
        [SerializeField, Min(0f), Tooltip("How long the hand braces against the target before dragging it under.")]
        private float gripSeconds = 0.16f;
        [SerializeField, Min(0f), Tooltip("Downward camera displacement on the first grab, in world units.")]
        private float gripShakeDistance = 0.22f;
        [SerializeField, Min(0f), Tooltip("Seconds for the camera to recover from the grab.")]
        private float gripShakeSeconds = 0.14f;
        [SerializeField, Min(0.01f)] private float pullSeconds = 0.78f;
        [SerializeField, Min(0f)] private float submergedSeconds = 0.16f;
        [SerializeField, Min(0.01f)] private float riseSeconds = 0.78f;
        [SerializeField, Min(0.01f)] private float releaseSeconds = 0.35f;
        [SerializeField, Min(0.1f)] private float handScale = 1.32f;
        [SerializeField, Range(0.1f, 1f), Tooltip("Scale of the hand and surface effects on the long marlin silhouette.")]
        private float marlinEffectScale = 0.70f;
        [SerializeField, Min(0.1f), Tooltip("Maximum Undertow effect width relative to the height of a marlin above water.")]
        private float marlinEffectWidthToHeight = 1.9f;
        [FormerlySerializedAs("soulSplashHeight")]
        [FormerlySerializedAs("resurfaceEffectHeight")]
        [SerializeField, Min(0.1f)] private float portalMistHeight = 1.20f;
        [SerializeField, Min(0.01f), Tooltip("Time for the mist to grow from the waterline to its full height.")]
        private float portalMistRiseSeconds = 0.30f;
        [SerializeField, Min(0.01f), Tooltip("Time for the resurfacing portal mist to grow from the waterline.")]
        private float resurfaceMistRiseSeconds = 0.65f;
        [SerializeField, Min(0.01f), Tooltip("Time for the spirit to form after the target breaks the surface.")]
        private float spiritFormSeconds = 0.38f;
        [SerializeField, Range(0f, 1f)] private float spiritOpacity = 0.58f;
        [SerializeField, Min(0.1f)] private float spiritSize = 1.28f;
        [SerializeField, Min(0.01f)] private float resurfacePlumeSeconds = 0.78f;
        [SerializeField, Min(0.01f)] private float resurfaceMistFadeSeconds = 0.66f;
        [SerializeField, Min(0.01f)] private float resurfaceEffectSeconds = 0.20f;
        [SerializeField, Min(0.01f)] private float resurfaceEffectFade = 0.12f;

        [Header("Sprites")]
        [SerializeField] private Sprite reachingHand;
        [SerializeField] private Sprite grabbingHand;
        [SerializeField] private Sprite graspingFingertips;
        [SerializeField] private Sprite ripple;
        [SerializeField] private Sprite spirit;
        [FormerlySerializedAs("resurfaceAura")]
        [SerializeField, Tooltip("Centered full-rect sprite used as the surface portal shader canvas.")]
        private Sprite portalCanvas;
        [SerializeField] private Material surfaceSpriteMaterial;

        public override CommanderSkillType SkillType => CommanderSkillType.Undertow;
        public override CommanderSkillCategory Category => CommanderSkillCategory.Attack;
        public override string Description =>
            $"망자의 손이 수면 위의 일반 적 중 {targetFraction * 100f:0.#}%를 끌어내립니다. 다시 떠오른 적은 {Duration:0.##}초 동안 저주에 걸려 간헐적으로 뒤로 끌려갑니다.";

        internal int GetTargetCount(int eligibleCount) =>
            eligibleCount == 0 ? 0 : Mathf.Clamp(Mathf.FloorToInt(eligibleCount * targetFraction + 0.5f), 1, eligibleCount);
        internal float TugInterval => Mathf.Max(0.2f, tugInterval);
        internal float WeakTugDistance => weakTugDistance;
        internal float StrongTugDistance => strongTugDistance;
        internal float TargetStagger => targetStagger;
        internal float ReachStart => warningSeconds;
        internal float GestureStart => ReachStart + reachSeconds;
        internal float GrabReachStart => GestureStart + gestureSeconds;
        internal float GripStart => GrabReachStart + grabReachSeconds;
        internal float GripShakeDistance => gripShakeDistance;
        internal float GripShakeSeconds => gripShakeSeconds;
        internal float ExtraReachHeight => extraReachHeight;
        internal float PullStart => GripStart + gripSeconds;
        internal float SinkEnd => PullStart + pullSeconds;
        internal float RiseStart => SinkEnd + submergedSeconds;
        internal float RiseEnd => RiseStart + riseSeconds;
        internal float ReleaseStart => RiseEnd + Duration;
        internal float End => ReleaseStart + releaseSeconds;
        internal Sprite ReachingHand => reachingHand;
        internal Sprite GrabbingHand => grabbingHand;
        internal Sprite GraspingFingertips => graspingFingertips;
        internal Sprite Ripple => ripple;
        internal Sprite Spirit => spirit;
        internal Sprite PortalCanvas => portalCanvas;
        internal float PortalMistHeight => portalMistHeight;
        internal float PortalMistRiseSeconds => portalMistRiseSeconds;
        internal float ResurfaceMistRiseSeconds => resurfaceMistRiseSeconds;
        internal float SpiritFormSeconds => spiritFormSeconds;
        internal float SpiritOpacity => spiritOpacity;
        internal float SpiritSize => spiritSize;
        internal float ResurfacePlumeSeconds => resurfacePlumeSeconds;
        internal float ResurfaceMistFadeSeconds => resurfaceMistFadeSeconds;
        internal float ResurfaceEffectSeconds => resurfaceEffectSeconds;
        internal float ResurfaceEffectEnd => resurfaceEffectSeconds + resurfaceEffectFade;
        internal float HandScale => handScale;
        internal float MarlinEffectScale => marlinEffectScale;
        internal float MarlinEffectWidthToHeight => marlinEffectWidthToHeight;
        internal Material SurfaceSpriteMaterial => surfaceSpriteMaterial;
        internal bool HasVisuals => reachingHand != null && grabbingHand != null &&
            ripple != null && surfaceSpriteMaterial != null;

        internal override ICommanderSkillEffect CreateEffect() => new UndertowSkillEffect(this);
    }
}

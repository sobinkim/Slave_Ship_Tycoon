using UnityEngine;

namespace SB.Scripts.Boss.Kraken
{
    [CreateAssetMenu(menuName = "SB/Boss/Kraken Attack Profile")]
    public sealed class KrakenAttackProfile : ScriptableObject
    {
        [Header("Underwater ambush timing")]
        [Min(.1f), Tooltip("보스 옆에서 잠수하는 시간")] public float SearchSeconds = .65f;
        [Min(.1f), Tooltip("수중에서 목표 아래로 이동하는 시간")] public float LiftSeconds = .5f;
        [Min(.1f), Tooltip("목표 아래 수면 예고 시간")] public float PrepareSeconds = .85f;
        [Min(.1f), Tooltip("솟구쳐 감싸고 짓누르는 시간")] public float SwingSeconds = .95f;
        [Range(0f, 1f)] public float HitFraction = .65f;
        [Min(.1f)] public float RecoverySeconds = 1.5f;
        [Min(0f)] public float DamageMultiplier = 1f;
        [Header("Ambush presentation and contact")]
        [Min(.1f)] public float DiveDepth = 2.2f;
        [Min(.01f), Tooltip("고정한 접촉점에서 이 거리 밖으로 이동한 목표는 빗나갑니다.")]
        public float ContactRadius = .45f;
        [Min(.1f)] public float ImpactScale = 1.6f;
        [Range(.1f,.8f)] public float ReturnHomeFraction = .6f;
        [Min(.01f)] public float WarningWidth = 1.3f;
        [Min(.01f)] public float WarningDepth = .26f;
        [Min(.1f)] public float AmbushScale = .8f;
        [Min(.1f)] public float MainShipScaleMultiplier = 1.15f;
        [Min(0f), Tooltip("촉수가 선체를 누르는 짧은 시각 반동. 논리 슬롯과 피격점은 움직이지 않습니다.")]
        public float HullPressDepth = .075f;
        [Range(0f,.5f)] public float HullPressRoll = .3f;
        public float ReadyAngle = -28f;
        public float StrikeAngle = 62f;
        public Vector2 GripLocalPosition = new Vector2(-.18f, .86f);
        public float ToolAngle = -15f;
        public Vector2 WindupOffset = new Vector2(.18f,.25f);
        public Vector2 StrikeOffset = new Vector2(-1.20f,-.10f);
    }
}

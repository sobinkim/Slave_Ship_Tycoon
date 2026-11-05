using UnityEngine;

namespace SB.Scripts.Bounty
{
    [CreateAssetMenu(menuName = "SB/Bounty/Pursuit", fileName = "BountyPursuit")]
    public sealed class BountyPursuitDefinition : ScriptableObject
    {
        [SerializeField] private string displayName = "붉은 돛 해적단";
        [SerializeField] private StageEnemyLayout enemyLayout;
        [SerializeField, Range(0, StageEnemyLayout.SlotCount - 1)] private int mainPirateSlot = 4;
        [SerializeField, Min(1)] private float escapeSeconds = 60;
        [SerializeField, Min(0)] private int diamondReward = 25;
        [Header("Pursuit movement")]
        [SerializeField, Min(.01f), Tooltip("적 함대가 목적지 방향으로 순항하는 초당 거리입니다.")]
        private float cruiseSpeed = 3.9f;
        [SerializeField, Min(.01f), Tooltip("적 함대가 간헐적으로 가속할 때의 목표 속도입니다.")]
        private float burstSpeed = 6.2f;
        [SerializeField, Min(.01f)] private float burstDuration = 2.2f;
        [SerializeField, Tooltip("적 가속 시작 사이의 최소·최대 시간입니다. 전투 난수와 별도로 선택합니다.")]
        private Vector2 burstIntervalSeconds = new Vector2(9f, 13f);
        [SerializeField, Min(0f)] private float firstBurstDelay = 6f;
        [SerializeField, Min(.01f), Tooltip("적 함대의 가속·감속량입니다. 초당 속도 변화량입니다.")]
        private float enemyAcceleration = 8f;
        [SerializeField, Min(.01f), Tooltip("아군이 적을 추월하지 않고 같은 속도로 따르는 최소 함대 간격입니다.")]
        private float followDistance = 3.6f;
        [SerializeField, Min(.01f), Tooltip("양쪽 함대가 서로 공격할 수 있는 최대 간격입니다. 같은 팀 지원에는 적용하지 않습니다.")]
        private float attackDistance = 4.25f;
        [SerializeField, Min(.01f), Tooltip("추적이 시작될 때의 함대 간격입니다. 최소 추종 거리보다 작아질 수 없습니다.")]
        private float initialGap = 3.6f;
        public string DisplayName => displayName;
        public StageEnemyLayout EnemyLayout => enemyLayout;
        public int MainPirateSlot => mainPirateSlot;
        public float EscapeSeconds => escapeSeconds;
        public int DiamondReward => diamondReward;
        public float CruiseSpeed => Mathf.Max(.01f, cruiseSpeed);
        public float BurstSpeed => Mathf.Max(CruiseSpeed, burstSpeed);
        public float BurstDuration => Mathf.Max(.01f, burstDuration);
        public Vector2 BurstIntervalSeconds => new Vector2(
            Mathf.Max(BurstDuration, Mathf.Min(burstIntervalSeconds.x, burstIntervalSeconds.y)),
            Mathf.Max(BurstDuration, Mathf.Max(burstIntervalSeconds.x, burstIntervalSeconds.y)));
        public float FirstBurstDelay => Mathf.Max(0f, firstBurstDelay);
        public float EnemyAcceleration => Mathf.Max(.01f, enemyAcceleration);
        public float FollowDistance => Mathf.Max(.01f, followDistance);
        public float AttackDistance => Mathf.Max(.01f, attackDistance);
        public float InitialGap => Mathf.Max(FollowDistance, initialGap);

        private void OnValidate()
        {
            cruiseSpeed = CruiseSpeed;
            burstSpeed = BurstSpeed;
            burstDuration = BurstDuration;
            burstIntervalSeconds = BurstIntervalSeconds;
            firstBurstDelay = FirstBurstDelay;
            enemyAcceleration = EnemyAcceleration;
            followDistance = FollowDistance;
            attackDistance = AttackDistance;
            initialGap = InitialGap;
        }
    }
}

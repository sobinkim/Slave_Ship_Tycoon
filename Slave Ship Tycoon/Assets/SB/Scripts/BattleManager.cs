using System.Collections.Generic;
using SB.Core.EventBus;
using UnityEngine;

namespace SB.Scripts
{
    public class BattleManager : MonoBehaviour
    {
        [Header("Boss time limit")]
        [SerializeField, Tooltip("체력바와 같은 보스 본체의 사망 시점을 사용합니다. 침몰 연출 중에는 제한 시간이 흐르지 않습니다.")]
        private Visual.BossBattlePresentation bossPresentation;
        [SerializeField, Min(1f), Tooltip("등장 연출 이후 실제 보스 전투에 주어지는 제한 시간입니다. 일시정지 중에는 흐르지 않습니다.")]
        private float bossTimeLimitSeconds = 60f;
        [SerializeField, Min(1f), Tooltip("남은 시간이 이 값 이하일 때 보스 HUD가 경고 상태로 바뀝니다.")]
        private float bossTimeWarningSeconds = 15f;

        private bool isBattleEnded;
        private Enemy pursuitTarget;
        private IReadOnlyList<Ship> playerShips;
        private bool bossCountdownRunning;
        private Enemy bossTimeTarget;

        public bool IsBossBattle { get; private set; }
        public bool IsBossCountdownRunning => bossCountdownRunning;
        public float BossTimeLimitSeconds { get; private set; }
        public float BossTimeRemaining { get; private set; }
        public float BossTimeWarningSeconds => Mathf.Min(bossTimeWarningSeconds, BossTimeLimitSeconds);

        public void SetPursuitTarget(Enemy target)
        {
            if (pursuitTarget != null) pursuitTarget.OnDeathEvent.RemoveListener(PursuitTargetDestroyed);
            pursuitTarget = target;
            if (pursuitTarget != null) pursuitTarget.OnDeathEvent.AddListener(PursuitTargetDestroyed);
        }

        private void PursuitTargetDestroyed() => EndBattle(true);
        public void EndPursuit(bool success) => EndBattle(success);

        private void OnEnable()
        {
            Bus<StageStartedEvent>.OnEvent += PrepareStage;
            Bus<BattleStartEvent>.OnEvent += StartBattle;
            Bus<StageBattleEndedEvent>.OnEvent += OnBattleEnded;
            Bus<StageEnemiesDefeatedEvent>.OnEvent += StageEnemiesDefeated;
        }

        private void OnDisable()
        {
            BindBossTimeTarget(null);
            bossCountdownRunning = false;
            IsBossBattle = false;
            SetPursuitTarget(null);
            Bus<StageStartedEvent>.OnEvent -= PrepareStage;
            Bus<BattleStartEvent>.OnEvent -= StartBattle;
            Bus<StageBattleEndedEvent>.OnEvent -= OnBattleEnded;
            Bus<StageEnemiesDefeatedEvent>.OnEvent -= StageEnemiesDefeated;
        }

        private void PrepareStage(StageStartedEvent evt)
        {
            BindBossTimeTarget(null);
            isBattleEnded = true;
            bossCountdownRunning = false;
            IsBossBattle = evt.IsBossBattle;
            BossTimeLimitSeconds = IsBossBattle ? Mathf.Max(1f, bossTimeLimitSeconds) : 0f;
            BossTimeRemaining = BossTimeLimitSeconds;
        }

        private void StartBattle(BattleStartEvent evt)
        {
            isBattleEnded = false;
            playerShips = evt.BattleSpawnData.EscortShips;
            BindBossTimeTarget(IsBossBattle && bossPresentation != null ? bossPresentation.CurrentBoss : null);
            bossCountdownRunning = IsBossBattle;
        }

        private void BindBossTimeTarget(Enemy target)
        {
            if (bossTimeTarget != null) bossTimeTarget.OnDeathEvent.RemoveListener(OnBossTimeTargetDefeated);
            bossTimeTarget = target;
            if (bossTimeTarget != null) bossTimeTarget.OnDeathEvent.AddListener(OnBossTimeTargetDefeated);
        }

        private void OnBossTimeTargetDefeated() => bossCountdownRunning = false;

        private void LateUpdate()
        {
            if (isBattleEnded || Time.timeScale <= 0f) return;
            if (playerShips != null && playerShips.Count > 0 && IsFleetDefeated())
            {
                EndBattle(false);
                return;
            }

            if (!bossCountdownRunning) return;
            BossTimeRemaining = Mathf.Max(0f, BossTimeRemaining - Time.deltaTime);
            if (BossTimeRemaining <= 0f) EndBattle(false, true);
        }

        private void OnBattleEnded(StageBattleEndedEvent evt)
        {
            BindBossTimeTarget(null);
            isBattleEnded = true;
            bossCountdownRunning = false;
        }

        private bool IsFleetDefeated()
        {
            foreach (Ship ship in playerShips)
                if (ship != null && !ship.IsDead) return false;
            return true;
        }

        private void StageEnemiesDefeated(StageEnemiesDefeatedEvent evt)
        {
            if (pursuitTarget != null && !pursuitTarget.IsDead) return;
            EndBattle(true);
        }

        private void EndBattle(bool isClear, bool bossTimeExpired = false)
        {
            if (isBattleEnded)
                return;

            isBattleEnded = true;
            bossCountdownRunning = false;
            Bus<StageBattleEndedEvent>.Raise(new StageBattleEndedEvent(
                isClear, bossTimeExpired, IsBossBattle && pursuitTarget == null));
        }
    }
}

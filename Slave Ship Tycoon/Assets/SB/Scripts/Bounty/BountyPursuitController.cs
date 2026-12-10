using System;
using System.Collections.Generic;
using SB.Core;
using SB.Core.EventBus;
using SB.Scripts.Currency;
using UnityEngine;

namespace SB.Scripts.Bounty
{
    public enum PursuitState { Inactive, Entering, Chasing, Result }
    public enum PursuitResult { Success, Escaped, FleetLost, Retreated }

    [DisallowMultipleComponent]
    public sealed class BountyPursuitController : MonoBehaviour
    {
        [SerializeField] private GameFlowManager gameFlow;
        [SerializeField] private StageSpawnManager spawner;
        [SerializeField] private BattleManager battleManager;
        [SerializeField] private BountyNightEnvironment environment;
        [SerializeField] private CurrencyManager currencyManager;
        [SerializeField] private BountyPursuitMotor pursuitMotor;
        [SerializeField] private BountyPursuitIntro introduction;
        [SerializeField] private BountyPursuitDefinition[] pursuits = Array.Empty<BountyPursuitDefinition>();
        [SerializeField] private int defaultPursuit;
        [SerializeField, Min(1f)] private float encounterTimeoutSeconds = 15f;
        [SerializeField, Min(0f), Tooltip("성공·실패 안내 후 원래 해역으로 자동 복귀하는 시간입니다. 철수는 즉시 복귀합니다.")]
        private float resultReturnSeconds = 1.8f;

        private readonly List<Ship> playerShips = new List<Ship>();
        private readonly List<ShipWakeEffect> sailingWakes = new List<ShipWakeEffect>();
        private readonly Dictionary<PlayerFleetLoadout.EscortDeployment, float> previousHealth =
            new Dictionary<PlayerFleetLoadout.EscortDeployment, float>();
        private float enteringSeconds;
        private float resultSeconds;
        private EntityHealth targetHealth;
        private Enemy target;
        private int selectedPursuit;
        private bool restoringHealth;
        private BattleSpawnData currentBattle;
        public PursuitState State { get; private set; }
        public PursuitResult Result { get; private set; }
        public bool IsActive => State != PursuitState.Inactive;
        public bool CanEnter => !IsActive && gameFlow != null && pursuitMotor != null && introduction != null &&
            gameFlow.CanStartPursuit && Time.timeScale > 0f;
        public BountyPursuitMotor Motor => pursuitMotor;
        public BountyPursuitDefinition Definition { get; private set; }
        public float ElapsedSeconds { get; private set; }
        public float RemainingSeconds => Definition == null ? 0 : Mathf.Max(0, Definition.EscapeSeconds - ElapsedSeconds);
        public float Progress => Definition == null ? 0 : Mathf.Clamp01(ElapsedSeconds / Definition.EscapeSeconds);
        public float TargetHealthRatio => targetHealth != null ? targetHealth.NormalizedHealth : 0;
        public int PursuitCount => pursuits.Length;
        public event Action Changed;

        private void OnEnable()
        {
            Bus<BattleStartEvent>.OnEvent += HandleBattleStarted;
            Bus<StageBattleEndedEvent>.OnEvent += HandleBattleEnded;
            Bus<StageBattleInitializedEvent>.OnEvent += RestoreFarmingHealth;
            if (introduction != null) introduction.Completed += HandleIntroductionCompleted;
        }

        private void OnDisable()
        {
            Bus<BattleStartEvent>.OnEvent -= HandleBattleStarted;
            Bus<StageBattleEndedEvent>.OnEvent -= HandleBattleEnded;
            Bus<StageBattleInitializedEvent>.OnEvent -= RestoreFarmingHealth;
            if (introduction != null)
            {
                introduction.Completed -= HandleIntroductionCompleted;
                introduction.Cancel();
            }
            if (pursuitMotor != null) pursuitMotor.Restore();
            if (!IsActive) return;
            StopWakes();
            if (battleManager != null) battleManager.SetPursuitTarget(null);
            if (environment != null) environment.Leave();
            if (gameFlow != null) gameFlow.LeavePursuit(false);
            State = PursuitState.Inactive;
        }

        public void EnterDefault() => Enter(defaultPursuit);

        public bool Enter(int index)
        {
            if (!CanEnter || index < 0 || index >= pursuits.Length || pursuits[index] == null ||
                pursuits[index].EnemyLayout == null || !gameFlow.TryEnterPursuit()) return false;
            selectedPursuit = index;
            Definition = pursuits[index];
            previousHealth.Clear();
            spawner.CollectPlayerShips(playerShips);
            foreach (Ship ship in playerShips)
            {
                var deployment = spawner.GetSpawnedDeployment(ship);
                var health = ship.GetCompo<EntityHealth>();
                if (deployment != null && health != null)
                    previousHealth[deployment] = health.IsAlive ? health.NormalizedHealth : spawner.EscortRevivalHealthRatio;
            }
            // Ends projectiles, commander skills and creature encounters before switching the roster.
            Bus<StageBattleEndedEvent>.Raise(new StageBattleEndedEvent(false));
            environment.Enter();
            return StartAttempt();
        }

        private bool StartAttempt()
        {
            State = PursuitState.Entering;
            ElapsedSeconds = enteringSeconds = 0f;
            Result = PursuitResult.Retreated;
            targetHealth = null;
            battleManager.SetPursuitTarget(null);
            introduction.Cancel();
            pursuitMotor.Restore();
            environment.RestoreShipLighting();
            if (!spawner.SpawnPursuitBattle(Definition.EnemyLayout, Definition.MainPirateSlot,
                out target, out BattleSpawnData battle, false))
            {
                Debug.LogError("현상금 추적의 함대·메인 해적선·슬롯 연결을 확인하세요.", this);
                ReturnToFarming();
                return false;
            }
            targetHealth = target.GetCompo<EntityHealth>();
            environment.ApplyShipLighting(battle.MainShip);
            foreach (Ship ship in battle.EscortShips) environment.ApplyShipLighting(ship);
            foreach (Enemy enemy in battle.EnemySpawnData.Enemies) environment.ApplyShipLighting(enemy);
            StopWakes();
            AddWakes(battle.MainShip);
            foreach (Ship ship in battle.EscortShips) AddWakes(ship);
            foreach (Enemy enemy in battle.EnemySpawnData.Enemies) AddWakes(enemy);
            battleManager.SetPursuitTarget(target);
            currentBattle = battle;
            if (!pursuitMotor.Prepare(Definition, battle))
            {
                ReturnToFarming();
                return false;
            }
            Vector3 initialEnemyPosition = pursuitMotor.EnemyCombatPosition +
                Vector3.right * (pursuitMotor.Gap - pursuitMotor.FollowDistance);
            if (!introduction.Play(battle, pursuitMotor.PlayerOrigin, initialEnemyPosition, target))
            {
                ReturnToFarming();
                return false;
            }
            Changed?.Invoke();
            return true;
        }

        public void Retry()
        {
            if (State != PursuitState.Result || Time.timeScale <= 0f) return;
            environment.SetScrolling(true);
            StartAttempt();
        }

        public void TryNextConvoy()
        {
            if (State != PursuitState.Result || pursuits.Length < 2 || Time.timeScale <= 0f) return;
            selectedPursuit = (selectedPursuit + 1) % pursuits.Length;
            Definition = pursuits[selectedPursuit];
            Retry();
        }

        public void ReturnToFarming()
        {
            if (!IsActive && !gameFlow.IsPursuitActive) return;
            if (State == PursuitState.Chasing) battleManager.EndPursuit(false);
            introduction.Cancel();
            pursuitMotor.Restore();
            battleManager.SetPursuitTarget(null);
            StopWakes();
            environment.RestoreShipLighting();
            spawner.ClearSpawnedEnemies();
            spawner.ClearSpawnedBattleParticipants();
            environment.Leave();
            target = null;
            targetHealth = null;
            currentBattle = default;
            restoringHealth = true;
            State = PursuitState.Inactive;
            gameFlow.LeavePursuit(true);
            Changed?.Invoke();
        }

        public void Retreat()
        {
            if (!IsActive) return;
            Result = PursuitResult.Retreated;
            ReturnToFarming();
        }

        private void RestoreFarmingHealth(StageBattleInitializedEvent evt)
        {
            if (!restoringHealth || IsActive) return;
            restoringHealth = false;
            foreach (Ship ship in evt.BattleSpawnData.EscortShips)
            {
                var deployment = spawner.GetSpawnedDeployment(ship);
                if (deployment != null && previousHealth.TryGetValue(deployment, out float ratio))
                    ship.GetCompo<EntityHealth>()?.ResetHealth(ratio);
            }
            previousHealth.Clear();
        }

        private void HandleBattleStarted(BattleStartEvent evt)
        {
            if (State != PursuitState.Entering) return;
            bool containsTarget = false;
            foreach (Enemy enemy in evt.SpawnData.Enemies) if (enemy == target) containsTarget = true;
            if (!containsTarget) return;
            State = PursuitState.Chasing;
            environment.SetScrolling(true);
            Changed?.Invoke();
        }

        private void HandleIntroductionCompleted()
        {
            if (State != PursuitState.Entering) return;
            if (target == null || target.IsDead)
            {
                ReturnToFarming();
                return;
            }
            pursuitMotor.Begin();
            Bus<BattleStartEvent>.Raise(new BattleStartEvent(currentBattle));
        }

        private void LateUpdate()
        {
            if (State == PursuitState.Result)
            {
                resultSeconds += Time.deltaTime;
                if (resultSeconds >= resultReturnSeconds) ReturnToFarming();
                return;
            }
            if (State == PursuitState.Entering)
            {
                enteringSeconds += Time.deltaTime;
                if (enteringSeconds >= encounterTimeoutSeconds) ReturnToFarming();
                return;
            }
            if (State != PursuitState.Chasing) return;
            if (target != null && target.IsDead)
            {
                battleManager.EndPursuit(true);
                pursuitMotor.Stop();
                return;
            }
            ElapsedSeconds = Mathf.Min(Definition.EscapeSeconds, ElapsedSeconds + Time.deltaTime);
            if (ElapsedSeconds >= Definition.EscapeSeconds)
            {
                Result = PursuitResult.Escaped;
                battleManager.EndPursuit(false);
                pursuitMotor.Stop();
            }
        }

        private void HandleBattleEnded(StageBattleEndedEvent evt)
        {
            if (State != PursuitState.Chasing) return;
            if (evt.IsClear) Result = PursuitResult.Success;
            else if (Result != PursuitResult.Escaped && Result != PursuitResult.Retreated)
                Result = PursuitResult.FleetLost;
            State = PursuitState.Result;
            pursuitMotor.Stop();
            resultSeconds = 0f;
            StopWakes();
            environment.SetScrolling(false);
            if (Result == PursuitResult.Success && Definition.DiamondReward > 0)
                currencyManager.AddCurrency(CurrencyType.Diamond, Definition.DiamondReward);
            Changed?.Invoke();
        }

        private void AddWakes(Ship ship)
        {
            if (ship == null) return;
            foreach (ShipWakeEffect wake in ship.GetComponentsInChildren<ShipWakeEffect>(true))
            { wake.SetSailingOverride(true); sailingWakes.Add(wake); }
        }

        private void StopWakes()
        {
            foreach (ShipWakeEffect wake in sailingWakes) if (wake != null) wake.SetSailingOverride(false);
            sailingWakes.Clear();
        }
    }
}

using System.Collections.Generic;
using UnityEngine;

namespace SB.Scripts.Bounty
{
    [DisallowMultipleComponent, DefaultExecutionOrder(-100)]
    public sealed class BountyPursuitMotor : MonoBehaviour
    {
        [SerializeField] private Upgrade.ShipUpgradeManager upgradeManager;
        [SerializeField] private BountyNightEnvironment environment;
        [SerializeField] private Transform playerFleetRoot;
        [SerializeField] private Transform enemyFleetRoot;
        [SerializeField] private Transform enemyFleetDestination;

        private readonly System.Random burstRandom = new System.Random();
        private readonly List<PursuitShip> ships = new List<PursuitShip>();
        private BountyPursuitDefinition definition;
        private Vector3 enemyOrigin;
        private float elapsedSeconds;
        private float nextBurstSeconds;
        private float burstEndSeconds;
        private bool isPrepared;
        private bool ownsFleetPose;

        private struct PursuitShip
        {
            public Ship Owner;
            public int SpawnGeneration;
        }

        public Vector3 PlayerOrigin { get; private set; }
        public Vector3 EnemyCombatPosition { get; private set; }
        public float Gap { get; private set; }
        public float FollowDistance => definition != null ? definition.FollowDistance : 0f;
        public float AttackDistance => definition != null ? definition.AttackDistance : 0f;
        public bool IsInAttackRange => isPrepared && Gap <= AttackDistance;
        public float PlayerSpeed { get; private set; }
        public float EnemySpeed { get; private set; }
        public float EnemyTravelDistance { get; private set; }
        public float PlayerTravelDistance => definition != null
            ? Mathf.Max(0f, definition.InitialGap + EnemyTravelDistance - Gap) : 0f;
        public bool IsEnemyBursting { get; private set; }
        public bool IsRunning { get; private set; }

        public bool Prepare(BountyPursuitDefinition pursuitDefinition, BattleSpawnData battle)
        {
            Restore();
            if (pursuitDefinition == null || upgradeManager == null ||
                upgradeManager.MainShipUpgradeData == null || environment == null ||
                playerFleetRoot == null || enemyFleetRoot == null || enemyFleetDestination == null)
            {
                Debug.LogError("BountyPursuitMotor requires pursuit data, upgrades, environment and explicit fleet transforms.", this);
                return false;
            }

            definition = pursuitDefinition;
            PlayerOrigin = playerFleetRoot.position;
            enemyOrigin = enemyFleetRoot.position;
            EnemyCombatPosition = new Vector3(enemyFleetDestination.position.x, enemyOrigin.y, enemyOrigin.z);
            Gap = definition.InitialGap;
            EnemyTravelDistance = 0f;
            EnemySpeed = definition.CruiseSpeed;
            PlayerSpeed = Mathf.Min(EnemySpeed, PlayerMaximumSpeed);
            elapsedSeconds = 0f;
            nextBurstSeconds = definition.FirstBurstDelay;
            burstEndSeconds = 0f;
            AddShip(battle.MainShip);
            foreach (Ship ship in battle.EscortShips) AddShip(ship);
            foreach (Enemy enemy in battle.EnemySpawnData.Enemies) AddShip(enemy);
            isPrepared = true;
            SetAttackRange(false);
            environment.SetTravelSpeeds(PlayerSpeed, EnemySpeed);
            // The introduction owns the fleet roots until Begin is called.
            return true;
        }

        public void Begin()
        {
            if (!isPrepared || IsRunning) return;
            ownsFleetPose = true;
            IsRunning = true;
            SetAttackRange(IsInAttackRange);
            ApplyFleetPose();
        }

        private float PlayerMaximumSpeed => Mathf.Max(0f, upgradeManager.MainShipUpgradeData.pursuitMaxSpeed);
        private float PlayerAcceleration => Mathf.Max(0f, upgradeManager.MainShipUpgradeData.pursuitAcceleration);

        private void Update()
        {
            if (!IsRunning || Time.deltaTime <= 0f) return;
            float deltaTime = Time.deltaTime;
            elapsedSeconds += deltaTime;
            if (IsEnemyBursting && elapsedSeconds >= burstEndSeconds) IsEnemyBursting = false;
            if (!IsEnemyBursting && elapsedSeconds >= nextBurstSeconds)
            {
                IsEnemyBursting = true;
                burstEndSeconds = elapsedSeconds + definition.BurstDuration;
                Vector2 interval = definition.BurstIntervalSeconds;
                nextBurstSeconds = elapsedSeconds + Mathf.Lerp(interval.x, interval.y, (float)burstRandom.NextDouble());
            }

            float enemyTargetSpeed = IsEnemyBursting ? definition.BurstSpeed : definition.CruiseSpeed;
            EnemySpeed = Mathf.MoveTowards(EnemySpeed, enemyTargetSpeed, definition.EnemyAcceleration * deltaTime);
            float playerMaximumSpeed = PlayerMaximumSpeed;
            float playerTargetSpeed = Gap > FollowDistance
                ? playerMaximumSpeed : Mathf.Min(EnemySpeed, playerMaximumSpeed);
            PlayerSpeed = Mathf.MoveTowards(Mathf.Min(PlayerSpeed, playerMaximumSpeed),
                playerTargetSpeed, PlayerAcceleration * deltaTime);
            float nextGap = Gap + (EnemySpeed - PlayerSpeed) * deltaTime;
            if (nextGap <= FollowDistance)
            {
                Gap = FollowDistance;
                // A caught-up fleet keeps the enemy's pace and can never pass it.
                PlayerSpeed = Mathf.Min(EnemySpeed, playerMaximumSpeed);
            }
            else Gap = nextGap;
            EnemyTravelDistance += EnemySpeed * deltaTime;
            SetAttackRange(IsInAttackRange);
            environment.SetTravelSpeeds(PlayerSpeed, EnemySpeed);
        }

        private void LateUpdate()
        {
            // Battle end resets the encounter root. Keep the result pose until Restore.
            if (ownsFleetPose) ApplyFleetPose();
        }

        private void ApplyFleetPose()
        {
            if (playerFleetRoot != null) playerFleetRoot.position = PlayerOrigin;
            if (enemyFleetRoot != null)
                enemyFleetRoot.position = EnemyCombatPosition + Vector3.right * (Gap - FollowDistance);
        }

        public void Stop()
        {
            IsRunning = false;
            IsEnemyBursting = false;
            SetAttackRange(false);
            if (ownsFleetPose) ApplyFleetPose();
            // The controller stops environment scrolling so its sea and buoyancy ease out.
        }

        public void Restore()
        {
            IsRunning = false;
            IsEnemyBursting = false;
            ownsFleetPose = false;
            SetAttackRange(true);
            ships.Clear();
            if (isPrepared)
            {
                if (playerFleetRoot != null) playerFleetRoot.position = PlayerOrigin;
                if (enemyFleetRoot != null) enemyFleetRoot.position = enemyOrigin;
                if (environment != null) environment.ClearTravelSpeeds();
            }
            isPrepared = false;
            definition = null;
            PlayerSpeed = EnemySpeed = Gap = 0f;
            EnemyTravelDistance = 0f;
            elapsedSeconds = nextBurstSeconds = burstEndSeconds = 0f;
        }

        private void AddShip(Ship ship)
        {
            if (ship != null)
                ships.Add(new PursuitShip { Owner = ship, SpawnGeneration = ship.SpawnGeneration });
        }

        private void SetAttackRange(bool inRange)
        {
            foreach (PursuitShip entry in ships)
                if (entry.Owner != null && entry.Owner.SpawnGeneration == entry.SpawnGeneration)
                    entry.Owner.SetPursuitAttackRange(inRange);
        }

        private void OnDisable() => Restore();
    }
}

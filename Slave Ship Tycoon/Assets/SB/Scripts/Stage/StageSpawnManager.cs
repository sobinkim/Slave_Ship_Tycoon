using System;
using System.Collections.Generic;
using SB.Core;
using SB.Core.EventBus;
using SB.Scripts.Fleet;
using SB.Scripts.Fleet.Effects;
using SB.Scripts.AttackCompo;
using SB.Scripts.Upgrade;
using UnityEngine;

namespace SB.Scripts
{
    [DisallowMultipleComponent]
    public sealed partial class StageSpawnManager : MonoBehaviour
    {
        [Header("Player Fleet")]
        [SerializeField] private PlayerFleetLoadout playerFleetLoadout;
        [SerializeField] private PlayerFleetManager playerFleetManager;
        [SerializeField] private PlayerFleetUpgradeProvider playerFleetUpgradeProvider;
        [SerializeField, Range(0.01f, 1f)] private float newEscortHealthRatio = 0.5f;
        [SerializeField, Range(0.01f, 1f)] private float escortRevivalHealthRatio = 0.5f;
        [SerializeField, Tooltip("1~6: 중열·전열 3행. 7: 후열 위. 8: 후열 아래. 9: 후열 가운데.")] private Transform[] escortShipSpawnPoints = Array.Empty<Transform>();
        [SerializeField] private StageEncounterDirector stageEncounterDirector;
        [SerializeField] private SB.Scripts.Visual.BossBattlePresentation bossPresentation;
        [SerializeField, Range(0f, 1f)] private float frontlineBulwarkDamageMultiplier = .9f;
        [SerializeField, Range(.1f, 1f)] private float frontlineBulwarkCreatureSpeedMultiplier = .6f;

        [Header("Enemies")]
        [SerializeField, Tooltip("연속 크리쳐 전투처럼 외부 디렉터가 적 생성을 맡을 때 켭니다.")]
        private bool externalEnemySpawning;
        [SerializeField, Tooltip("해적 챕터의 일반 전투를 항해·크리쳐 웨이브로 진행합니다. 보스 전투는 기존 배치를 사용합니다.")]
        private SeaCreatureSurvivalDirector pirateSeaCreatureDirector;
        internal bool HasSinkingFlyingFish => pirateSeaCreatureDirector != null && pirateSeaCreatureDirector.HasSinkingFlyingFish;
        [SerializeField] private ChapterDatabase chapterDatabase;
        [SerializeField] private Transform[] spawnPoints = new Transform[StageEnemyLayout.SlotCount];
        [SerializeField] private SB.Scripts.Boss.Kraken.KrakenSpawnPoints krakenSpawnPoints;

        [Header("Gizmos")]
        [SerializeField, Min(0.05f)] private float gizmoRadius = 0.35f;

        private readonly BattleParticipantTracker participantTracker = new BattleParticipantTracker();
        private PlayerFleetLoadout runtimePlayerFleetLoadout;
        private Ship[] spawnedEscortShipsBySlot = Array.Empty<Ship>();
        private PlayerFleetLoadout.EscortDeployment[] spawnedDeployments = Array.Empty<PlayerFleetLoadout.EscortDeployment>();
        private PlayerFleetLoadout spawnedLoadout;
        private int spawnedPlayerFleetVersion = -1;
        private FrontlineBulwark frontlineBulwark;

        public PlayerFleetLoadout PlayerFleetLoadout => runtimePlayerFleetLoadout;
        public bool HasConfiguredEscorts => runtimePlayerFleetLoadout != null && runtimePlayerFleetLoadout.HasEscorts;

        public bool HasSpawnedEscorts => Array.Exists(spawnedEscortShipsBySlot, ship => ship != null);
        public PlayerFleetUpgradeProvider PlayerFleetUpgradeProvider => playerFleetUpgradeProvider;
        internal float EscortRevivalHealthRatio => escortRevivalHealthRatio;

        internal StageEnemySpawnData CreateEnemySpawnData(IReadOnlyList<Enemy> enemies) =>
            new StageEnemySpawnData(enemies, spawnPoints);

        public void CollectPlayerShips(List<Ship> ships)
        {
            ships.Clear();
            foreach (Ship ship in spawnedEscortShipsBySlot)
                if (ship != null) ships.Add(ship);
        }

        internal PlayerFleetLoadout.EscortDeployment GetSpawnedDeployment(Ship ship)
        {
            int slot = Array.IndexOf(spawnedEscortShipsBySlot, ship);
            return slot >= 0 ? spawnedDeployments[slot] : null;
        }

        private void Awake()
        {
            if (playerFleetLoadout == null)
                return;

            runtimePlayerFleetLoadout = Instantiate(playerFleetLoadout);
            runtimePlayerFleetLoadout.name = $"{playerFleetLoadout.name} (Runtime)";
            playerFleetManager?.SetRuntimeLoadout(runtimePlayerFleetLoadout);
        }

        private void OnEnable()
        {
            SetFormationMarkersVisible(true);
            Bus<StageStartedEvent>.OnEvent += SpawnCurrentStageBattle;
            Bus<StageBattleInitializedEvent>.OnEvent += HandleBattleInitialized;
            Bus<StageBattleEndedEvent>.OnEvent += HandleBattleEnded;
            participantTracker.StartListening();
        }

        private void OnDisable()
        {
            SetFormationMarkersVisible(false);
            Bus<StageStartedEvent>.OnEvent -= SpawnCurrentStageBattle;
            Bus<StageBattleInitializedEvent>.OnEvent -= HandleBattleInitialized;
            Bus<StageBattleEndedEvent>.OnEvent -= HandleBattleEnded;
            participantTracker.StopListening();
            pirateSeaCreatureDirector?.StopEncounter();
            ClearSpawnedBattleParticipants();
        }

        private void OnDestroy()
        {
            if (formationMarkers != null)
                foreach (SpriteRenderer marker in formationMarkers)
                    if (marker != null) Destroy(marker.gameObject);
            if (formationMarkerSprite != null) Destroy(formationMarkerSprite);
            if (formationMarkerTexture != null) Destroy(formationMarkerTexture);
            if (runtimePlayerFleetLoadout != null)
            {
                playerFleetManager?.ReleaseRuntimeLoadout(runtimePlayerFleetLoadout);
                Destroy(runtimePlayerFleetLoadout);
            }
        }

        public void SpawnStageBattle(int chapter, int stage)
        {
            SpawnStageBattle(chapter, stage, false);
        }

        public void SpawnStageBattle(int chapter, int stage, bool isBossBattle)
        {
            bool continueSailing = stageEncounterDirector != null && stageEncounterDirector.IsDeparturePreviewPlaying;
            pirateSeaCreatureDirector?.StopEncounter();
            ClearSpawnedEnemies();

            if (!TryPreparePlayerFleet(out List<Ship> escortShips))
                return;

            if (!isBossBattle && pirateSeaCreatureDirector != null &&
                chapterDatabase != null && chapterDatabase.TryGetChapter(chapter, out ChapterContainer container) &&
                container.RouteType == ChapterRouteType.Obtain && container.EnemyFaction == ChapterEnemyFaction.Pirate)
            {
                pirateSeaCreatureDirector.StartPreparedEncounter(escortShips, container.EnvironmentProfile);
                return;
            }

            if (!TrySpawnEnemies(chapter, stage, isBossBattle, out List<Enemy> spawnedEnemies))
            {
                return;
            }

            StageEnemySpawnData enemySpawnData = CreateEnemySpawnData(spawnedEnemies);

            if (stageEncounterDirector == null)
            {
                Debug.LogError($"{nameof(StageSpawnManager)} needs a {nameof(StageEncounterDirector)}.", this);
                return;
            }

            chapterDatabase.TryGetChapter(chapter, out ChapterContainer currentChapter);
            Material seaMaterial = currentChapter?.EnvironmentProfile?.SeaMaterial;
            if (seaMaterial != null && seaMaterial.HasProperty("_NearColor"))
                foreach (Enemy enemy in spawnedEnemies)
                    if (enemy is SB.Scripts.Boss.Kraken.KrakenPartEnemy part)
                        part.Presentation.SetSeaColor(seaMaterial.GetColor("_NearColor"));
            bool isTransport = currentChapter != null && currentChapter.RouteType == ChapterRouteType.Sell;
            bool showBossEntrance = isBossBattle || (isTransport && currentChapter.IsFinalStage(stage));
            Enemy focus = null;
            if (showBossEntrance && chapterDatabase.TryGetBattleLayout(chapter, stage, isBossBattle, out StageEnemyLayout layout))
                foreach (Enemy enemy in spawnedEnemies)
                    if (enemy.myShipData.SpawnSlot.y * StageEnemyLayout.ColumnCount + enemy.myShipData.SpawnSlot.x == layout.EncounterFocusSlot)
                        focus = enemy;
            var battleSpawnData = new BattleSpawnData(null, escortShips, enemySpawnData, focus);
            Bus<StageBattleInitializedEvent>.Raise(new StageBattleInitializedEvent(battleSpawnData));
            if (isBossBattle && bossPresentation != null && bossPresentation.TryPlayIntroduction(battleSpawnData, focus)) return;
            stageEncounterDirector.PlayEncounterSequence(battleSpawnData,
                showBossEntrance ? EncounterPresentation.Boss : isTransport ? EncounterPresentation.Transport : EncounterPresentation.Standard, focus, continueSailing, isTransport);
        }

        public void SpawnStageEnemies(int chapter, int stage)
        {
            SpawnStageBattle(chapter, stage);
        }

#if UNITY_EDITOR
        // Explicit editor action: bypasses chapter selection and creature encounters.
        public bool TrySpawnContentTest(StageEnemyLayout layout, PlayerFleetLoadout testLoadout, out BattleSpawnData battle)
        {
            battle = default;
            if (layout == null || stageEncounterDirector == null || !ValidateLayout(layout)) return false;
            pirateSeaCreatureDirector?.StopEncounter();
            ClearSpawnedBattleParticipants();
            PlayerFleetLoadout originalLoadout = runtimePlayerFleetLoadout;
            if (testLoadout != null) runtimePlayerFleetLoadout = testLoadout;
            try
            {
                if (!TryPreparePlayerFleet(out List<Ship> escorts) ||
                    !TrySpawnLayout(layout, out List<Enemy> enemies)) return false;
                battle = new BattleSpawnData(null, escorts, CreateEnemySpawnData(enemies));
            }
            finally { runtimePlayerFleetLoadout = originalLoadout; }
            Bus<StageBattleInitializedEvent>.Raise(new StageBattleInitializedEvent(battle));
            stageEncounterDirector.PlayEncounterSequence(battle, EncounterPresentation.Standard);
            return true;
        }
#endif

        public bool SpawnPursuitBattle(StageEnemyLayout layout, int targetSlot,
            out Enemy target, out BattleSpawnData battle, bool playEncounterSequence = true)
        {
            target = null;
            battle = default;
            if (layout == null || targetSlot < 0 || targetSlot >= StageEnemyLayout.SlotCount ||
                layout.GetEnemyAt(targetSlot) == null || stageEncounterDirector == null || !ValidateLayout(layout))
                return false;
            pirateSeaCreatureDirector?.StopEncounter();
            ClearSpawnedEnemies();
            if (!TryPreparePlayerFleet(out List<Ship> escorts) ||
                !TrySpawnLayout(layout, out List<Enemy> enemies)) return false;
            foreach (Enemy enemy in enemies)
                if (enemy.myShipData.SpawnSlot == new Vector2Int(targetSlot % StageEnemyLayout.ColumnCount,
                    targetSlot / StageEnemyLayout.ColumnCount)) target = enemy;
            if (target == null) return false;
            foreach (Ship ship in escorts) ship.GetCompo<SB.Core.EntityHealth>()?.ResetHealth();
            battle = new BattleSpawnData(null, escorts, CreateEnemySpawnData(enemies), target);
            Bus<StageBattleInitializedEvent>.Raise(new StageBattleInitializedEvent(battle));
            if (playEncounterSequence)
                stageEncounterDirector.PlayEncounterSequence(battle, EncounterPresentation.Pursuit);
            return true;
        }

        public void ClearSpawnedBattleParticipants()
        {
            ClearSpawnedPlayerFleet();
            ClearSpawnedEnemies();
        }

        public void ClearSpawnedEnemies()
        {
            bossPresentation?.Cancel();
            stageEncounterDirector?.CancelEncounterSequence();
            participantTracker.ClearEnemies();
        }

        private void SpawnCurrentStageBattle(StageStartedEvent evt)
        {
            if (externalEnemySpawning)
                return;

            SpawnStageBattle(evt.Chapter, evt.Stage, evt.IsBossBattle);
        }

        private void HandleBattleInitialized(StageBattleInitializedEvent evt)
        {
            IReadOnlyList<Ship> escorts = evt.BattleSpawnData.EscortShips;
            if (frontlineBulwark == null || !frontlineBulwark.MatchesDefenders(escorts))
            {
                StopFrontlineBulwark();
                frontlineBulwark = FrontlineBulwark.TryCreate(transform, escorts, frontlineBulwarkDamageMultiplier,
                    escortShipSpawnPoints);
            }
            if (frontlineBulwark != null)
                frontlineBulwark.CreatureSpeedMultiplier = frontlineBulwarkCreatureSpeedMultiplier;
            foreach (Enemy enemy in evt.BattleSpawnData.EnemySpawnData.Enemies)
                if (enemy is SeaCreatureEnemy creature) creature.FrontlineBulwark = frontlineBulwark;
        }

        private void StopFrontlineBulwark()
        {
            if (frontlineBulwark != null)
            {
                frontlineBulwark.gameObject.SetActive(false);
                Destroy(frontlineBulwark.gameObject);
            }
            frontlineBulwark = null;
        }

        private void HandleBattleEnded(StageBattleEndedEvent evt)
        {
            if (!evt.IsClear)
            {
                StopFrontlineBulwark();
                bossPresentation?.Cancel();
            }
        }

        internal void RestoreFleetAfterWave(bool restoreFullHealth = false)
        {
            foreach (Ship ship in spawnedEscortShipsBySlot)
            {
                if (ship == null) continue;
                if (ship.IsDead)
                    ship.ReviveForFormation(restoreFullHealth ? 1f : escortRevivalHealthRatio);
                else if (restoreFullHealth)
                {
                    EntityHealth health = ship.GetCompo<EntityHealth>();
                    health.ApplyHeal(health.MaxHealth - health.CurrentHealth);
                }
            }
        }

        private bool TryUpdateSpawnedPlayerFleet()
        {
            int count = runtimePlayerFleetLoadout.EscortSlotCount;
            for (int i = 0; i < count; i++)
            {
                if (runtimePlayerFleetLoadout.GetEscortAt(i) == null || GetEscortSpawnPoint(i) != null)
                    continue;

                Debug.LogError($"Escort Ship Spawn Point {i + 1} is required by {runtimePlayerFleetLoadout.name}.", this);
                return false;
            }

            var nextShips = new Ship[count];
            var nextDeployments = new PlayerFleetLoadout.EscortDeployment[count];
            var addedShips = new List<Ship>();
            for (int i = 0; i < count; i++)
            {
                Ship prefab = runtimePlayerFleetLoadout.GetEscortAt(i);
                if (prefab == null) continue;

                var deployment = runtimePlayerFleetLoadout.GetDeploymentAt(i);
                nextDeployments[i] = deployment;
                int previousSlot = spawnedLoadout == runtimePlayerFleetLoadout
                    ? Array.IndexOf(spawnedDeployments, deployment) : -1;
                Ship ship = previousSlot >= 0 ? spawnedEscortShipsBySlot[previousSlot] : null;
                if (ship == null)
                {
                    ship = SpawnShip(prefab, GetEscortSpawnPoint(i), out bool isPooled);
                    if (ship == null)
                    {
                        foreach (Ship addedShip in addedShips)
                            participantTracker.RemoveEscortShip(addedShip);
                        return false;
                    }

                    SetPlayerFleetUpgradeProvider(ship);
                    if (deployment.StartsAtPartialHealth)
                        ship.GetCompo<EntityHealth>()?.ResetHealth(newEscortHealthRatio);
                    participantTracker.RegisterEscortShip(ship, isPooled);
                    addedShips.Add(ship);
                }
                nextShips[i] = ship;
            }

            StopFrontlineBulwark();
            foreach (Ship ship in spawnedEscortShipsBySlot)
                if (ship != null && Array.IndexOf(nextShips, ship) < 0)
                    participantTracker.RemoveEscortShip(ship);

            spawnedEscortShipsBySlot = nextShips;
            spawnedDeployments = nextDeployments;
            spawnedLoadout = runtimePlayerFleetLoadout;
            spawnedPlayerFleetVersion = runtimePlayerFleetLoadout.Version;
            return true;
        }

        private Transform GetEscortSpawnPoint(int slotIndex) =>
            escortShipSpawnPoints != null && slotIndex < escortShipSpawnPoints.Length
                ? escortShipSpawnPoints[slotIndex] : null;

        public bool TryPreparePlayerFleet(out List<Ship> escortShips)
        {
            escortShips = new List<Ship>();

            if (runtimePlayerFleetLoadout == null)
            {
                Debug.LogError($"{nameof(StageSpawnManager)} needs a player fleet loadout.", this);
                return false;
            }

            if (!IsSpawnedPlayerFleetCurrent() && !TryUpdateSpawnedPlayerFleet())
                return false;

            PrepareSpawnedPlayerFleet(escortShips);
            return true;
        }

        private bool IsSpawnedPlayerFleetCurrent()
        {
            if (spawnedLoadout != runtimePlayerFleetLoadout ||
                spawnedPlayerFleetVersion != runtimePlayerFleetLoadout.Version)
            {
                return false;
            }

            if (spawnedEscortShipsBySlot == null ||
                spawnedEscortShipsBySlot.Length != PlayerFleetLoadout.SlotCount)
            {
                return false;
            }

            for (int i = 0; i < runtimePlayerFleetLoadout.EscortSlotCount; i++)
            {
                bool needsEscort = runtimePlayerFleetLoadout.GetEscortAt(i) != null;

                if (needsEscort && spawnedEscortShipsBySlot[i] == null)
                    return false;
            }

            return true;
        }

        private void PrepareSpawnedPlayerFleet(List<Ship> escortShips)
        {
            for (int i = 0; i < spawnedEscortShipsBySlot.Length; i++)
            {
                Ship escortShip = spawnedEscortShipsBySlot[i];

                if (escortShip == null)
                    continue;

                Transform spawnPoint = GetEscortSpawnPoint(i);
                if (spawnPoint != null)
                {
                    escortShip.transform.SetParent(spawnPoint, false);
                    escortShip.transform.SetPositionAndRotation(spawnPoint.position, spawnPoint.rotation);
                }
                escortShip.gameObject.SetActive(true);
                escortShip.SetSpawnSlot(PlayerFleetLoadout.GetEscortSlotCoordinates(i));
                escortShip.ReviveForFormation(escortRevivalHealthRatio);
                escortShip.PrepareEncounterState();
                escortShips.Add(escortShip);
            }
        }

        private bool TrySpawnEnemies(int chapter, int stage, bool isBossBattle, out List<Enemy> spawnedEnemies)
        {
            spawnedEnemies = null;

            if (chapterDatabase == null)
            {
                Debug.LogError($"{nameof(StageSpawnManager)} needs a chapter database.", this);
                return false;
            }

            if (!chapterDatabase.TryGetBattleLayout(chapter, stage, isBossBattle, out StageEnemyLayout layout))
            {
                string battleName = isBossBattle ? "boss" : $"stage {stage}";
                Debug.LogError($"Enemy layout not found for Chapter {chapter}, {battleName}.", this);
                return false;
            }

            return TrySpawnLayout(layout, out spawnedEnemies);
        }

        private bool TrySpawnLayout(StageEnemyLayout layout, out List<Enemy> spawnedEnemies)
        {
            spawnedEnemies = null;
            if (!ValidateLayout(layout))
                return false;

            spawnedEnemies = new List<Enemy>(layout.EnemyCount);

            for (int slotIndex = 0; slotIndex < StageEnemyLayout.SlotCount; slotIndex++)
            {
                Enemy prefab = layout.GetEnemyAt(slotIndex);

                if (prefab == null)
                    continue;

                Enemy enemy = SpawnEnemy(prefab, ResolveEnemySpawnPoint(prefab, slotIndex), out bool isPooled);

                if (enemy == null)
                    continue;

                enemy.SetSpawnSlot(new Vector2Int(
                    slotIndex % StageEnemyLayout.ColumnCount,
                    slotIndex / StageEnemyLayout.ColumnCount));

                participantTracker.RegisterEnemy(enemy, isPooled);
                spawnedEnemies.Add(enemy);
            }

            if (spawnedEnemies.Count > 0)
                return true;

            Debug.LogError($"{layout.name} did not spawn any enemies.", this);
            return false;
        }

        private void ClearSpawnedPlayerFleet()
        {
            StopFrontlineBulwark();
            participantTracker.ClearPlayerFleet();
            spawnedEscortShipsBySlot = Array.Empty<Ship>();
            spawnedDeployments = Array.Empty<PlayerFleetLoadout.EscortDeployment>();
            spawnedLoadout = null;
            spawnedPlayerFleetVersion = -1;
        }

        private void SetPlayerFleetUpgradeProvider(Ship ship)
        {
            if (ship == null)
                return;

            ShipCombatStatCompo combatStatCompo = ship.GetCompo<ShipCombatStatCompo>();
            combatStatCompo?.SetPlayerFleetUpgradeProvider(playerFleetUpgradeProvider);
        }

        private T SpawnShip<T>(T prefab, Transform spawnPoint, out bool isPooled)
            where T : Ship
        {
            PoolingManager poolingManager = PoolingManager.Instance;
            T ship;
            isPooled = poolingManager != null;

            if (poolingManager != null)
            {
                ship = poolingManager.Get(prefab, spawnPoint.position, spawnPoint.rotation, spawnPoint);
            }
            else
            {
                Debug.LogError($"{nameof(StageSpawnManager)} needs a {nameof(PoolingManager)} to spawn ships.", this);
                ship = null;
            }

            return ship;
        }

        private Enemy SpawnEnemy(Enemy prefab, Transform spawnPoint, out bool isPooled)
        {
            PoolingManager poolingManager = PoolingManager.Instance;
            Enemy enemy;
            isPooled = poolingManager != null;

            if (poolingManager != null)
            {
                enemy = poolingManager.Get(prefab, spawnPoint.position, spawnPoint.rotation, spawnPoint);
            }
            else
            {
                Debug.LogError($"{nameof(StageSpawnManager)} needs a {nameof(PoolingManager)} to spawn enemies.", this);
                enemy = null;
            }

            return enemy;
        }
        private Transform ResolveEnemySpawnPoint(Enemy prefab, int slotIndex)
        {
            if (prefab is SB.Scripts.Boss.Kraken.KrakenPartEnemy)
                return krakenSpawnPoints != null ? krakenSpawnPoints.GetPoint(slotIndex) : null;
            return spawnPoints != null && slotIndex >= 0 && slotIndex < spawnPoints.Length
                ? spawnPoints[slotIndex] : null;
        }

        private bool ValidateLayout(StageEnemyLayout layout)
        {
            if (layout.EnemyCount == 0)
            {
                Debug.LogError($"{layout.name} has no enemies.", layout);
                return false;
            }

            HashSet<Transform> usedSpawnPoints = new HashSet<Transform>();

            for (int slotIndex = 0; slotIndex < StageEnemyLayout.SlotCount; slotIndex++)
            {
                if (layout.GetEnemyAt(slotIndex) == null)
                    continue;

                Transform spawnPoint = ResolveEnemySpawnPoint(layout.GetEnemyAt(slotIndex), slotIndex);

                if (spawnPoint == null)
                {
                    Debug.LogError($"Spawn Point {slotIndex + 1} is required by {layout.name}.", this);
                    return false;
                }

                if (!usedSpawnPoints.Add(spawnPoint))
                {
                    Debug.LogError($"Spawn Point {slotIndex + 1} is assigned more than once.", this);
                    return false;
                }
            }

            return true;
        }

        private void OnValidate()
        {
            if (spawnPoints == null)
                spawnPoints = new Transform[StageEnemyLayout.SlotCount];
            else if (spawnPoints.Length != StageEnemyLayout.SlotCount)
                Array.Resize(ref spawnPoints, StageEnemyLayout.SlotCount);
        }

        private void OnDrawGizmos()
        {
            DrawSpawnPointGizmos(spawnPoints, new Color(1f, 0.35f, 0.15f, 0.9f));
            DrawSpawnPointGizmos(escortShipSpawnPoints, new Color(0.2f, 0.7f, 1f, 0.9f));

        }

        private void DrawSpawnPointGizmos(Transform[] points, Color color)
        {
            if (points == null)
                return;

            Gizmos.color = color;

            for (int i = 0; i < points.Length; i++)
            {
                if (points[i] != null)
                    Gizmos.DrawWireSphere(points[i].position, gizmoRadius);
            }
        }
    }
}


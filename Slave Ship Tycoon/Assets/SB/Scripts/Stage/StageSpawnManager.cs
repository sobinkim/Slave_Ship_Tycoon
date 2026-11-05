using System;
using System.Collections.Generic;
using SB.Core.EventBus;
using SB.Scripts.Fleet;
using SB.Scripts.AttackCompo;
using SB.Scripts.Upgrade;
using UnityEngine;

namespace SB.Scripts
{
    [DisallowMultipleComponent]
    public sealed class StageSpawnManager : MonoBehaviour
    {
        [Header("Player Fleet")]
        [SerializeField] private PlayerFleetLoadout playerFleetLoadout;
        [SerializeField] private PlayerFleetManager playerFleetManager;
        [SerializeField] private PlayerFleetUpgradeProvider playerFleetUpgradeProvider;
        [SerializeField] private Transform mainShipSpawnPoint;
        [SerializeField, Tooltip("주 함선의 궤짝 표시와 연결할 장면 화물 관리자.")]
        private CargoManager cargoManager;
        [SerializeField, Tooltip("1~6: 기존 중열/전열 3행. 7: 메인 함선 위 후열. 8: 메인 함선 아래 후열.")] private Transform[] escortShipSpawnPoints = Array.Empty<Transform>();
        [SerializeField] private StageEncounterDirector stageEncounterDirector;
        [SerializeField] private SB.Scripts.Visual.BossBattlePresentation bossPresentation;

        [Header("Enemies")]
        [SerializeField, Tooltip("연속 크리쳐 전투처럼 외부 디렉터가 적 생성을 맡을 때 켭니다.")]
        private bool externalEnemySpawning;
        [SerializeField, Tooltip("해적 챕터의 일반 전투를 항해·크리쳐 웨이브로 진행합니다. 보스 전투는 기존 배치를 사용합니다.")]
        private SeaCreatureSurvivalDirector pirateSeaCreatureDirector;
        [SerializeField] private ChapterDatabase chapterDatabase;
        [SerializeField] private Transform[] spawnPoints = new Transform[StageEnemyLayout.SlotCount];

        [Header("Gizmos")]
        [SerializeField, Min(0.05f)] private float gizmoRadius = 0.35f;

        private readonly BattleParticipantTracker participantTracker = new BattleParticipantTracker();
        private PlayerFleetLoadout runtimePlayerFleetLoadout;
        private MainShip spawnedMainShip;
        private Ship[] spawnedEscortShipsBySlot = Array.Empty<Ship>();
        private int spawnedPlayerFleetVersion = -1;
        private bool shouldResetPlayerFleetOnNextBattle;
        private readonly List<Ship> departureShips = new List<Ship>();

        public PlayerFleetLoadout PlayerFleetLoadout => runtimePlayerFleetLoadout;
        public PlayerFleetUpgradeProvider PlayerFleetUpgradeProvider => playerFleetUpgradeProvider;

        public void PlayTransportDeparture()
        {
            CollectPlayerShips(departureShips);
            stageEncounterDirector?.PlayDeparturePreview(departureShips);
        }

        public void CancelTransportDeparture() => stageEncounterDirector?.CancelDeparturePreview();

        public void CollectPlayerShips(List<Ship> ships)
        {
            ships.Clear();
            if (spawnedMainShip != null) ships.Add(spawnedMainShip);
            foreach (Ship ship in spawnedEscortShipsBySlot)
                if (ship != null) ships.Add(ship);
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
            Bus<StageStartedEvent>.OnEvent += SpawnCurrentStageBattle;
            Bus<StageBattleEndedEvent>.OnEvent += HandleBattleEnded;
            participantTracker.StartListening();
        }

        private void OnDisable()
        {
            Bus<StageStartedEvent>.OnEvent -= SpawnCurrentStageBattle;
            Bus<StageBattleEndedEvent>.OnEvent -= HandleBattleEnded;
            participantTracker.StopListening();
            pirateSeaCreatureDirector?.StopEncounter();
            ClearSpawnedBattleParticipants();
        }

        private void OnDestroy()
        {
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

            if (!TryPreparePlayerFleet(out MainShip mainShip, out List<Ship> escortShips))
                return;

            if (!isBossBattle && pirateSeaCreatureDirector != null &&
                chapterDatabase != null && chapterDatabase.TryGetChapter(chapter, out ChapterContainer container) &&
                container.RouteType == ChapterRouteType.Obtain && container.EnemyFaction == ChapterEnemyFaction.Pirate)
            {
                pirateSeaCreatureDirector.StartPreparedEncounter(mainShip, escortShips, container.EnvironmentProfile);
                return;
            }

            if (!TrySpawnEnemies(chapter, stage, isBossBattle, out List<Enemy> spawnedEnemies))
            {
                return;
            }

            StageEnemySpawnData enemySpawnData = new StageEnemySpawnData(spawnedEnemies);
            BattleSpawnData battleSpawnData = new BattleSpawnData(mainShip, escortShips, enemySpawnData);

            if (stageEncounterDirector == null)
            {
                Debug.LogError($"{nameof(StageSpawnManager)} needs a {nameof(StageEncounterDirector)}.", this);
                return;
            }

            Bus<StageBattleInitializedEvent>.Raise(new StageBattleInitializedEvent(battleSpawnData));
            chapterDatabase.TryGetChapter(chapter, out ChapterContainer currentChapter);
            bool isTransport = currentChapter != null && currentChapter.RouteType == ChapterRouteType.Sell;
            bool showBossEntrance = isBossBattle || (isTransport && currentChapter.IsFinalStage(stage));
            Enemy focus = null;
            if (showBossEntrance && chapterDatabase.TryGetBattleLayout(chapter, stage, isBossBattle, out StageEnemyLayout layout))
                foreach (Enemy enemy in spawnedEnemies)
                    if (enemy.myShipData.SpawnSlot.y * StageEnemyLayout.ColumnCount + enemy.myShipData.SpawnSlot.x == layout.EncounterFocusSlot)
                        focus = enemy;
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
                if (!TryPreparePlayerFleet(out MainShip mainShip, out List<Ship> escorts) ||
                    !TrySpawnLayout(layout, out List<Enemy> enemies)) return false;
                battle = new BattleSpawnData(mainShip, escorts, new StageEnemySpawnData(enemies));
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
            if (!TryPreparePlayerFleet(out MainShip mainShip, out List<Ship> escorts) ||
                !TrySpawnLayout(layout, out List<Enemy> enemies)) return false;
            foreach (Enemy enemy in enemies)
                if (enemy.myShipData.SpawnSlot == new Vector2Int(targetSlot % StageEnemyLayout.ColumnCount,
                    targetSlot / StageEnemyLayout.ColumnCount)) target = enemy;
            if (target == null) return false;
            mainShip?.GetCompo<SB.Core.EntityHealth>()?.ResetHealth();
            foreach (Ship ship in escorts) ship.GetCompo<SB.Core.EntityHealth>()?.ResetHealth();
            battle = new BattleSpawnData(mainShip, escorts, new StageEnemySpawnData(enemies));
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

        private void HandleBattleEnded(StageBattleEndedEvent evt)
        {
            if (!evt.IsClear) bossPresentation?.Cancel();
            // Failed attempts retain their existing full-reset retry behavior.
            shouldResetPlayerFleetOnNextBattle = !evt.IsClear;
        }

        private bool TrySpawnPlayerFleet(out MainShip mainShip, out List<Ship> escortShips)
        {
            mainShip = null;
            escortShips = new List<Ship>();
            Ship[] escortShipsBySlot = new Ship[PlayerFleetLoadout.SlotCount];

            if (runtimePlayerFleetLoadout == null)
            {
                Debug.LogError($"{nameof(StageSpawnManager)} needs a player fleet loadout.", this);
                return false;
            }

            MainShip mainShipPrefab = runtimePlayerFleetLoadout.MainShipPrefab;

            if (mainShipPrefab != null)
            {
                if (mainShipSpawnPoint == null)
                {
                    Debug.LogError($"{nameof(StageSpawnManager)} needs a main ship spawn point.", this);
                    return false;
                }

                mainShip = SpawnShip(
                    mainShipPrefab,
                    mainShipSpawnPoint,
                    out bool isMainShipPooled);

                if (mainShip == null)
                    return false;

                ShipCargoVisualizer cargoVisualizer = mainShip.CargoVisualizer;
                if (cargoVisualizer != null)
                {
                    if (cargoManager == null)
                        Debug.LogError("StageSpawnManager needs a CargoManager for the transport ship.", this);
                    cargoVisualizer.BindCargo(cargoManager);
                }

                mainShip.SetSpawnSlot(PlayerFleetLoadout.MainShipSlot);
                SetPlayerFleetUpgradeProvider(mainShip);
                participantTracker.RegisterMainShip(mainShip, isMainShipPooled);
            }

            int count = runtimePlayerFleetLoadout.EscortSlotCount;

            for (int i = 0; i < count; i++)
            {
                Ship prefab = runtimePlayerFleetLoadout.GetEscortAt(i);

                if (prefab == null)
                    continue;

                if (escortShipSpawnPoints == null || i >= escortShipSpawnPoints.Length)
                {
                    Debug.LogError($"Escort Ship Spawn Point {i + 1} is required by {runtimePlayerFleetLoadout.name}.", this);
                    ClearSpawnedPlayerFleet();
                    return false;
                }

                Transform spawnPoint = escortShipSpawnPoints[i];

                if (spawnPoint == null)
                {
                    Debug.LogError($"Escort Ship Spawn Point {i + 1} is required.", this);
                    ClearSpawnedPlayerFleet();
                    return false;
                }

                Ship escortShip = SpawnShip(
                    prefab,
                    spawnPoint,
                    out bool isEscortShipPooled);

                if (escortShip == null)
                    continue;

                escortShip.SetSpawnSlot(PlayerFleetLoadout.GetEscortSlotCoordinates(i));

                SetPlayerFleetUpgradeProvider(escortShip);
                participantTracker.RegisterEscortShip(escortShip, isEscortShipPooled);
                escortShipsBySlot[i] = escortShip;
                escortShips.Add(escortShip);
            }

            spawnedMainShip = mainShip;
            spawnedEscortShipsBySlot = escortShipsBySlot;
            spawnedPlayerFleetVersion = runtimePlayerFleetLoadout.Version;
            return true;
        }

        public bool TryPreparePlayerFleet(out MainShip mainShip, out List<Ship> escortShips)
        {
            mainShip = null;
            escortShips = new List<Ship>();

            if (shouldResetPlayerFleetOnNextBattle)
            {
                ClearSpawnedPlayerFleet();
                shouldResetPlayerFleetOnNextBattle = false;
            }

            if (runtimePlayerFleetLoadout == null)
            {
                Debug.LogError($"{nameof(StageSpawnManager)} needs a player fleet loadout.", this);
                return false;
            }

            if (!IsSpawnedPlayerFleetCurrent())
            {
                ClearSpawnedPlayerFleet();
                return TrySpawnPlayerFleet(out mainShip, out escortShips);
            }

            ResetSpawnedPlayerFleet(out mainShip, out escortShips);
            return true;
        }

        private bool IsSpawnedPlayerFleetCurrent()
        {
            if (runtimePlayerFleetLoadout == null ||
                spawnedPlayerFleetVersion != runtimePlayerFleetLoadout.Version)
            {
                return false;
            }

            if (runtimePlayerFleetLoadout.MainShipPrefab != null && spawnedMainShip == null)
                return false;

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

        private void ResetSpawnedPlayerFleet(out MainShip mainShip, out List<Ship> escortShips)
        {
            mainShip = spawnedMainShip;
            escortShips = new List<Ship>();

            PrepareShipForBattle(spawnedMainShip, mainShipSpawnPoint);
            if (spawnedMainShip != null && spawnedMainShip.CargoVisualizer != null)
                spawnedMainShip.CargoVisualizer.BindCargo(cargoManager);

            for (int i = 0; i < spawnedEscortShipsBySlot.Length; i++)
            {
                Ship escortShip = spawnedEscortShipsBySlot[i];

                if (escortShip == null)
                    continue;

                Transform spawnPoint = escortShipSpawnPoints != null && i < escortShipSpawnPoints.Length
                    ? escortShipSpawnPoints[i]
                    : null;
                PrepareShipForBattle(escortShip, spawnPoint);
                escortShips.Add(escortShip);
            }
        }

        private void PrepareShipForBattle(Ship ship, Transform spawnPoint)
        {
            if (ship == null)
                return;

            if (spawnPoint != null)
            {
                ship.transform.SetParent(spawnPoint, false);
                ship.transform.SetPositionAndRotation(spawnPoint.position, spawnPoint.rotation);
            }

            ship.gameObject.SetActive(true);
            // Surviving hulls keep current HP; destroyed hulls recover in PrepareForNextBattle.
            // PlayerFleetRecovery continues healing after the next encounter starts.
            ship.PrepareForNextBattle();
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

                Enemy enemy = SpawnEnemy(prefab, spawnPoints[slotIndex], out bool isPooled);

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
            participantTracker.ClearPlayerFleet();
            spawnedMainShip = null;
            spawnedEscortShipsBySlot = Array.Empty<Ship>();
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

                Transform spawnPoint = spawnPoints != null && slotIndex < spawnPoints.Length
                    ? spawnPoints[slotIndex]
                    : null;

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

            if (mainShipSpawnPoint != null)
            {
                Gizmos.color = new Color(0.2f, 1f, 0.45f, 0.9f);
                Gizmos.DrawWireSphere(mainShipSpawnPoint.position, gizmoRadius);
            }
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


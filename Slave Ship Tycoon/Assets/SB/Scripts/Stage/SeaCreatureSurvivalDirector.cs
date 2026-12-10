using System;
using System.Collections.Generic;
using SB.Core;
using SB.Core.EventBus;
using SB.Scripts.Currency;
using SB.Scripts.AttackCompo;
using UnityEngine;

namespace SB.Scripts
{
    public enum SeaVoyagePhase { Sailing, Combat, Finished }

    [DisallowMultipleComponent, DefaultExecutionOrder(-80)]
    public sealed class SeaCreatureSurvivalDirector : MonoBehaviour
    {
        private const int FlyingFishPerWave = 2;
        private const int EnemySpawnColumnCount = 3;

        [Header("Scene references")]
        [SerializeField] private StageSpawnManager fleetSpawner;
        [SerializeField] private PoolingManager poolingManager;
        [SerializeField] private CurrencyManager currencyManager;
        [SerializeField] private SeaCreatureEnemy swarmerPrefab;
        [SerializeField] private SeaCreatureEnemy chargerPrefab;
        [SerializeField] private SeaCreatureEnemy cannonfishPrefab;
        [SerializeField] private SeaCreatureEnemy urchinPrefab;
        [SerializeField] private SeaCreatureEnemy pufferPrefab;
        [SerializeField] private SeaCreatureEnemy sailfishPrefab;
        [SerializeField, Tooltip("잠시 비활성화할 수 있는 돛 크리쳐 스폰 여부입니다.")]
        private bool spawnSailfish;
        [SerializeField] private SeaCreatureEnemy marlinPrefab;
        [SerializeField] private SeaCreatureEnemy flyingFishPrefab;
        [SerializeField] private FlyingFishPayload flyingFishPayload;
        [SerializeField, Range(0f, 1f)] private float marlinChance = 0.18f;
        [SerializeField] private Transform creatureRoot;
        [SerializeField] private SeaVoyageMotor voyageMotor;
        [SerializeField] private ParallaxLayerManager parallaxLayers;
        [SerializeField] private Camera battleCamera;
        [SerializeField, Tooltip("���� �ٱ��� ���� ����. �������� ������ ������ ����մϴ�.")]
        private Transform[] entryPoints = Array.Empty<Transform>();

        [Header("Sailing and encounters")]
        [SerializeField] private bool startOnPlay = true;
        [SerializeField, Tooltip("�׽�Ʈ ���� R ������ Ű�Դϴ�. ���� é�� �帧�� ������ ���� ���ϴ�.")]
        private bool allowRestartShortcut = true;
        [SerializeField, Min(1)] private int rewardChapter = 1;
        [SerializeField, Min(1), Tooltip("�� ������ ù ���̺꿡 ��ġ�ϴ� ũ���� ���Դϴ�.")]
        private int initialCreatures = 6;
        [SerializeField, Min(1)] private int maximumAlive = 16;
        [SerializeField, Min(0.1f), Tooltip("���� �ܰ迡�� �Դ�� ī�޶� ������ �����ϴ� �ʴ� �Ÿ��Դϴ�. ���� �߿��� �����մϴ�.")]
        private float cruiseSpeed = 1.5f;
        [SerializeField, Min(0.1f), Tooltip("World units sailed from departure to the next combat region.")]
        private float encounterTravelDistance = 4.65f;
        [UnityEngine.Serialization.FormerlySerializedAs("encounterSpawnLeadDistance")]
        [SerializeField, Min(0f), Tooltip("How far ahead of the arrival point the camera would frame the first enemy group.")]
        private float encounterApproachDistance = 2f;
        [SerializeField, Min(0f), Tooltip("Minimum world-space gap between the fleet's bow and waiting enemies at arrival.")]
        private float approachFleetClearance = 0.45f;
        [SerializeField, Min(0.01f), Tooltip("항해 시작과 조우 정지에 사용하는 속도 전환 시간입니다.")]
        private float sailingBlendSeconds = 0.4f;
        private float sailingSpeed;
        private float sailingStartDistance;
        private float sailingElapsed;
        [SerializeField] private Vector2 sailingFormationOffset = new Vector2(0.25f, 0.06f);
        [SerializeField, Min(0.01f)] private float sailingRegroupSeconds = 0.8f;
        private readonly System.Random formationRandom = new System.Random();
        private readonly List<(Ship Ship, Transform Parent, int Generation, Vector3 Position, Vector3 Offset)> sailingFormation =
            new List<(Ship, Transform, int, Vector3, Vector3)>();
        [Header("Waves in each encounter")]
        [SerializeField, Range(1, 2)] private int wavesPerEncounter = 2;
        [SerializeField, Min(0), Tooltip("���� ���̺긶�� ù ���̺� ���� �߰��ϴ� ũ���� ���Դϴ�.")]
        private int groupSize = 2;
        [SerializeField, Range(0.01f, 1f), Tooltip("���� ���̺��� ���� ��ü �� �� ������ óġ�ϸ� ���� ���� ���� ���� ���̺갡 �շ��մϴ�.")]
        private float nextWaveKillRatio = 0.7f;
        [SerializeField, Min(0f), Tooltip("������ ���̺긦 ������ ��� ���� ������� �� �����ر��� ��ٸ��� �ð��Դϴ�.")]
        private float waveDelaySeconds = 0.6f;
        [Header("Reinforcement entrance")]
        [SerializeField, Min(0.1f), Tooltip("��ü ��ü�� ȭ�� ������ �ۿ� �ֵ��� �߰��ϴ� ���� �Ÿ��Դϴ�.")]
        private float reinforcementOffscreenPadding = 0.5f;
        [SerializeField, Min(0f), Tooltip("ȭ�� �ۿ��� ��� ��ġ�� �յڷ� �л��ϴ� �Ÿ��Դϴ�.")]
        private float reinforcementEntryDepth = 0.8f;
        [SerializeField, Min(0.1f), Tooltip("������ ȭ�� ������ ����� ������ �ӵ��Դϴ�. ���� �Ŀ��� �� ũ������ ���� �ӵ��� ����մϴ�.")]
        private float reinforcementEntrySpeed = 2.2f;
        [SerializeField, Range(0f, 1f)] private float chargerChance = 0.2f;
        [SerializeField, Range(0f, 1f)] private float cannonfishChance = 0.25f;
        [SerializeField] private Vector2 verticalBounds = new Vector2(-0.15f, 3.1f);
        [SerializeField, Min(0f)] private float entryJitter = 0.18f;
        [SerializeField, Min(0f)] private float entryDepth = 0.65f;
        [SerializeField, Min(0.1f), Tooltip("Horizontal distance between enemy rear, middle, and front spawn columns.")]
        private float spawnColumnSpacing = 0.8f;

        private readonly List<SeaCreatureEnemy> reservedCreatures = new List<SeaCreatureEnemy>();
        private readonly HashSet<SeaCreatureEnemy> reservedPrefabs = new HashSet<SeaCreatureEnemy>();
        private readonly HashSet<SeaCreatureEnemy> reservedSet = new HashSet<SeaCreatureEnemy>();
        private readonly HashSet<SeaCreatureEnemy> activeCreatures = new HashSet<SeaCreatureEnemy>();
        private readonly List<DyingCreature> dyingCreatures = new List<DyingCreature>();
        private readonly List<SeaCreatureTarget> fleetTargets = new List<SeaCreatureTarget>();
        private readonly List<Enemy> enemyRoster = new List<Enemy>();
        private readonly HashSet<SeaCreatureEnemy> currentWaveCreatures = new HashSet<SeaCreatureEnemy>();
        private readonly List<FleetCombatSettings> fleetCombatSettings = new List<FleetCombatSettings>();
        private int currentWavePlanned;
        private int currentWaveSpawned;
        private int firstFlyingFishEntry;
        private ChapterEnvironmentProfile environmentProfile;
        private int currentWaveDefeated;
        private int pendingWaveSpawns;
        private float waveTransitionRemaining;
        private float widestCreatureHalfWidth;
        private float fastestEncounterDrift;
        private long startingGold;

        private readonly struct FleetCombatSettings
        {
            private readonly TargetSelector selector;
            private readonly TargetSelectionMode selectionMode;
            private readonly bool requiresEngagement;

            public FleetCombatSettings(Ship ship)
            {
                selector = ship.GetCompo<TargetSelector>();
                selectionMode = selector != null ? selector.SelectionMode : default;
                requiresEngagement = selector != null && selector.RequiresEngagedSeaCreatures;
            }

            public void Restore()
            {
                if (selector == null) return;
                selector.SetSelectionMode(selectionMode);
                selector.SetRequiresEngagedSeaCreatures(requiresEngagement);
            }
        }

        private readonly struct DyingCreature
        {
            public readonly SeaCreatureEnemy Creature;
            public readonly float ReleaseAt;
            public DyingCreature(SeaCreatureEnemy creature)
            {
                Creature = creature;
                ReleaseAt = Time.time + creature.DeathSeconds;
            }
        }

        public bool IsRunning { get; private set; }
        public bool IsPaused { get; private set; }
        public SeaVoyagePhase Phase { get; private set; } = SeaVoyagePhase.Finished;
        public bool IsSailing => IsRunning && Phase == SeaVoyagePhase.Sailing;
        public int EncounterCount { get; private set; }
        public int WavesPerEncounter => wavesPerEncounter;
        public int Wave { get; private set; }
        public int KillCount { get; private set; }
        public int SpawnedCount { get; private set; }
        public int ActiveCount => activeCreatures.Count;
        public int CurrentWavePlanned => currentWavePlanned;
        public int CurrentWaveSpawned => currentWaveSpawned;
        public int CurrentWaveDefeated => currentWaveDefeated;
        public float CurrentWaveKillRatio => currentWavePlanned > 0 ? (float)currentWaveDefeated / currentWavePlanned : 0f;
        public float ElapsedSeconds { get; private set; }
        public float DistanceTravelled { get; private set; }
        public float CruiseSpeed => cruiseSpeed;
        public float SailingSpeed => sailingSpeed;
        public long EarnedGold => currencyManager != null
            ? Math.Max(0L, currencyManager.GetCurrency(CurrencyType.Gold) - startingGold) : 0L;
        public IReadOnlyCollection<SeaCreatureEnemy> ActiveCreatures => activeCreatures;
        internal bool HasSinkingFlyingFish
        {
            get
            {
                foreach (var entry in dyingCreatures)
                    if (entry.Creature != null && entry.Creature.IsFlyingFishSinking) return true;
                return false;
            }
        }

        private void OnEnable()
        {
            Bus<EnemyEvents.EnemyDead>.OnEvent += HandleCreatureDead;
            Bus<StageBattleEndedEvent>.OnEvent += HandleBattleEnded;
        }

        private void Start()
        {
            if (startOnPlay) StartEncounter();
        }

        private void OnDisable()
        {
            Bus<EnemyEvents.EnemyDead>.OnEvent -= HandleCreatureDead;
            Bus<StageBattleEndedEvent>.OnEvent -= HandleBattleEnded;
            StopEncounter();
        }

        private void Update()
        {
            if (allowRestartShortcut && Input.GetKeyDown(KeyCode.R)) RestartEncounter();
            ReleaseDeadCreatures();
            if (!IsRunning || IsPaused) return;

            ElapsedSeconds += Time.deltaTime;
            if (Phase == SeaVoyagePhase.Sailing) UpdateSailing();
            else if (Phase == SeaVoyagePhase.Combat) UpdateCombat();
        }

        private void UpdateSailing()
        {
            // For short legs, accelerate only as far as we can brake within the region spacing.
            float acceleration = cruiseSpeed / sailingBlendSeconds;
            float blendSeconds = Mathf.Min(sailingBlendSeconds, Mathf.Sqrt(encounterTravelDistance / acceleration));
            float peakSpeed = acceleration * blendSeconds;
            float duration = encounterTravelDistance / peakSpeed + blendSeconds;
            sailingElapsed = Mathf.Min(sailingElapsed + Time.deltaTime, duration);

            float rampTime = Mathf.Min(sailingElapsed, blendSeconds);
            float brakingTime = Mathf.Max(0f, sailingElapsed - (duration - blendSeconds));
            float distance = peakSpeed * (sailingElapsed - rampTime * 0.5f) -
                acceleration * brakingTime * brakingTime * 0.5f;
            bool hasArrived = sailingElapsed >= duration;
            if (hasArrived) distance = encounterTravelDistance;

            sailingSpeed = hasArrived ? 0f : acceleration * (rampTime - brakingTime);
            DistanceTravelled = sailingStartDistance + distance;
            voyageMotor.SetDistance(DistanceTravelled);
            ApplySailingPresentation(sailingSpeed / cruiseSpeed);

            if (activeCreatures.Count == 0)
            {
                // Place the waiting group in world space before the camera sails into view of it.
                ApplySailingFormation(0f);
                float remainingDistance = encounterTravelDistance - distance;
                float approachOffset = Mathf.Max(0f, remainingDistance - encounterApproachDistance);
                float driftUntilArrival = fastestEncounterDrift * (duration - sailingElapsed + Time.deltaTime);
                float minimumFrontX = GetFleetBowX() + remainingDistance + approachFleetClearance +
                    widestCreatureHalfWidth + driftUntilArrival;
                SpawnGroup(initialCreatures, false, approachOffset, minimumFrontX);
            }

            float regroup = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(
                (duration - sailingElapsed) / sailingRegroupSeconds));
            ApplySailingFormation(regroup);

            if (hasArrived && activeCreatures.Count > 0)
                BeginCombat();
        }

        private float GetFleetBowX()
        {
            float bowX = float.NegativeInfinity;
            foreach (SeaCreatureTarget member in fleetTargets)
            {
                if (!member.IsAlive) continue;
                var body = member.Ship.GetCompo<EntityAnimator>()?.RuntimeAnimator?.GetComponent<SpriteRenderer>();
                float rightEdge = body != null && body.sprite != null ? body.bounds.max.x : member.Ship.transform.position.x;
                bowX = Mathf.Max(bowX, rightEdge);
            }
            return bowX;
        }

        private void BeginSailing()
        {
            Phase = SeaVoyagePhase.Sailing;
            sailingStartDistance = DistanceTravelled;
            sailingElapsed = 0f;
            sailingSpeed = 0f;
            SetFleetMovement(true);
            foreach (SeaCreatureTarget member in fleetTargets)
            {
                if (!member.IsAlive) continue;
                Ship ship = member.Ship;
                var offset = new Vector3(
                    Mathf.Lerp(-Mathf.Abs(sailingFormationOffset.x), 0f, (float)formationRandom.NextDouble()),
                    Mathf.Abs(sailingFormationOffset.y) * (2f * (float)formationRandom.NextDouble() - 1f),
                    0f);
                sailingFormation.Add((ship, ship.transform.parent, ship.SpawnGeneration, ship.transform.localPosition, offset));
            }
            Bus<StartEncounterSequence>.Raise(new StartEncounterSequence());
            ApplySailingPresentation(0f);
        }

        private void BeginCombat()
        {
            RestoreSailingFormation();
            Phase = SeaVoyagePhase.Combat;
            foreach (SeaCreatureTarget member in fleetTargets)
                member.Lantern?.SetCombatActive(true);
            Wave = 1;
            waveTransitionRemaining = waveDelaySeconds;
            currentWaveCreatures.Clear();
            currentWavePlanned = activeCreatures.Count;
            currentWaveSpawned = activeCreatures.Count;
            currentWaveDefeated = 0;
            pendingWaveSpawns = 0;
            foreach (SeaCreatureEnemy creature in activeCreatures)
            {
                currentWaveCreatures.Add(creature);
                creature.Engage();
            }
            SetFleetMovement(false);
            ApplySailingPresentation(0f);
            foreach (SeaCreatureTarget member in fleetTargets)
                member.Ship?.ClearSailingPresentation();
            Bus<StopEncounterSequence>.Raise(new StopEncounterSequence());
        }

        private void UpdateCombat()
        {
            SpawnPendingWave();
            int threshold = Mathf.CeilToInt(currentWavePlanned * nextWaveKillRatio);
            if (Wave < wavesPerEncounter && currentWavePlanned > 0 && pendingWaveSpawns == 0 && currentWaveDefeated >= threshold)
            {
                // Reinforcements can arrive while the previous wave is still fighting.
                Wave++;
                currentWaveCreatures.Clear();
                currentWavePlanned = Mathf.Min(maximumAlive, initialCreatures + (Wave - 1) * groupSize);
                currentWaveSpawned = 0;
                currentWaveDefeated = 0;
                pendingWaveSpawns = currentWavePlanned;
                SpawnPendingWave();
                waveTransitionRemaining = waveDelaySeconds;
                return;
            }

            // Sinking bodies keep their pool lifetime while the next departure starts.
            if (Wave < wavesPerEncounter || pendingWaveSpawns > 0 || activeCreatures.Count > 0) return;
            if (HasSinkingFlyingFish) return;
            waveTransitionRemaining -= Time.deltaTime;
            if (waveTransitionRemaining > 0f) return;

            foreach (SeaCreatureTarget member in fleetTargets)
                member.Lantern?.SetCombatActive(false);
            if (!PrepareFleetForNextEncounter()) return;
            Bus<SeaCreatureEncounterClearedEvent>.Raise(new SeaCreatureEncounterClearedEvent());
            EncounterCount++;
            Wave = 0;
            BeginSailing();
        }

        private bool PrepareFleetForNextEncounter()
        {
            // Use the normal cleared-battle preparation even when the formation is unchanged:
            // destroyed escorts recover their hull/HP, while surviving escorts retain current HP.
            RestoreFleetCombatSettings();
            if (!fleetSpawner.TryPreparePlayerFleet(out List<Ship> escorts))
            {
                StopEncounter();
                return false;
            }
            ConfigureFleet(escorts);
            PublishBattle(escorts, continuesVoyage: true);
            return true;
        }

        private void SpawnPendingWave()
        {
            if (pendingWaveSpawns <= 0) return;
            pendingWaveSpawns -= SpawnGroup(pendingWaveSpawns, true);
        }

        public void StartEncounter()
        {
            if (IsRunning) return;
            if (!ValidateReferences()) return;
            Bus<StageStartedEvent>.Raise(new StageStartedEvent(rewardChapter, 1, ChapterRouteType.Obtain, false));
            if (!fleetSpawner.TryPreparePlayerFleet(out List<Ship> escorts)) return;
            StartPreparedEncounter(escorts);
        }

        private bool ValidateReferences()
        {
            if (fleetSpawner == null || poolingManager == null || cannonfishPrefab == null ||
                urchinPrefab == null || creatureRoot == null || voyageMotor == null || battleCamera == null || entryPoints.Length == 0)
            {
                Debug.LogError("SeaCreatureSurvivalDirector requires fleet, pool, creature prefabs, root, camera and entry points.", this);
                return false;
            }
            foreach (Transform entry in entryPoints)
                if (entry == null)
                {
                    Debug.LogError("SeaCreatureSurvivalDirector has an unassigned entry point.", this);
                    return false;
                }
            return true;
        }

        // Production uses the StageStartedEvent already raised by GameFlowManager.
        // The spawner supplies the fleet so no stage event or fleet preparation is repeated.
        public void StartPreparedEncounter(List<Ship> escorts, ChapterEnvironmentProfile profile = null)
        {
            if (IsRunning || !ValidateReferences()) return;
            environmentProfile = profile;
            EnsureCreatureReserve();
            Wave = 0;
            EncounterCount = 0;
            KillCount = 0;
            SpawnedCount = 0;
            currentWaveCreatures.Clear();
            currentWavePlanned = 0;
            currentWaveSpawned = 0;
            currentWaveDefeated = 0;
            pendingWaveSpawns = 0;
            ElapsedSeconds = 0f;
            DistanceTravelled = 0f;
            voyageMotor.SetDistance(0f);
            startingGold = currencyManager != null ? currencyManager.GetCurrency(CurrencyType.Gold) : 0L;
            ConfigureFleet(escorts);

            IsRunning = true;
            PublishBattle(escorts);
            // Battle initialization puts ships in Idle, so start sailing after publishing.
            BeginSailing();
        }

        private void ConfigureFleet(List<Ship> escorts)
        {
            fleetTargets.Clear();
            foreach (Ship escort in escorts)
            {
                fleetTargets.Add(new SeaCreatureTarget(escort));
                fleetCombatSettings.Add(new FleetCombatSettings(escort));
                TargetSelector selector = escort.GetCompo<TargetSelector>();
                if (selector != null && selector.Team == TargetTeam.Opponent)
                {
                    selector.SetSelectionMode(TargetSelectionMode.Nearest);
                    selector.SetRequiresEngagedSeaCreatures(true);
                }
            }
        }

        private void SetFleetMovement(bool isMoving)
        {
            foreach (SeaCreatureTarget member in fleetTargets)
                if (member.IsAlive)
                    member.Ship.ChangeState(isMoving ? ShipStateType.Move : ShipStateType.Idle);
        }

        private void ApplySailingPresentation(float strength)
        {
            float referenceSeaSpeed = parallaxLayers != null ? parallaxLayers.SeaCruiseSpeed : 0f;
            if (referenceSeaSpeed > 0f) parallaxLayers.SetTravelSpeedMultiplier(sailingSpeed / referenceSeaSpeed);
            else parallaxLayers?.SetTravelStrength(strength);
            foreach (SeaCreatureTarget member in fleetTargets)
                if (member.IsAlive) member.Ship.SetSailingPresentation(strength, sailingSpeed, cruiseSpeed);
        }

        private void PublishBattle(List<Ship> escorts, bool continuesVoyage = false)
        {
            var battle = new BattleSpawnData(null, escorts, fleetSpawner.CreateEnemySpawnData(enemyRoster));
            Bus<StageBattleInitializedEvent>.Raise(new StageBattleInitializedEvent(battle, continuesVoyage));
            Bus<BattleStartEvent>.Raise(new BattleStartEvent(battle));
        }

        private void EnsureCreatureReserve()
        {
            widestCreatureHalfWidth = 0f;
            fastestEncounterDrift = 0f;
            // Every wave can overlap with earlier sinking bodies. Reserve the entire
            // encounter per kind so every spawn is already in the battle roster.
            int reservePerKind = 0;
            for (int wave = 0; wave < wavesPerEncounter; wave++)
                reservePerKind += Mathf.Min(maximumAlive, initialCreatures + wave * groupSize);
            if (HasChapterCreatureRoster)
            {
                foreach (SeaCreatureEnemy prefab in environmentProfile.SeaCreaturePrefabs)
                    ReservePrefab(prefab, reservePerKind);
                if (environmentProfile.AerialCreaturePrefab != null)
                    ReservePrefab(environmentProfile.AerialCreaturePrefab, wavesPerEncounter);
            }
            else if (UsesPirateCreatures)
            {
                ReservePrefab(cannonfishPrefab, reservePerKind);
                ReservePrefab(urchinPrefab, reservePerKind);
                if (pufferPrefab != null) ReservePrefab(pufferPrefab, reservePerKind);
                if (spawnSailfish) ReservePrefab(sailfishPrefab, reservePerKind);
                if (marlinPrefab != null) ReservePrefab(marlinPrefab, reservePerKind);
                if (flyingFishPrefab != null)
                    ReservePrefab(flyingFishPrefab, wavesPerEncounter * FlyingFishPerWave);
            }
            else
            {
                ReservePrefab(cannonfishPrefab, reservePerKind);
                ReservePrefab(urchinPrefab, reservePerKind);
            }
        }

        private void ReservePrefab(SeaCreatureEnemy prefab, int count)
        {
            widestCreatureHalfWidth = Mathf.Max(widestCreatureHalfWidth, prefab.VisualHalfWidth);
            fastestEncounterDrift = Mathf.Max(fastestEncounterDrift, prefab.EncounterDriftSpeed);
            if (!reservedPrefabs.Add(prefab)) return;
            int first = reservedCreatures.Count;
            for (int i = 0; i < count; i++)
            {
                SeaCreatureEnemy creature = poolingManager.Get(prefab, creatureRoot.position, Quaternion.identity, creatureRoot);
                reservedCreatures.Add(creature);
                reservedSet.Add(creature);
                enemyRoster.Add(creature);
            }
            for (int i = first; i < reservedCreatures.Count; i++)
                poolingManager.Release(reservedCreatures[i]);
        }

        private bool HasChapterCreatureRoster => environmentProfile?.SeaCreaturePrefabs.Count > 0;

        private bool UsesPirateCreatures =>
            !HasChapterCreatureRoster && cannonfishPrefab != null && urchinPrefab != null && sailfishPrefab != null &&
            environmentProfile?.SwarmerSprite == null && environmentProfile?.ChargerSprite == null;

        private SeaCreatureEnemy SelectCreaturePrefab(int index, bool isReinforcement)
        {
            if (HasChapterCreatureRoster)
                return environmentProfile.SeaCreaturePrefabs[index % environmentProfile.SeaCreaturePrefabs.Count];

            float roll = UnityEngine.Random.value;
            if (!UsesPirateCreatures)
                return roll < chargerChance ? urchinPrefab : cannonfishPrefab;

            if (!isReinforcement && initialCreatures >= 3)
            {
                if (index == 0) return cannonfishPrefab;
                if (index == 1) return urchinPrefab;
                if (index == 2 && pufferPrefab != null) return pufferPrefab;
                if (index == 2 && spawnSailfish) return sailfishPrefab;
                if ((index == 2 || index == 3) && marlinPrefab != null) return marlinPrefab;
            }
            if (marlinPrefab != null && marlinChance > 0f)
            {
                if (roll < marlinChance) return marlinPrefab;
                roll = (roll - marlinChance) / (1f - marlinChance);
            }
            if (roll < cannonfishChance) return cannonfishPrefab;
            if (spawnSailfish && roll < cannonfishChance + chargerChance) return sailfishPrefab;
            if (pufferPrefab != null && UnityEngine.Random.value < 0.30f) return pufferPrefab;
            return urchinPrefab;
        }

        private static readonly int SeaNearColorId = Shader.PropertyToID("_NearColor");

        private int SpawnGroup(int count, bool isReinforcement, float approachOffset = 0f,
            float minimumFrontX = float.NegativeInfinity)
        {
            Material seaMaterial = environmentProfile?.SeaMaterial;
            Color? seaColor = seaMaterial != null && seaMaterial.HasProperty(SeaNearColorId)
                ? seaMaterial.GetColor(SeaNearColorId) : null;
            int waveSize = isReinforcement ? currentWavePlanned : count;
            SeaCreatureEnemy aerialPrefab = HasChapterCreatureRoster
                ? environmentProfile.AerialCreaturePrefab : null;
            int aerialCount = aerialPrefab != null ? 1 : 0;
            int entryOffset = 0;
            if (UsesPirateCreatures && flyingFishPrefab != null)
            {
                aerialPrefab = flyingFishPrefab;
                aerialCount = Mathf.Min(waveSize, FlyingFishPerWave);
                if (!isReinforcement) firstFlyingFishEntry = UnityEngine.Random.Range(0, entryPoints.Length);
                entryOffset = firstFlyingFishEntry + (isReinforcement ? Wave - 1 : 0);
            }
            // Use the full wave's indices so partial reinforcements keep the same mix and entry order.
            int firstAerialIndex = waveSize - aerialCount;
            int spawned = 0;
            for (int i = 0; i < count && activeCreatures.Count < maximumAlive; i++)
            {
                int entryIndex = isReinforcement ? currentWaveSpawned : i;
                Transform entry = entryPoints[(entryIndex + entryOffset) % entryPoints.Length];
                Vector3 position = entry.position;
                SeaCreatureEnemy prefab = entryIndex >= firstAerialIndex ? aerialPrefab : SelectCreaturePrefab(entryIndex, isReinforcement);
                float cameraDepth = Vector3.Dot(position - battleCamera.transform.position, battleCamera.transform.forward);
                float rightEdge = battleCamera.ViewportToWorldPoint(new Vector3(1f, 0.5f, cameraDepth)).x;
                // Each batch fills the rear and middle slots before using the front slot.
                int columnFromRear = spawned % EnemySpawnColumnCount;
                if (isReinforcement)
                {
                    // Keep the rear column inside the viewport so the rise is visible.
                    float rearX = rightEdge - widestCreatureHalfWidth - 0.15f;
                    position.x = rearX - columnFromRear * spawnColumnSpacing;
                }
                else
                {
                    float frontX = Mathf.Min(position.x + UnityEngine.Random.Range(0f, entryDepth),
                        rightEdge - widestCreatureHalfWidth - 0.6f);
                    int columnFromFront = EnemySpawnColumnCount - 1 - columnFromRear;
                    position.x = Mathf.Max(frontX + approachOffset, minimumFrontX) + columnFromFront * spawnColumnSpacing;
                }
                position.y = Mathf.Clamp(position.y + UnityEngine.Random.Range(-entryJitter, entryJitter), verticalBounds.x, verticalBounds.y);
                SeaCreatureEnemy creature = poolingManager.Get(prefab, position, Quaternion.identity, creatureRoot);
                if (!reservedSet.Contains(creature))
                {
                    Debug.LogError("Creature reserve was exhausted. Restart after changing the population limit.", this);
                    poolingManager.Release(creature);
                    return spawned;
                }
                if (!UsesPirateCreatures)
                    creature.SetBodySprite(null);
                creature.SetSpawnSlot(new Vector2Int(0, 0));
                creature.BeginEncounter(fleetTargets, reservedCreatures, verticalBounds, seaColor: seaColor,
                    payload: prefab == flyingFishPrefab ? flyingFishPayload : null);
                if (isReinforcement) creature.BeginReinforcementEntry(rightEdge, reinforcementEntrySpeed);
                activeCreatures.Add(creature);
                if (isReinforcement)
                {
                    currentWaveCreatures.Add(creature);
                    currentWaveSpawned++;
                }
                SpawnedCount++;
                Bus<SeaCreatureSpawnedEvent>.Raise(new SeaCreatureSpawnedEvent(creature));
                spawned++;
            }
            return spawned;
        }

        private void HandleCreatureDead(EnemyEvents.EnemyDead evt)
        {
            if (!IsRunning || evt.Entity is not SeaCreatureEnemy creature || !activeCreatures.Remove(creature)) return;
            KillCount++;
            if (currentWaveCreatures.Remove(creature)) currentWaveDefeated++;
            creature.BeginDying();
            dyingCreatures.Add(new DyingCreature(creature));
        }

        private void ReleaseDeadCreatures()
        {
            for (int i = dyingCreatures.Count - 1; i >= 0; i--)
            {
                if (Time.time < dyingCreatures[i].ReleaseAt) continue;
                poolingManager.Release(dyingCreatures[i].Creature);
                dyingCreatures.RemoveAt(i);
            }
        }

        private void HandleBattleEnded(StageBattleEndedEvent evt) => StopEncounter(true);

        public void StopEncounter() => StopEncounter(false);

        private void StopEncounter(bool keepSinkingFlyingFish)
        {
            RestoreSailingFormation();
            bool wasRunning = IsRunning;
            IsRunning = false;
            sailingSpeed = 0f;
            Phase = SeaVoyagePhase.Finished;
            RestoreTimeScale();
            if (poolingManager != null)
            {
                foreach (SeaCreatureEnemy creature in activeCreatures)
                    if (creature != null) poolingManager.Release(creature);
                for (int i = dyingCreatures.Count - 1; i >= 0; i--)
                {
                    var creature = dyingCreatures[i].Creature;
                    if (keepSinkingFlyingFish && creature != null && creature.IsFlyingFishSinking) continue;
                    if (creature != null) poolingManager.Release(creature);
                    dyingCreatures.RemoveAt(i);
                }
            }
            activeCreatures.Clear();
            currentWaveCreatures.Clear();
            pendingWaveSpawns = 0;
            if (poolingManager == null) dyingCreatures.Clear();
            RestoreFleetCombatSettings();
            if (wasRunning) SetFleetMovement(false);
            if (wasRunning) ApplySailingPresentation(0f);
            foreach (SeaCreatureTarget member in fleetTargets)
            {
                member.Lantern?.SetCombatActive(false);
                member.Ship?.ClearSailingPresentation();
            }
            fleetTargets.Clear();
            if (voyageMotor != null && wasRunning && !HasSinkingFlyingFish) voyageMotor.SetDistance(0f);
            if (wasRunning) Bus<StopEncounterSequence>.Raise(new StopEncounterSequence());
        }

        private void ApplySailingFormation(float strength)
        {
            foreach (var entry in sailingFormation)
                if (entry.Ship != null && entry.Ship.SpawnGeneration == entry.Generation &&
                    entry.Ship.transform.parent == entry.Parent)
                    entry.Ship.transform.localPosition = entry.Position + entry.Offset * strength;
        }

        private void RestoreSailingFormation()
        {
            ApplySailingFormation(0f);
            sailingFormation.Clear();
        }

        private void RestoreFleetCombatSettings()
        {
            foreach (FleetCombatSettings settings in fleetCombatSettings) settings.Restore();
            fleetCombatSettings.Clear();
        }

        public void RestartEncounter()
        {
            RestoreTimeScale();
            if (IsRunning) Bus<StageBattleEndedEvent>.Raise(new StageBattleEndedEvent(false));
            StopEncounter();
            fleetSpawner.ClearSpawnedBattleParticipants();
            StartEncounter();
        }

        public void TogglePause()
        {
            if (!IsRunning) return;
            if (IsPaused) RestoreTimeScale();
            else
            {
                BattleTimePause.Pause(this);
                IsPaused = true;
            }
        }

        private void RestoreTimeScale()
        {
            if (!IsPaused) return;
            BattleTimePause.Resume(this);
            IsPaused = false;
        }
    }
}


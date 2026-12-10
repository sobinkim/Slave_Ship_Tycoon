using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using SB.Core;
using SB.Core.EventBus;
using SB.Scripts;
using SB.Scripts.Fleet;
using SB.Scripts.Reward;
using SB.Scripts.Visual;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.SceneManagement;

namespace SB.Editor
{
    public sealed class ContentProductionWindow : EditorWindow
    {
        [SerializeField] private EscortShipCatalog catalog;
        [SerializeField] private EscortGachaTable gacha;
        [SerializeField] private ChapterDatabase database;
        [SerializeField] private StageSpawnManager spawner;
        [SerializeField] private GameFlowManager gameFlow;
        [SerializeField] private RewardManager rewards;
        [SerializeField] private ChapterEnvironmentController environment;
        [SerializeField] private ChapterEnvironmentProfile testEnvironment;
        [SerializeField] private PlayerFleetLoadout testFleet;
        [SerializeField] private StageEnemyLayout[] testLayouts = Array.Empty<StageEnemyLayout>();
        [SerializeField, Min(1f)] private float timeoutSeconds = 90f;
        [SerializeField] private int randomSeed = 12345;

        private readonly List<ContentProductionValidator.Issue> issues = new();
        private readonly List<TestResult> results = new();
        private readonly List<(Ship ship, UnityAction listener)> deathListeners = new();
        private StageEnemyLayout[] queue;
        private int nextIndex;
        private bool running;
        private bool combatStarted;
        private bool finishPending;
        private bool rewardsWereEnabled;
        private double spawnTime;
        private double combatTime;
        private double firstLoss;
        private float mainDamage;
        private float lastMainHealth;
        private EntityHealth mainHealth;
        private TestResult currentResult;
        private UnityEngine.Random.State savedRandom;
        private ChapterEnvironmentProfile savedEnvironment;
        private Vector2 scroll;
        private string status = "Play Mode의 전투 화면에서 참조와 시험 편성을 지정하세요.";

        private sealed class TestResult
        {
            public string Layout;
            public string Outcome;
            public string Fleet;
            public int Seed;
            public double Seconds;
            public double FirstLoss = -1;
            public float MainDamage;
            public float MainRemaining;
        }

        [MenuItem("SB/Content Production/Workbench")]
        public static void Open() => GetWindow<ContentProductionWindow>("콘텐츠 양산");

        public static void OpenSamplePilot()
        {
            const string scenePath = "Assets/SB/Animations/Scenes/SampleScene.unity";
            Scene scene = SceneManager.GetActiveScene();
            if (scene.path != scenePath)
            {
                if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
                scene = EditorSceneManager.OpenScene(scenePath);
            }

            var window = GetWindow<ContentProductionWindow>("콘텐츠 양산");
            window.LoadPilot();
            window.Show();
            if (window.spawner != null && window.gameFlow != null && window.rewards != null &&
                window.environment != null && window.testLayouts.Length > 0)
                Debug.Log($"Content production pilot ready: {window.testLayouts.Length} layouts in {scene.name}.");
        }

        public static void OpenWith(StageEnemyLayout layout)
        {
            var window = GetWindow<ContentProductionWindow>("콘텐츠 양산");
            if (!window.running) window.testLayouts = new[] { layout };
            window.Show();
        }

        private void OnEnable()
        {
            EditorApplication.update += Tick;
            EditorApplication.playModeStateChanged += HandlePlayModeChanged;
        }

        private void OnDisable()
        {
            StopTests();
            EditorApplication.update -= Tick;
            EditorApplication.playModeStateChanged -= HandlePlayModeChanged;
        }

        private void HandlePlayModeChanged(PlayModeStateChange state)
        {
            if (state == PlayModeStateChange.ExitingPlayMode) StopTests();
        }

        private void OnGUI()
        {
            scroll = EditorGUILayout.BeginScrollView(scroll);
            EditorGUILayout.LabelField("등록·참조 검사", EditorStyles.boldLabel);
            using (new EditorGUI.DisabledScope(running))
            {
                if (GUILayout.Button("파일럿 예시 불러오기")) LoadPilot();
                catalog = (EscortShipCatalog)EditorGUILayout.ObjectField("Catalog", catalog, typeof(EscortShipCatalog), false);
                gacha = (EscortGachaTable)EditorGUILayout.ObjectField("Gacha", gacha, typeof(EscortGachaTable), false);
                database = (ChapterDatabase)EditorGUILayout.ObjectField("Chapters", database, typeof(ChapterDatabase), false);
                if (GUILayout.Button("지정한 데이터 검사"))
                {
                    issues.Clear();
                    issues.AddRange(ContentProductionValidator.Validate(catalog, gacha, database));
                    status = $"검사 완료: 확인 항목 {issues.Count}개. 데이터는 변경하지 않았습니다.";
                }
            }
            foreach (var issue in issues)
            {
                EditorGUILayout.BeginHorizontal();
                EditorGUILayout.LabelField(issue.Message, EditorStyles.wordWrappedLabel);
                using (new EditorGUI.DisabledScope(issue.Context == null))
                    if (GUILayout.Button("선택", GUILayout.Width(45f))) Selection.activeObject = issue.Context;
                EditorGUILayout.EndHorizontal();
            }
            EditorGUILayout.Space(12f);
            EditorGUILayout.LabelField("선택 편성 전투 / 연속 비교", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox("일반 함대전으로 직접 시험합니다. 해적 크리쳐 분기는 거치지 않습니다. 매 편성마다 함선을 다시 생성해 체력을 초기화하고, 시험 중 보상·경험치 지급과 챕터 진행을 보류합니다. 편성·강화·지휘 설정은 시험 도중 바꾸지 마세요.", MessageType.Info);
            using (new EditorGUI.DisabledScope(running))
            {
                spawner = (StageSpawnManager)EditorGUILayout.ObjectField("Spawner", spawner, typeof(StageSpawnManager), true);
                gameFlow = (GameFlowManager)EditorGUILayout.ObjectField("Game Flow", gameFlow, typeof(GameFlowManager), true);
                rewards = (RewardManager)EditorGUILayout.ObjectField("Reward Manager", rewards, typeof(RewardManager), true);
                environment = (ChapterEnvironmentController)EditorGUILayout.ObjectField("Background Controller", environment, typeof(ChapterEnvironmentController), true);
                testEnvironment = (ChapterEnvironmentProfile)EditorGUILayout.ObjectField("Test Background", testEnvironment, typeof(ChapterEnvironmentProfile), false);
                testFleet = (PlayerFleetLoadout)EditorGUILayout.ObjectField("Test Fleet (선택)", testFleet, typeof(PlayerFleetLoadout), false);
                timeoutSeconds = Mathf.Max(1f, EditorGUILayout.FloatField("제한 시간 (초)", timeoutSeconds));
                randomSeed = EditorGUILayout.IntField("Random Seed", randomSeed);
                var serialized = new SerializedObject(this);
                EditorGUILayout.PropertyField(serialized.FindProperty("testLayouts"), new GUIContent("시험 편성 (순서대로)"), true);
                serialized.ApplyModifiedProperties();
                if (GUILayout.Button("편성 목록 시험 시작", GUILayout.Height(28f))) StartTests();
            }
            using (new EditorGUI.DisabledScope(!running))
                if (GUILayout.Button("시험 종료 · 일반 항해 복귀")) StopTests();
            EditorGUILayout.HelpBox(status, MessageType.None);
            foreach (TestResult result in results)
                EditorGUILayout.LabelField($"{result.Layout}: {result.Outcome} / {result.Seconds:F2}s / 본함 피해 {result.MainDamage:F0} / 첫 호위 손실 {(result.FirstLoss < 0 ? "없음" : result.FirstLoss.ToString("F2") + "s")}", EditorStyles.wordWrappedLabel);
            using (new EditorGUI.DisabledScope(results.Count == 0))
                if (GUILayout.Button("결과 CSV 복사")) EditorGUIUtility.systemCopyBuffer = ResultsCsv();
            EditorGUILayout.EndScrollView();
        }

        private void StartTests()
        {
            if (!EditorApplication.isPlaying || EditorApplication.isPaused || Time.timeScale <= 0f ||
                spawner == null || gameFlow == null || rewards == null || !spawner.isActiveAndEnabled ||
                !gameFlow.isActiveAndEnabled || testLayouts == null || testLayouts.Length == 0)
            { status = "재생 중 전투 화면에서 활성 Spawner·Game Flow·Reward Manager와 편성 목록을 지정하세요."; return; }
            foreach (StageEnemyLayout layout in testLayouts)
                if (layout == null || layout.EnemyCount == 0)
                { status = "빈 편성 항목을 수정하세요."; return; }
            if (testEnvironment != null && (environment == null || !environment.isActiveAndEnabled))
            { status = "Test Background를 적용할 활성 Background Controller를 연결하세요."; return; }
            if (testFleet != null && !testFleet.HasEscorts)
            { status = "Test Fleet에 아군 함선을 한 척 이상 편성하세요."; return; }
            if (!gameFlow.TryBeginContentTest())
            { status = "일반 획득 해역에서 시작하세요. 보스·현상금 전투 중에는 시작할 수 없습니다."; return; }
            queue = (StageEnemyLayout[])testLayouts.Clone();
            savedRandom = UnityEngine.Random.state;
            savedEnvironment = environment != null ? environment.CurrentProfile : null;
            rewardsWereEnabled = rewards.enabled;
            rewards.enabled = false;
            running = true;
            results.Clear();
            nextIndex = 0;
            Bus<BattleStartEvent>.OnEvent += HandleCombatStarted;
            Bus<StageBattleEndedEvent>.OnEvent += HandleBattleEnded;
            StartNext();
        }

        private void StartNext()
        {
            if (nextIndex >= queue.Length) { StopTests(); status = $"완료: {results.Count}개 편성. 일반 항해로 복귀했습니다."; return; }
            UnbindHealth();
            currentResult = new TestResult { Layout = queue[nextIndex].name, Seed = randomSeed };
            combatStarted = finishPending = false;
            firstLoss = -1;
            mainDamage = 0f;
            spawnTime = Time.timeAsDouble;
            UnityEngine.Random.InitState(randomSeed);
            if (!spawner.TrySpawnContentTest(queue[nextIndex++], testFleet, out BattleSpawnData battle))
            { StopTests(); status = "편성 생성 실패: Console의 스폰 참조 오류를 확인하세요."; return; }
            environment?.Apply(testEnvironment);
            mainHealth = battle.MainShip != null ? battle.MainShip.GetCompo<EntityHealth>() : null;
            if (mainHealth != null)
            {
                lastMainHealth = mainHealth.CurrentHealth;
                mainHealth.OnHealthChanged += HandleMainHealth;
            }
            var fleet = new StringBuilder();
            foreach (Ship ship in battle.EscortShips)
            {
                Ship observed = ship;
                UnityAction listener = () => { if (combatStarted && firstLoss < 0) firstLoss = Time.timeAsDouble - combatTime; };
                observed.OnDeathEvent.AddListener(listener);
                deathListeners.Add((observed, listener));
                fleet.Append(observed.EntityName).Append('@').Append(observed.myShipData.SpawnSlot).Append(';');
            }
            currentResult.Fleet = fleet.ToString();
            status = $"시험 {nextIndex}/{queue.Length}: {currentResult.Layout}";
        }

        private void HandleMainHealth(float health, float maxHealth)
        {
            if (combatStarted) mainDamage += Mathf.Max(0f, lastMainHealth - health);
            lastMainHealth = health;
        }

        private void HandleCombatStarted(BattleStartEvent evt)
        {
            if (!running) return;
            combatTime = Time.timeAsDouble;
            combatStarted = true;
        }

        private void HandleBattleEnded(StageBattleEndedEvent evt)
        {
            if (!running || finishPending) return;
            FinishCurrent(evt.IsClear ? "Clear" : "Defeat");
        }

        private void FinishCurrent(string outcome)
        {
            currentResult.Outcome = outcome;
            currentResult.Seconds = combatStarted ? Time.timeAsDouble - combatTime : 0;
            currentResult.FirstLoss = firstLoss;
            currentResult.MainDamage = mainDamage;
            currentResult.MainRemaining = mainHealth != null ? mainHealth.CurrentHealth : 0f;
            results.Add(currentResult);
            finishPending = true;
        }

        private void Tick()
        {
            if (!running) return;
            if (!EditorApplication.isPlaying || spawner == null || gameFlow == null || rewards == null ||
                !spawner.isActiveAndEnabled || !gameFlow.isActiveAndEnabled)
            { StopTests(); return; }
            if (EditorApplication.isPaused || Time.timeScale <= 0f) return;
            if (finishPending) StartNext();
            else if (Time.timeAsDouble - (combatStarted ? combatTime : spawnTime) >= timeoutSeconds)
            {
                FinishCurrent(combatStarted ? "Timeout" : "EntryTimeout");
                Bus<StageBattleEndedEvent>.Raise(new StageBattleEndedEvent(false));
            }
            Repaint();
        }

        private void UnbindHealth()
        {
            if (mainHealth != null) mainHealth.OnHealthChanged -= HandleMainHealth;
            mainHealth = null;
            foreach (var entry in deathListeners)
                if (entry.ship != null) entry.ship.OnDeathEvent.RemoveListener(entry.listener);
            deathListeners.Clear();
        }

        private void StopTests()
        {
            if (!running) return;
            running = false;
            Bus<BattleStartEvent>.OnEvent -= HandleCombatStarted;
            Bus<StageBattleEndedEvent>.OnEvent -= HandleBattleEnded;
            UnbindHealth();
            // Cancels defeat sequences before pooled participants are returned.
            if (EditorApplication.isPlaying) Bus<StageBattleEndedEvent>.Raise(new StageBattleEndedEvent(false));
            spawner?.ClearSpawnedBattleParticipants();
            environment?.Apply(savedEnvironment);
            if (rewards != null) rewards.enabled = rewardsWereEnabled;
            UnityEngine.Random.state = savedRandom;
            if (EditorApplication.isPlaying && gameFlow != null) gameFlow.EndContentTest();
            status = "시험을 종료했습니다. 일반 항해로 복귀합니다.";
        }

        private string ResultsCsv()
        {
            var csv = new StringBuilder("layout,outcome,seconds,main_damage,main_remaining,first_escort_loss,seed,fleet\n");
            foreach (TestResult result in results)
                csv.AppendLine(string.Join(",", Quote(result.Layout), result.Outcome,
                    result.Seconds.ToString("F3", CultureInfo.InvariantCulture),
                    result.MainDamage.ToString("F3", CultureInfo.InvariantCulture),
                    result.MainRemaining.ToString("F3", CultureInfo.InvariantCulture),
                    result.FirstLoss.ToString("F3", CultureInfo.InvariantCulture), result.Seed, Quote(result.Fleet)));
            return csv.ToString();
        }

        private static string Quote(string value) => "\"" + (value ?? "").Replace("\"", "\"\"") + "\"";

        private void LoadPilot()
        {
            const string root = "Assets/SB/Content/ProductionPilot/";
            catalog = AssetDatabase.LoadAssetAtPath<EscortShipCatalog>(root + "PilotEscortCatalog.asset");
            gacha = AssetDatabase.LoadAssetAtPath<EscortGachaTable>(root + "PilotGachaTable.asset");
            database = AssetDatabase.LoadAssetAtPath<ChapterDatabase>(root + "PilotChapterDatabase.asset");
            testEnvironment = AssetDatabase.LoadAssetAtPath<ChapterEnvironmentProfile>(root + "Environments/OpenSea.asset");
            testFleet = AssetDatabase.LoadAssetAtPath<PlayerFleetLoadout>(root + "PilotFleet_Common.asset");
            if (database == null || !database.TryGetChapter(1, out ChapterContainer chapter))
            { status = "ProductionPilot 예시 에셋이 없습니다."; return; }
            var layouts = new List<StageEnemyLayout>(chapter.Stages);
            if (chapter.BossLayout != null) layouts.Add(chapter.BossLayout);
            testLayouts = layouts.ToArray();
            Scene scene = SceneManager.GetActiveScene();
            if (scene.path == "Assets/SB/Animations/Scenes/SampleScene.unity")
            {
                if (spawner == null) spawner = GetUniqueSceneComponent<StageSpawnManager>(scene);
                if (gameFlow == null) gameFlow = GetUniqueSceneComponent<GameFlowManager>(scene);
                if (rewards == null) rewards = GetUniqueSceneComponent<RewardManager>(scene);
                if (environment == null) environment = GetUniqueSceneComponent<ChapterEnvironmentController>(scene);
            }
            if (spawner != null && gameFlow != null && rewards != null && environment != null)
            {
                status = $"파일럿 편성 {testLayouts.Length}개와 씬 연결을 불러왔습니다.";
                return;
            }
            status = "파일럿 편성과 데이터 로드 완료. 씬의 Spawner·Game Flow·Reward Manager·Background Controller를 연결하세요.";
        }

        private static T GetUniqueSceneComponent<T>(Scene scene) where T : Component
        {
            T match = null;
            foreach (GameObject root in scene.GetRootGameObjects())
            foreach (T component in root.GetComponentsInChildren<T>(true))
            {
                if (match != null) return null;
                match = component;
            }
            return match;
        }
    }
}

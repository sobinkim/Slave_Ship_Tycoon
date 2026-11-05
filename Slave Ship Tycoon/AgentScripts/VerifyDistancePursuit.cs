using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Threading.Tasks;
using SB.Core;
using SB.Core.EventBus;
using SB.Scripts;
using SB.Scripts.AttackCompo;
using SB.Scripts.Bounty;
using SB.Scripts.Currency;
using SB.Scripts.Projectiles;
using SB.Scripts.Upgrade;
using SB.Scripts.Visual;
using UnityEditor;
using UnityEngine;
using UnityEngine.Playables;
using UnityEngine.UIElements;
using SB.UI.Bounty;

// Run in an already-playing SampleScene. Only live objects are changed; no assets are saved.
public static class VerifyDistancePursuit
{
    private const BindingFlags Fields = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;

    public static async Task<object> Run()
    {
        if (!Application.isPlaying) throw new InvalidOperationException("Enter Play Mode before running distance-pursuit QA.");
        var qa = new Session();
        return await qa.Run();
    }

    private sealed class ShipSnapshot
    {
        public Ship Owner;
        public int Generation;
        public Vector3 LocalPosition;
        public Vector2Int Slot;
    }

    private struct FlightSample
    {
        public int Generation;
        public float Elapsed;
    }

    private sealed class Session
    {
        private readonly List<string> checks = new List<string>();
        private readonly List<string> errors = new List<string>();
        private readonly List<string> existingErrors = new List<string>();
        private readonly List<string> returns = new List<string>();
        private readonly List<ShipSnapshot> participants = new List<ShipSnapshot>();
        private readonly Dictionary<BaseProjectile, FlightSample> sampledFlights = new Dictionary<BaseProjectile, FlightSample>();
        private readonly double started = EditorApplication.timeSinceStartup;
        private BountyPursuitController controller;
        private BountyPursuitMotor motor;
        private BountyPursuitIntro intro;
        private BountyNightEnvironment environment;
        private ShipUpgradeManager upgrades;
        private CurrencyManager bank;
        private PlayableDirector director;
        private Camera camera;
        private Transform playerRoot;
        private Transform enemyRoot;
        private BattleSpawnData battle;
        private Ship supportPatient;
        private HealingProjectileAttackCompo supportFixtureWeapon;
        private float supportCooldownBeforeProbe;
        private int supportReadinessSamples;
        private Vector3 expectedPlayerOrigin;
        private Vector3 expectedEnemyOrigin;
        private Vector3 expectedCameraOrigin;
        private Quaternion expectedCameraRotation;
        private float expectedCameraSize;
        private bool trackReturn;
        private string returnFailure;
        private int completed;
        private int battleStarts;
        private float minimumGap = float.PositiveInfinity;
        private float maximumGap;
        private float maximumPlayerSpeed;
        private float firstOutSeconds;
        private float recoveredSeconds;
        private float outOfRangeSince = -1f;
        private int hostileLaunches;
        private int stableOutOfRangeSamples;
        private int committedFlightAdvances;
        private int alliedHealingLaunchesOutside;
        private VisualElement progressHud;
        private VisualElement progressFill;
        private VisualElement enemyMarker;
        private VisualElement playerMarker;
        private int progressSamples;
        private bool capturedWideGap;
        private string captureFolder;

        public async Task<object> Run()
        {
            captureFolder = Path.GetFullPath("Temp/PursuitDistanceQA");
            Directory.CreateDirectory(captureFolder);
            controller = UnityEngine.Object.FindFirstObjectByType<BountyPursuitController>();
            Require(controller != null && controller.Motor != null, "Pursuit controller and motor must be connected.");
            motor = controller.Motor;
            intro = Get<BountyPursuitIntro>(controller, "introduction");
            environment = Get<BountyNightEnvironment>(controller, "environment");
            upgrades = Get<ShipUpgradeManager>(motor, "upgradeManager");
            bank = UnityEngine.Object.FindFirstObjectByType<CurrencyManager>();
            director = Get<PlayableDirector>(intro, "director");
            camera = Get<Camera>(intro, "gameplayCamera");
            playerRoot = Get<Transform>(motor, "playerFleetRoot");
            enemyRoot = Get<Transform>(motor, "enemyFleetRoot");
            Require(bank != null && director != null && camera != null, "Currency, Timeline and camera references are required.");
            var screen = UnityEngine.Object.FindFirstObjectByType<BountyPursuitToolkitScreen>();
            var progressRoot = Get<UIDocument>(screen, "document").rootVisualElement;
            progressHud = progressRoot.Q("pursuitHud");
            progressFill = progressRoot.Q("escapeFill");
            enemyMarker = progressRoot.Q("enemyFleetMarker");
            playerMarker = progressRoot.Q("playerFleetMarker");
            Require(progressHud != null && progressFill != null && enemyMarker != null && playerMarker != null,
                "Both fleet markers must be connected in the existing pursuit document.");
            Require(controller.PursuitCount >= 2, "Both convoy definitions must be registered.");
            StageSpawnManager spawner = Get<StageSpawnManager>(controller, "spawner");
            PlayerFleetLoadout originalLoadout = spawner.PlayerFleetLoadout;
            Require(originalLoadout != null, "The spawner needs its existing runtime loadout.");
            PlayerFleetLoadout testLoadout = null;

            float previousScale = Time.timeScale;
            bool previousBackground = Application.runInBackground;
            var speedGrowth = upgrades.GetTargetUpdateData(MainShipUpgradeType.PursuitMaxSpeed);
            var accelerationGrowth = upgrades.GetTargetUpdateData(MainShipUpgradeType.PursuitAcceleration);
            Require(speedGrowth != null && accelerationGrowth != null, "Both movement upgrade rows must be registered.");
            int speedLevel = speedGrowth.level, accelerationLevel = accelerationGrowth.level;
            long speedCost = speedGrowth.CurrentCost, accelerationCost = accelerationGrowth.CurrentCost;
            float speedIncrease = speedGrowth.IncreaseValue, accelerationIncrease = accelerationGrowth.IncreaseValue;
            float originalMaximum = upgrades.MainShipUpgradeData.pursuitMaxSpeed;
            float originalAcceleration = upgrades.MainShipUpgradeData.pursuitAcceleration;
            var originalCurrencies = new Dictionary<CurrencyType, long>();
            foreach (CurrencyType type in Enum.GetValues(typeof(CurrencyType))) originalCurrencies[type] = bank.GetCurrency(type);
            Application.LogCallback logger = (message, trace, type) =>
            {
                if (type != LogType.Exception && type != LogType.Error) return;
                if (message.Contains("MerchantLedger needs an icon.")) existingErrors.Add(message);
                else errors.Add(message);
            };
            Action completedHandler = () => completed++;
            Action<BattleStartEvent> battleHandler = evt => { if (controller.IsActive) battleStarts++; };
            Action changedHandler = CaptureReturn;
            Application.logMessageReceived += logger;
            intro.Completed += completedHandler;
            Bus<BattleStartEvent>.OnEvent += battleHandler;
            controller.Changed += changedHandler;
            try
            {
                Time.timeScale = 1f;
                Application.runInBackground = true;
                if (controller.IsActive) controller.ReturnToFarming();
                await Wait(() => controller.CanEnter, 2f, "Farming did not permit pursuit entry.");
                Require(speedCost > 0 && accelerationCost > 0, "Movement upgrade costs must be positive.");
                // Use an isolated baseline even if the user has already bought enough speed to outrun a burst.
                // The original live values and prices above are restored in finally.
                upgrades.MainShipUpgradeData.pursuitMaxSpeed = 4.8f;
                upgrades.MainShipUpgradeData.pursuitAcceleration = 1.8f;
                speedGrowth.CurrentCost = 300;
                accelerationGrowth.CurrentCost = 200;
                Bus<UpgradeEvent>.Raise(new UpgradeEvent(upgrades.MainShipUpgradeData));
                testLoadout = UnityEngine.Object.Instantiate(originalLoadout);
                testLoadout.name = "Distance pursuit QA (temporary runtime clone)";
                string[] prefabs = { "HarpoonRaider", "IroncladDefender", "CrusherShip", "InterceptorShip",
                    "HarpoonRaider", "IroncladDefender", "HealingSupportShip", "SmokeSupportShip" };
                for (int slot = 0; slot < prefabs.Length; slot++)
                {
                    GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/SB/Prefabs/PlayerShips/" + prefabs[slot] + ".prefab");
                    Require(prefab != null && prefab.GetComponent<Ship>() != null, "Missing known QA ship prefab: " + prefabs[slot] + ".");
                    testLoadout.SetEscortAt(slot, prefab.GetComponent<Ship>());
                }
                SetField(spawner, "runtimePlayerFleetLoadout", testLoadout);

                Enter(0);
                int completeBefore = completed, startsBefore = battleStarts;
                await Wait(() => director.time >= .55d, 2f, "The entry Timeline did not advance.", SampleIntro);
                Time.timeScale = 0f;
                // Unity applies the new time scale on the next frame; snapshot after that frame settles.
                await Task.Delay(70);
                double pausedDirector = director.time;
                float pausedGap = motor.Gap;
                Vector3 pausedPlayer = playerRoot.position, pausedEnemy = enemyRoot.position;
                await Task.Delay(250);
                Require(Math.Abs(director.time - pausedDirector) < .001d && Mathf.Abs(motor.Gap - pausedGap) < .0001f,
                    "Paused entry advanced the Timeline or gap.");
                Require(Vector3.Distance(pausedPlayer, playerRoot.position) < .001f &&
                    Vector3.Distance(pausedEnemy, enemyRoot.position) < .001f && controller.ElapsedSeconds == 0f,
                    "Paused entry moved a fleet or advanced the escape clock.");
                Check(true, "Entry Timeline, fleet poses and escape clock freeze together.");
                Time.timeScale = 1f;
                await Wait(() => controller.State == PursuitState.Chasing, 8f, "Convoy 0 introduction never finished.", SampleIntro);
                Require(completed == completeBefore + 1 && battleStarts == startsBefore + 1,
                    "Introduction must emit one completion and one battle start.");
                Require(!intro.IsPlaying && motor.IsRunning && controller.ElapsedSeconds < .15f,
                    "Pursuit clock or combat began before the introduction completed.");
                Check(true, "Convoy 0 introduction completes once and starts its untouched escape clock.");
                Require(controller.Definition.EscapeSeconds == 60f, "The destination limit must remain fixed at 60 seconds.");
                await Wait(() => controller.ElapsedSeconds >= .35f, 1f, "Chase did not advance.", SampleChase);
                Require(motor.IsInAttackRange && Mathf.Abs(motor.Gap - motor.FollowDistance) < .025f,
                    "Ordinary cruising did not hold the minimum following distance in attack range.");
                Require(Mathf.Abs(motor.PlayerSpeed - motor.EnemySpeed) < .025f,
                    "Caught-up fleets did not cruise at the same speed.");
                CheckAllFlags(true);
                Check(true, "Caught-up fleets share cruising speed, preserve formation slots and can engage.");
                ScreenCapture.CaptureScreenshot(Path.Combine(captureFolder, "in-range.png"));

                Time.timeScale = 0f;
                await Task.Delay(70);
                pausedGap = motor.Gap;
                float pausedClock = controller.ElapsedSeconds, pausedPlayerSpeed = motor.PlayerSpeed, pausedEnemySpeed = motor.EnemySpeed;
                pausedDirector = director.time;
                pausedPlayer = playerRoot.position;
                pausedEnemy = enemyRoot.position;
                float pausedEnemyMarker = enemyMarker.style.left.value.value, pausedPlayerMarker = playerMarker.style.left.value.value;
                await Task.Delay(250);
                Require(motor.Gap == pausedGap && controller.ElapsedSeconds == pausedClock &&
                    motor.PlayerSpeed == pausedPlayerSpeed && motor.EnemySpeed == pausedEnemySpeed &&
                    Math.Abs(director.time - pausedDirector) < .001d &&
                    Vector3.Distance(pausedPlayer, playerRoot.position) < .001f &&
                    Vector3.Distance(pausedEnemy, enemyRoot.position) < .001f,
                    "Paused chase changed distance, movement, escape clock or Timeline time.");
                Require(enemyMarker.style.left.value.value == pausedEnemyMarker && playerMarker.style.left.value.value == pausedPlayerMarker,
                    "Paused chase moved a fleet progress marker.");
                Time.timeScale = 1f;
                Check(true, "Paused chase freezes the physical fleets, speed, gap and destination clock.");

                await Wait(() => !motor.IsInAttackRange, 9f, "The first real enemy burst never opened an out-of-range gap.", SampleChase);
                firstOutSeconds = controller.ElapsedSeconds;
                Require(motor.IsEnemyBursting && motor.EnemySpeed > controller.Definition.CruiseSpeed + .2f,
                    "Range loss was not caused by genuine enemy acceleration.");
                Require(enemyRoot.position.x > motor.EnemyCombatPosition.x + .25f,
                    "The gap display changed without physically moving the enemy fleet away.");
                CheckAllFlags(false);
                CheckOpponentSelectorsBlocked();
                int supportChecks = CheckAlliedSupport();
                Require(supportChecks > 0, "No authored same-team support selector was exercised.");
                Check(true, "A real acceleration burst opens the gap; both fleets lose opposing targets while allied support remains valid.");
                ScreenCapture.CaptureScreenshot(Path.Combine(captureFolder, "gap-open.png"));

                Time.timeScale = 0f;
                SetCurrency(CurrencyType.Gold, 500);
                float maximumBefore = upgrades.MainShipUpgradeData.pursuitMaxSpeed;
                float accelerationBefore = upgrades.MainShipUpgradeData.pursuitAcceleration;
                Require(upgrades.TryUpgrade(MainShipUpgradeType.PursuitMaxSpeed), "Max-speed upgrade purchase failed.");
                Require(upgrades.TryUpgrade(MainShipUpgradeType.PursuitAcceleration), "Acceleration upgrade purchase failed.");
                Require(bank.GetCurrency(CurrencyType.Gold) == 0 && speedGrowth.level == speedLevel + 1 &&
                    accelerationGrowth.level == accelerationLevel + 1, "Upgrade purchases did not consume exactly 300+200 gold or advance both levels.");
                Require(Mathf.Approximately(upgrades.MainShipUpgradeData.pursuitMaxSpeed, maximumBefore + speedIncrease) &&
                    Mathf.Approximately(upgrades.MainShipUpgradeData.pursuitAcceleration, accelerationBefore + accelerationIncrease),
                    "Purchased upgrade values were not applied to the live movement data.");
                float movementBefore = motor.PlayerSpeed, movementTimeBefore = Get<float>(motor, "elapsedSeconds");
                Time.timeScale = 1f;
                await Wait(() => motor.PlayerSpeed > maximumBefore + .02f, .8f,
                    "The running pursuit did not consume its upgraded maximum speed.", SampleChase);
                float observedAcceleration = (motor.PlayerSpeed - movementBefore) /
                    Mathf.Max(.0001f, Get<float>(motor, "elapsedSeconds") - movementTimeBefore);
                Require(observedAcceleration > accelerationBefore + accelerationIncrease * .35f &&
                    observedAcceleration <= upgrades.MainShipUpgradeData.pursuitAcceleration * 1.2f,
                    "The moving fleet did not consume the purchased live acceleration.");
                Check(true, "Existing upgrade purchases spend 500 gold, raise both levels and affect the already-running pursuit.");

                await Wait(() => motor.IsInAttackRange && motor.Gap <= motor.FollowDistance + .001f &&
                    Mathf.Abs(motor.PlayerSpeed - motor.EnemySpeed) < .025f,
                    7f, "The player did not physically catch up after the burst.", SampleChase);
                recoveredSeconds = controller.ElapsedSeconds;
                Require(hostileLaunches > 0 && stableOutOfRangeSamples >= 5,
                    "Actual projectile launches or a stable out-of-range firing window were not sampled.");
                Require(alliedHealingLaunchesOutside > 0,
                    "The damaged ally did not receive a real support capsule while opposing attacks were out of range.");
                CheckAllFlags(true);
                Require(Mathf.Abs(enemyRoot.position.x - motor.EnemyCombatPosition.x) < .05f &&
                    Mathf.Abs(motor.PlayerSpeed - motor.EnemySpeed) < .025f,
                    "Recovered cruising did not restore its physical minimum gap and matched speed.");
                Check(true, "Player acceleration closes the real gap, restores attacks and never overtakes the enemy.");
                ScreenCapture.CaptureScreenshot(Path.Combine(captureFolder, "caught-up.png"));
                await Task.Delay(100);

                SetAutoProperty(controller, "ElapsedSeconds", controller.Definition.EscapeSeconds - .02f);
                await Wait(() => controller.State == PursuitState.Result, 1f, "Destination timeout did not end the pursuit.", KeepAlive);
                Require(controller.Result == PursuitResult.Escaped && !motor.IsRunning,
                    "The fixed destination timeout produced the wrong result or left movement running.");
                CheckResultPose();
                await Task.Delay(600);
                SampleProgress();
                Require(Mathf.Abs(enemyMarker.style.left.value.value - 100f) < .001f &&
                    Mathf.Abs(progressFill.style.width.value.value - 100f) < .001f,
                    "The enemy marker and bar did not reach the destination together at timeout.");
                Require(Get<float>(environment, "currentFlowSpeed") < .01f &&
                    Get<float>(environment, "currentEnemyFlowSpeed") < .01f,
                    "Actual sea and fleet presentation speeds did not ease to rest at the result.");
                CheckResultPose();
                await Wait(() => !controller.IsActive, 2.5f, "Timeout result did not automatically return to farming.");
                CheckReturn();
                Check(true, "The real 60-second timeout holds its result pose, brakes the sea and cleans up before farming resumes.");

                await Wait(() => controller.CanEnter, 1f, "Convoy 1 could not be entered after timeout cleanup.");
                Enter(1);
                completeBefore = completed;
                startsBefore = battleStarts;
                await Wait(() => controller.State == PursuitState.Chasing, 8f, "Convoy 1 introduction never finished.", SampleIntro);
                Require(completed == completeBefore + 1 && battleStarts == startsBefore + 1 && controller.ElapsedSeconds < .15f,
                    "Convoy 1 intro duplicated completion, battle start or escape-clock time.");
                Require(battle.EnemySpawnData.Enemies.Count == 5, "The second convoy should retain its authored five-ship roster.");
                Check(true, "The five-ship convoy also enters through the Timeline exactly once.");
                long diamondsBefore = bank.GetCurrency(CurrencyType.Diamond);
                Enemy pirate = Get<Enemy>(controller, "target");
                Require(pirate != null && !pirate.IsDead, "The main pirate was not alive for the success check.");
                pirate.GetCompo<EntityHealth>().ApplyDamage(1000000000f, pirate.transform.position);
                await Wait(() => controller.State == PursuitState.Result, 1f, "Destroying the main pirate did not end pursuit.");
                Require(controller.Result == PursuitResult.Success &&
                    bank.GetCurrency(CurrencyType.Diamond) - diamondsBefore == controller.Definition.DiamondReward,
                    "Main-pirate death failed to award exactly one success reward.");
                CheckResultPose();
                await Task.Delay(150);
                Require(bank.GetCurrency(CurrencyType.Diamond) - diamondsBefore == controller.Definition.DiamondReward,
                    "The success reward was paid more than once.");
                Check(true, "Actual main-pirate damage produces success, pays once and preserves the result pose and camera.");

                completeBefore = completed;
                startsBefore = battleStarts;
                controller.Retry();
                Require(controller.State == PursuitState.Entering && intro.IsPlaying && !motor.IsRunning,
                    "Retry did not cleanly restart the introduction.");
                TrackAttempt();
                await Wait(() => director.time >= 3.9d, 5f, "Retry introduction did not reach its camera move.", SampleIntro);
                Time.timeScale = 0f;
                controller.Retreat();
                Require(completed == completeBefore && battleStarts == startsBefore,
                    "Retreating during entry incorrectly emitted completion or started combat.");
                CheckReturn();
                Check(true, "Retry remains independent; retreat during the camera move restores roots, camera and all range/presentation state.");
                Require(errors.Count == 0, "New runtime errors: " + string.Join(" | ", errors));
                return new
                {
                    passed = true,
                    checks,
                    completedIntroductions = completed,
                    startedBattles = battleStarts,
                    minimumGap,
                    maximumGap,
                    firstOutSeconds,
                    recoveredSeconds,
                    maximumPlayerSpeed,
                    observedAcceleration,
                    supportSelectorsChecked = supportChecks,
                    hostileLaunchesObserved = hostileLaunches,
                    stableOutOfRangeSamples,
                    committedFlightAdvances,
                    alliedHealingLaunchesOutside,
                    supportCooldownBeforeProbe,
                    supportReadinessSamples,
                    progressSamples,
                    capturedWideGap,
                    upgradeGoldSpent = 500,
                    returns,
                    existingErrors,
                    wallSeconds = EditorApplication.timeSinceStartup - started
                };
            }
            finally
            {
                Time.timeScale = 0f;
                trackReturn = false;
                if (controller != null && controller.IsActive) controller.ReturnToFarming();
                SetField(spawner, "runtimePlayerFleetLoadout", originalLoadout);
                if (testLoadout != null) UnityEngine.Object.Destroy(testLoadout);
                if (intro != null) intro.Completed -= completedHandler;
                Bus<BattleStartEvent>.OnEvent -= battleHandler;
                if (controller != null) controller.Changed -= changedHandler;
                Application.logMessageReceived -= logger;
                upgrades.MainShipUpgradeData.pursuitMaxSpeed = originalMaximum;
                upgrades.MainShipUpgradeData.pursuitAcceleration = originalAcceleration;
                speedGrowth.level = speedLevel;
                speedGrowth.CurrentCost = speedCost;
                speedGrowth.IncreaseValue = speedIncrease;
                accelerationGrowth.level = accelerationLevel;
                accelerationGrowth.CurrentCost = accelerationCost;
                accelerationGrowth.IncreaseValue = accelerationIncrease;
                foreach (var pair in originalCurrencies) SetCurrency(pair.Key, pair.Value);
                Bus<UpgradeEvent>.Raise(new UpgradeEvent(upgrades.MainShipUpgradeData));
                Application.runInBackground = previousBackground;
                Time.timeScale = previousScale;
            }
        }

        private void Enter(int convoy)
        {
            Require(controller.Enter(convoy), "Unable to enter convoy " + convoy + ".");
            Require(controller.State == PursuitState.Entering && intro.IsPlaying && !motor.IsRunning,
                "Convoy entry bypassed the Timeline or started physical pursuit early.");
            TrackAttempt();
        }

        private void TrackAttempt()
        {
            battle = Get<BattleSpawnData>(controller, "currentBattle");
            expectedPlayerOrigin = motor.PlayerOrigin;
            expectedEnemyOrigin = Get<Vector3>(motor, "enemyOrigin");
            expectedCameraOrigin = Get<Vector3>(intro, "cameraPosition");
            expectedCameraRotation = Get<Quaternion>(intro, "cameraRotation");
            expectedCameraSize = camera.orthographicSize;
            returnFailure = null;
            participants.Clear();
            supportPatient = null;
            supportFixtureWeapon = null;
            Add(battle.MainShip);
            foreach (Ship ship in battle.EscortShips) Add(ship);
            foreach (Enemy enemy in battle.EnemySpawnData.Enemies) Add(enemy);
            trackReturn = true;
            outOfRangeSince = -1f;
            sampledFlights.Clear();
        }

        private void Add(Ship ship)
        {
            if (ship != null) participants.Add(new ShipSnapshot { Owner = ship, Generation = ship.SpawnGeneration,
                LocalPosition = ship.transform.localPosition, Slot = ship.myShipData.SpawnSlot });
        }

        private void SampleIntro()
        {
            if (controller.State == PursuitState.Chasing) return;
            Require(controller.State == PursuitState.Entering && intro.IsPlaying && !motor.IsRunning && controller.ElapsedSeconds == 0f,
                "Entry ended early or advanced the escape clock.");
            foreach (ShipSnapshot item in participants)
            {
                Ship ship = item.Owner;
                Require(!ship.CanEngageOpponents, "Opposing attacks were enabled before the entry completed.");
                Base_ShipAttackCompo attack = ship.GetCompo<Base_ShipAttackCompo>();
                if (attack != null) Require(!Get<bool>(attack, "_isBattleRunning"), "Combat was running while the Timeline was still playing.");
            }
            KeepAlive();
        }

        private void SampleChase()
        {
            Require(controller.State == PursuitState.Chasing && motor.IsRunning, "Natural combat ended before distance sampling completed.");
            minimumGap = Mathf.Min(minimumGap, motor.Gap);
            maximumGap = Mathf.Max(maximumGap, motor.Gap);
            maximumPlayerSpeed = Mathf.Max(maximumPlayerSpeed, motor.PlayerSpeed);
            Require(motor.Gap >= motor.FollowDistance - .001f, "The player overtook its minimum follow distance.");
            Require(motor.PlayerSpeed <= upgrades.MainShipUpgradeData.pursuitMaxSpeed + .001f,
                "Player speed exceeded its own live maximum-speed stat.");
            Require(Vector3.Distance(CleanCameraPosition(), expectedCameraOrigin) < .025f &&
                Quaternion.Angle(camera.transform.rotation, expectedCameraRotation) < .01f &&
                Mathf.Abs(camera.orthographicSize - expectedCameraSize) < .001f,
                "Physical pursuit changed the restored camera framing beyond existing impact shake.");
            foreach (ShipSnapshot item in participants)
                if (item.Owner != null && item.Owner.SpawnGeneration == item.Generation && !item.Owner.IsDead)
                    Require(item.Owner.myShipData.SpawnSlot == item.Slot &&
                        Vector3.Distance(item.Owner.transform.localPosition, item.LocalPosition) < .001f,
                        "Pursuit movement changed an authored logical slot or ship-local placement.");
            SampleActualFlights();
            SampleProgress();
            KeepAlive();
        }

        private void SampleProgress()
        {
            float enemy = enemyMarker.style.left.value.value;
            float player = playerMarker.style.left.value.value;
            Require(enemy >= 0f && enemy <= 100f && player >= 0f && player <= enemy,
                "Fleet progress markers left the course or the player overtook the enemy.");
            Require(Mathf.Abs(progressFill.style.width.value.value - enemy) < .001f,
                "The bar fill did not align with the enemy marker.");
            float course = controller.Definition.CruiseSpeed * controller.Definition.EscapeSeconds + controller.Definition.InitialGap;
            float representedGap = (enemy - player) * .01f * course;
            if (player > .001f)
                Require(Mathf.Abs(representedGap - motor.Gap) < Mathf.Max(.08f, Mathf.Abs(motor.EnemySpeed - motor.PlayerSpeed) * Time.deltaTime * 2f),
                    "The progress markers did not represent the live pursuit gap.");
            Require(enemyMarker.worldBound.yMax < playerMarker.worldBound.yMin,
                "Enemy and player progress labels overlapped vertically.");
            foreach (var marker in new[] { enemyMarker, playerMarker })
                foreach (var label in marker.Query<Label>().ToList())
                    Require(label.worldBound.xMin >= progressHud.worldBound.xMin - 1f &&
                        label.worldBound.xMax <= progressHud.worldBound.xMax + 1f,
                        "A fleet progress label was clipped by an endpoint.");
            progressSamples++;
            if (!capturedWideGap && motor.Gap > 6.05f && motor.IsEnemyBursting)
            {
                ScreenCapture.CaptureScreenshot(Path.Combine(captureFolder, "gap-wide.png"));
                capturedWideGap = true;
            }
        }

        private void SampleActualFlights()
        {
            if (motor.IsInAttackRange) outOfRangeSince = -1f;
            else if (outOfRangeSince < 0f) outOfRangeSince = Time.time;
            bool stableOutside = !motor.IsInAttackRange && Time.time - outOfRangeSince > .08f;
            if (stableOutside) stableOutOfRangeSamples++;
            foreach (BaseProjectile projectile in UnityEngine.Object.FindObjectsByType<BaseProjectile>(FindObjectsSortMode.None))
            {
                if (!Get<bool>(projectile, "isFlying") || Get<bool>(projectile, "isImpactHolding")) continue;
                float elapsed = Get<float>(projectile, "flightElapsed");
                bool known = sampledFlights.TryGetValue(projectile, out FlightSample previous) &&
                    previous.Generation == projectile.FlightGeneration;
                bool healing = projectile is HealingProjectile;
                if (!known)
                {
                    if (healing)
                    {
                        if (stableOutside) alliedHealingLaunchesOutside++;
                    }
                    else
                    {
                        hostileLaunches++;
                        // BaseProjectile carries no source owner; all authored non-healing BaseProjectile
                        // subclasses are opposing attacks. Interception uses a separate component type.
                        float launchedAt = Time.time - elapsed;
                        Require(!stableOutside || launchedAt < outOfRangeSince + .04f,
                            "A new opposing-team projectile was physically launched after range closed: " + projectile.name + ".");
                    }
                }
                if (stableOutside && known && !healing && elapsed > previous.Elapsed + .0001f)
                    committedFlightAdvances++;
                sampledFlights[projectile] = new FlightSample { Generation = projectile.FlightGeneration, Elapsed = elapsed };
            }
        }

        private void KeepAlive()
        {
            if (controller.State != PursuitState.Chasing && controller.State != PursuitState.Entering) return;
            foreach (ShipSnapshot item in participants)
                if (item.Owner != null && item.Owner.SpawnGeneration == item.Generation &&
                    item.Owner.isActiveAndEnabled && !item.Owner.IsDead)
                    item.Owner.GetCompo<EntityHealth>()?.ResetHealth(item.Owner == supportPatient ? .7f : 1f);
            if (supportFixtureWeapon != null && motor.IsRunning && !motor.IsInAttackRange && alliedHealingLaunchesOutside == 0)
            {
                // The authored support cooldown is longer than this brief range-loss window. Make only
                // the fixture healer ready until its first capsule; normal targeting, animation and Fire
                // still run unchanged. An earlier attack-end event may reset cooldown, so keep it ready.
                SetField(supportFixtureWeapon, "currentCooldown", 0f);
                supportReadinessSamples++;
            }
        }

        private void CheckAllFlags(bool expected)
        {
            foreach (ShipSnapshot item in participants)
                if (item.Owner != null && item.Owner.isActiveAndEnabled && !item.Owner.IsDead)
                    Require(item.Owner.CanEngageOpponents == expected, "Cross-fleet attack flag mismatch on " + item.Owner.name + ".");
        }

        private void CheckOpponentSelectorsBlocked()
        {
            foreach (ShipSnapshot owner in participants)
            {
                TargetSelector selector = owner.Owner.GetCompo<TargetSelector>();
                if (selector == null || selector.Team != TargetTeam.Opponent) continue;
                foreach (ShipSnapshot target in participants)
                    if ((owner.Owner.myShipData.ShipType == ShipType.Enemy) != (target.Owner.myShipData.ShipType == ShipType.Enemy))
                        Require(!selector.IsValidTarget(target.Owner), "An existing opponent selector still accepted an out-of-range target.");
            }
        }

        private int CheckAlliedSupport()
        {
            int tested = 0;
            foreach (ShipSnapshot owner in participants)
            {
                TargetSelector selector = owner.Owner.GetCompo<TargetSelector>();
                var interceptor = owner.Owner.GetCompo<InterceptorAttackCompo>();
                if (interceptor != null) Require(interceptor.isActiveAndEnabled && Get<bool>(interceptor, "_isBattleRunning"),
                    "Distance gating suspended an existing defensive interceptor.");
                if (selector == null || selector.Team != TargetTeam.SameTeam) continue;
                bool found = false;
                foreach (ShipSnapshot target in participants)
                {
                    if (target.Owner == owner.Owner ||
                        (target.Owner.myShipData.ShipType == ShipType.Enemy) != (owner.Owner.myShipData.ShipType == ShipType.Enemy)) continue;
                    EntityHealth health = target.Owner.GetCompo<EntityHealth>();
                    if (health == null) continue;
                    health.ResetHealth(.5f);
                    bool accepted = selector.IsValidTarget(target.Owner) && selector.GetTarget() != null;
                    if (accepted)
                    {
                        if (supportPatient == null) supportPatient = target.Owner;
                        var healing = owner.Owner.GetCompo<HealingProjectileAttackCompo>();
                        if (healing != null && supportFixtureWeapon == null)
                        {
                            supportFixtureWeapon = healing;
                            supportCooldownBeforeProbe = Get<float>(healing, "currentCooldown");
                        }
                        found = true;
                        break;
                    }
                    health.ResetHealth();
                }
                Require(found, "An authored allied support selector lost every valid same-team target outside opponent range.");
                tested++;
            }
            return tested;
        }

        private void CheckResultPose()
        {
            Require(!motor.IsRunning && !intro.IsPlaying, "Result left pursuit movement or the introduction running.");
            Require(Vector3.Distance(playerRoot.position, motor.PlayerOrigin) < .001f &&
                Vector3.Distance(enemyRoot.position, motor.EnemyCombatPosition + Vector3.right * (motor.Gap - motor.FollowDistance)) < .001f,
                "Battle-end subscribers snapped a fleet away from its final real pursuit pose.");
            Require(Vector3.Distance(CleanCameraPosition(), expectedCameraOrigin) < .025f &&
                Mathf.Abs(camera.orthographicSize - expectedCameraSize) < .001f,
                "Result changed the restored camera pose or zoom.");
            CheckAllFlags(false);
        }

        private void CaptureReturn()
        {
            if (!trackReturn || controller.IsActive) return;
            trackReturn = false;
            try
            {
                Require(Vector3.Distance(playerRoot.position, expectedPlayerOrigin) < .001f &&
                    Vector3.Distance(enemyRoot.position, expectedEnemyOrigin) < .001f,
                    "Returning to farming did not synchronously restore the captured fleet roots.");
                Require(Vector3.Distance(CleanCameraPosition(), expectedCameraOrigin) < .025f &&
                    Quaternion.Angle(camera.transform.rotation, expectedCameraRotation) < .01f &&
                    Mathf.Abs(camera.orthographicSize - expectedCameraSize) < .001f,
                    "Entry cancellation or return leaked the camera pose before farming resumed.");
                Require(!intro.IsPlaying && !motor.IsRunning && !environment.IsActive &&
                    !Get<bool>(environment, "hasTravelSpeeds"),
                    "Return leaked an introduction, motor, environment or external speed override.");
                Require(director.state != PlayState.Playing && !Get<bool>(intro, "hasPoseSnapshot") &&
                    Get<Transform>(intro, "playerOffsetProxy").localPosition.sqrMagnitude < .000001f &&
                    Get<Transform>(intro, "enemyOffsetProxy").localPosition.sqrMagnitude < .000001f &&
                    Get<Transform>(intro, "cameraOffsetProxy").localPosition.sqrMagnitude < .000001f,
                    "Return leaked a playing Timeline, captured pose or offset proxy.");
                foreach (ShipSnapshot item in participants)
                {
                    Ship ship = item.Owner;
                    if (ship == null || ship.SpawnGeneration != item.Generation) continue;
                    Require(ship.CanEngageOpponents, "Pooled or returned ship retained the pursuit attack gate.");
                    foreach (ShipBuoyancy buoyancy in ship.GetComponentsInChildren<ShipBuoyancy>(true))
                        Require(!Get<bool>(buoyancy, "hasSailingSpeedOverride") && Mathf.Abs(Get<float>(buoyancy, "sailingOffsetX")) < .001f,
                            "Returned ship retained pursuit speed or fake formation offset.");
                    var anchors = ship.GetCompo<ShipProjectileAnchorCompo>();
                    if (anchors != null) Require(!Get<bool>(anchors, "trackSailingPresentation"), "Returned ship retained pursuit projectile tracking.");
                }
                returns.Add("Camera, fleet roots, range gates and sailing state restored synchronously before farming resumed.");
            }
            catch (Exception failure) { returnFailure = failure.Message; }
        }

        private void CheckReturn()
        {
            Require(!controller.IsActive && !trackReturn && returnFailure == null,
                returnFailure ?? "Return did not emit an inactive cleanup snapshot.");
        }

        private Vector3 CleanCameraPosition()
        {
            var shake = camera.GetComponent<CameraImpactShake>();
            Vector3 localOffset = shake != null ? Get<Vector3>(shake, "lastLocalOffset") : Vector3.zero;
            return camera.transform.position - (camera.transform.parent != null
                ? camera.transform.parent.TransformVector(localOffset) : localOffset);
        }

        private async Task Wait(Func<bool> predicate, float seconds, string message, Action sample = null)
        {
            double deadline = EditorApplication.timeSinceStartup + seconds;
            while (!predicate())
            {
                Require(EditorApplication.timeSinceStartup - started < 43d, "Runtime QA exceeded its 43-second wall-time budget.");
                Require(EditorApplication.timeSinceStartup < deadline, message);
                sample?.Invoke();
                await Task.Delay(20);
            }
            if (controller.State == PursuitState.Chasing && sample != null) SampleChase();
        }

        private void SetCurrency(CurrencyType type, long amount)
        {
            long current = bank.GetCurrency(type);
            if (current < amount) bank.AddCurrency(type, amount - current);
            else if (current > amount) Require(bank.TrySpendCurrency(type, current - amount), "Unable to restore runtime currency.");
        }

        private void Check(bool condition, string message)
        {
            Require(condition, message);
            checks.Add(message);
        }
    }

    private static T Get<T>(object owner, string name)
    {
        for (Type type = owner.GetType(); type != null; type = type.BaseType)
        {
            FieldInfo field = type.GetField(name, Fields | BindingFlags.DeclaredOnly);
            if (field != null) return (T)field.GetValue(owner);
        }
        throw new MissingFieldException(owner.GetType().FullName, name);
    }

    private static void SetAutoProperty(object owner, string property, object value)
    {
        FieldInfo field = owner.GetType().GetField("<" + property + ">k__BackingField", Fields);
        if (field == null) throw new MissingFieldException(owner.GetType().FullName, property);
        field.SetValue(owner, value);
    }

    private static void SetField(object owner, string name, object value)
    {
        for (Type type = owner.GetType(); type != null; type = type.BaseType)
        {
            FieldInfo field = type.GetField(name, Fields | BindingFlags.DeclaredOnly);
            if (field == null) continue;
            field.SetValue(owner, value);
            return;
        }
        throw new MissingFieldException(owner.GetType().FullName, name);
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException("Distance-pursuit QA failed: " + message);
    }
}

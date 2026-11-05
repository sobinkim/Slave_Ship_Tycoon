using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Threading.Tasks;
using SB.Core;
using SB.Core.EventBus;
using SB.Scripts;
using SB.Scripts.Bounty;
using SB.Scripts.Currency;
using SB.Scripts.Upgrade;
using SB.Scripts.Visual;
using UnityEditor;
using UnityEngine;

public static class VerifyPursuitSailingSpeeds
{
    private const BindingFlags Fields = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

    public static async Task<object> Run()
    {
        Require(Application.isPlaying, "Enter Play Mode before running sailing-speed QA.");
        return await new Probe().Run();
    }

    private sealed class Wake
    {
        public Ship Owner;
        public int Generation;
        public ShipWakeEffect Effect;
        public SpriteRenderer Renderer;
    }

    private sealed class Frame
    {
        public float Clock, Sea, PlayerFoam, EnemyFoam, PlayerRipple, EnemyRipple;
        public float PlayerSpeed, EnemySpeed, IslandSpeed;
    }

    private sealed class Probe
    {
        private readonly double started = EditorApplication.timeSinceStartup;
        private readonly List<Ship> ships = new List<Ship>();
        private readonly List<Wake> wakes = new List<Wake>();
        private readonly List<string> checks = new List<string>();
        private readonly List<string> errors = new List<string>();
        private readonly List<string> existingErrors = new List<string>();
        private readonly MaterialPropertyBlock block = new MaterialPropertyBlock();
        private BountyPursuitController controller;
        private BountyPursuitMotor motor;
        private BountyNightEnvironment environment;
        private BountyPursuitIntro intro;
        private ShipUpgradeManager upgrades;
        private CurrencyManager bank;
        private Camera camera;
        private SpriteRenderer sea;
        private ParallaxLayer island;
        private Wake playerWake, enemyWake;
        private Frame previous;
        private float referenceSpeed;
        private float maximumPhaseStep;
        private int continuitySamples;

        public async Task<object> Run()
        {
            controller = UnityEngine.Object.FindFirstObjectByType<BountyPursuitController>();
            Require(controller != null && controller.Motor != null, "Pursuit controller and motor must be connected.");
            motor = controller.Motor;
            environment = Get<BountyNightEnvironment>(controller, "environment");
            intro = Get<BountyPursuitIntro>(controller, "introduction");
            upgrades = Get<ShipUpgradeManager>(motor, "upgradeManager");
            bank = UnityEngine.Object.FindFirstObjectByType<CurrencyManager>();
            camera = Get<Camera>(intro, "gameplayCamera");
            Require(bank != null && camera != null, "Currency and gameplay camera references are required.");
            float originalMaximum = upgrades.MainShipUpgradeData.pursuitMaxSpeed;
            float originalAcceleration = upgrades.MainShipUpgradeData.pursuitAcceleration;
            float originalScale = Time.timeScale;
            bool originalBackground = Application.runInBackground;
            var currencies = new Dictionary<CurrencyType, long>();
            foreach (CurrencyType type in Enum.GetValues(typeof(CurrencyType))) currencies[type] = bank.GetCurrency(type);
            string folder = Path.GetFullPath("Artifacts/SailingSpeedSync");
            Directory.CreateDirectory(folder);
            string runId = DateTime.Now.ToString("yyyyMMdd-HHmmss-fff");
            string screenshotPath = Path.Combine(folder, "pursuit-burst-" + runId + ".png");
            string reportPath = Path.Combine(folder, "pursuit-speed-report-" + runId + ".json");
            Application.LogCallback logger = (message, trace, type) =>
            {
                if (type != LogType.Exception && type != LogType.Error) return;
                if (message.Contains("MerchantLedger needs an icon.")) existingErrors.Add(message);
                else errors.Add(message);
            };
            Application.logMessageReceived += logger;
            try
            {
                Time.timeScale = 1f;
                Application.runInBackground = true;
                if (controller.IsActive) controller.ReturnToFarming();
                await Wait(() => controller.CanEnter, 2f, "Pursuit was unavailable from the current farming state.");
                GameObject farming = Get<GameObject>(environment, "farmingBackground");
                GameObject night = Get<GameObject>(environment, "pursuitBackground");
                bool farmingWasActive = farming.activeSelf;
                upgrades.MainShipUpgradeData.pursuitMaxSpeed = 4.8f;
                upgrades.MainShipUpgradeData.pursuitAcceleration = 1.8f;
                Bus<UpgradeEvent>.Raise(new UpgradeEvent(upgrades.MainShipUpgradeData));
                Require(controller.Enter(0), "Convoy 0 could not be entered.");
                CollectParticipants();
                Require(controller.State == PursuitState.Entering && intro.IsPlaying && !motor.IsRunning,
                    "Pursuit entry did not use the existing introduction.");
                await Wait(() => controller.State == PursuitState.Chasing, 7f, "Introduction did not complete.", KeepAlive);
                Require(controller.Definition.EscapeSeconds == 60f, "The authored destination limit must remain 60 seconds.");
                referenceSpeed = Get<float>(environment, "seaFlowSpeed");
                SpriteRenderer[] seas = Get<SpriteRenderer[]>(environment, "seaRenderers");
                foreach (SpriteRenderer renderer in seas) if (renderer != null) { sea = renderer; break; }
                foreach (ParallaxLayer layer in Get<ParallaxLayer[]>(environment, "pursuitLayers"))
                    if (layer != null && !Get<bool>(layer, "dontCare") && layer.CruiseScrollSpeed > 0f &&
                        layer.name.IndexOf("island", StringComparison.OrdinalIgnoreCase) >= 0) { island = layer; break; }
                Require(sea != null && island != null && playerWake != null && enemyWake != null,
                    "Sea renderer, island layer and both team wakes must be explicitly present.");
                Check("Real convoy entry completed with both team water effects registered.");

                await Wait(() => Clock >= 1.2f, 2f, "Stable cruise was not reached.", Tick);
                object cruise = await Measure("cruise", .4f);
                Check("Cruise sea distance, island speed and both wake clocks match their actual sailing speeds.");
                await Wait(() => Clock >= 6.9f && motor.IsEnemyBursting &&
                    Mathf.Abs(motor.EnemySpeed - controller.Definition.BurstSpeed) < .02f &&
                    Mathf.Abs(motor.PlayerSpeed - 4.8f) < .02f,
                    8f, "The first real enemy acceleration plateau was not reached.", Tick);
                object burst = await Measure("burst", .4f);
                Require(motor.IsEnemyBursting && motor.EnemySpeed > motor.PlayerSpeed + 1f,
                    "Burst measurements did not cover distinct physical fleet speeds.");
                Check("Enemy burst accelerates its own foam; sea and island follow the player's distinct catch-up speed.");
                Require(continuitySamples > 30, "Acceleration did not receive enough phase-continuity samples.");
                Check("Changing speeds preserves accumulated sea and wake phases without jumps or resets.");

                Time.timeScale = 0f;
                await Task.Delay(70);
                Frame paused = Read();
                Vector3 cameraPosition = CleanCameraPosition();
                Transform playerRoot = Get<Transform>(motor, "playerFleetRoot");
                Transform enemyRoot = Get<Transform>(motor, "enemyFleetRoot");
                Vector3 playerPosition = playerRoot.position, enemyPosition = enemyRoot.position;
                Transform[] islandTiles = Get<Transform[]>(island, "sprites");
                var islandPositions = new Vector3[islandTiles.Length];
                for (int i = 0; i < islandTiles.Length; i++) islandPositions[i] = islandTiles[i].position;
                Vector3 cameraOffset = Get<Transform>(intro, "cameraOffsetProxy").localPosition;
                Vector3 playerOffset = Get<Transform>(intro, "playerOffsetProxy").localPosition;
                Vector3 enemyOffset = Get<Transform>(intro, "enemyOffsetProxy").localPosition;
                await Task.Delay(200);
                Frame pausedAgain = Read();
                RequireUnchanged(paused, pausedAgain, "Paused gameplay");
                Require(Vector3.Distance(CleanCameraPosition(), cameraPosition) < .001f &&
                    Vector3.Distance(playerRoot.position, playerPosition) < .001f &&
                    Vector3.Distance(enemyRoot.position, enemyPosition) < .001f,
                    "Pause changed the camera base pose or physical fleet roots.");
                for (int i = 0; i < islandTiles.Length; i++)
                    Require(Vector3.Distance(islandTiles[i].position, islandPositions[i]) < .001f, "Pause moved an island tile.");
                Require(Get<Transform>(intro, "cameraOffsetProxy").localPosition == cameraOffset &&
                    Get<Transform>(intro, "playerOffsetProxy").localPosition == playerOffset &&
                    Get<Transform>(intro, "enemyOffsetProxy").localPosition == enemyOffset,
                    "Pause changed an introduction offset proxy.");
                ScreenCapture.CaptureScreenshot(screenshotPath);
                await Wait(() => File.Exists(screenshotPath) && new FileInfo(screenshotPath).Length > 0,
                    2f, "Native Game View screenshot was not written.");
                Check("Paused sea, wake phases, fleet/island positions and camera base pose stay frozen; existing impact shake is excluded.");

                SetClock(controller.Definition.EscapeSeconds - .02f);
                Time.timeScale = 1f;
                await Wait(() => controller.State == PursuitState.Result, 1.5f, "The real destination timeout did not produce its result.", KeepAlive);
                Require(controller.Result == PursuitResult.Escaped && !motor.IsRunning, "Destination timeout left pursuit movement running.");
                await Task.Delay(700);
                Require(controller.State == PursuitState.Result, "Result returned before the stop-speed sample.");
                Require(Get<float>(environment, "currentFlowSpeed") < .001f &&
                    Get<float>(environment, "currentEnemyFlowSpeed") < .001f && island.CurrentScrollSpeed < .001f,
                    "Result did not stop the sea, enemy presentation speed and island movement.");
                Frame stopped = Read();
                foreach (Ship ship in ships)
                    if (ship != null && ship.isActiveAndEnabled && !ship.IsDead)
                        Require(ship.HasSailingSpeedOverride && ship.SailingSpeed < .001f,
                            "A result ship retained nonzero actual sailing speed.");
                await Task.Delay(140);
                RequireUnchanged(stopped, Read(), "Stopped result");
                foreach (Wake wake in wakes)
                    if (wake.Owner != null && wake.Owner.SpawnGeneration == wake.Generation && !wake.Owner.IsDead)
                        Require(Get<float>(wake.Effect, "visibility") < .01f, "A zero-speed result wake did not fade out.");
                Check("Result braking reaches zero sea/island/ship speed, freezes wake phases and fades water effects within its result window.");
                controller.Retreat();
                Require(!controller.IsActive && !environment.IsActive && !night.activeSelf && farming.activeSelf == farmingWasActive,
                    "Retreat did not restore the captured daytime background state.");
                foreach (Wake wake in wakes)
                    if (wake.Owner != null && wake.Owner.SpawnGeneration == wake.Generation)
                        Require(!wake.Owner.HasSailingSpeedOverride && wake.Owner.SailingSpeed == 0f &&
                            !Get<bool>(wake.Effect, "hasWaterPresentation"), "Shared speed or night water presentation leaked after retreat.");
                Check("Retreat clears shared sailing speeds and night effects before normal farming resumes.");
                Require(errors.Count == 0, "New runtime errors: " + string.Join(" | ", errors));
                object report = new
                {
                    passed = true, checks, cruise, burst, referenceSpeed,
                    continuitySamples, maximumPhaseStep, screenshotPath,
                    screenshotWidth = Screen.width, screenshotHeight = Screen.height,
                    savedOriginalMaximumSpeed = originalMaximum,
                    savedOriginalAcceleration = originalAcceleration,
                    existingErrors, wallSeconds = EditorApplication.timeSinceStartup - started
                };
                File.WriteAllText(reportPath, Newtonsoft.Json.JsonConvert.SerializeObject(report, Newtonsoft.Json.Formatting.Indented));
                return new { report, reportPath, screenshotPath };
            }
            catch (Exception failure)
            {
                File.WriteAllText(reportPath, Newtonsoft.Json.JsonConvert.SerializeObject(new
                {
                    passed = false, failure = failure.ToString(), checks, errors, existingErrors,
                    continuitySamples, maximumPhaseStep, screenshotPath,
                    wallSeconds = EditorApplication.timeSinceStartup - started
                }, Newtonsoft.Json.Formatting.Indented));
                throw;
            }
            finally
            {
                Time.timeScale = 0f;
                if (controller.IsActive) controller.ReturnToFarming();
                upgrades.MainShipUpgradeData.pursuitMaxSpeed = originalMaximum;
                upgrades.MainShipUpgradeData.pursuitAcceleration = originalAcceleration;
                foreach (var pair in currencies) RestoreCurrency(pair.Key, pair.Value);
                Bus<UpgradeEvent>.Raise(new UpgradeEvent(upgrades.MainShipUpgradeData));
                Application.logMessageReceived -= logger;
                Application.runInBackground = originalBackground;
                Time.timeScale = originalScale;
            }
        }

        private float Clock => Get<float>(motor, "elapsedSeconds");

        private void CollectParticipants()
        {
            BattleSpawnData battle = Get<BattleSpawnData>(controller, "currentBattle");
            AddShip(battle.MainShip);
            foreach (Ship ship in battle.EscortShips) AddShip(ship);
            foreach (Enemy enemy in battle.EnemySpawnData.Enemies) AddShip(enemy);
        }

        private void AddShip(Ship ship)
        {
            if (ship == null) return;
            ships.Add(ship);
            foreach (ShipWakeEffect effect in ship.GetComponentsInChildren<ShipWakeEffect>(true))
            {
                var wake = new Wake { Owner = ship, Generation = ship.SpawnGeneration, Effect = effect,
                    Renderer = Get<SpriteRenderer>(effect, "wakeRenderer") };
                wakes.Add(wake);
                if (ship.myShipData.ShipType == ShipType.Enemy) { if (enemyWake == null) enemyWake = wake; }
                else if (playerWake == null) playerWake = wake;
            }
        }

        private Frame Read()
        {
            sea.GetPropertyBlock(block);
            return new Frame
            {
                Clock = Clock, Sea = block.GetFloat("_TravelOffset"),
                PlayerFoam = Get<float>(playerWake.Effect, "foamTime"), EnemyFoam = Get<float>(enemyWake.Effect, "foamTime"),
                PlayerRipple = Get<float>(playerWake.Effect, "rippleTime"), EnemyRipple = Get<float>(enemyWake.Effect, "rippleTime"),
                PlayerSpeed = motor.PlayerSpeed, EnemySpeed = motor.EnemySpeed, IslandSpeed = island.CurrentScrollSpeed
            };
        }

        private void Tick()
        {
            Require(controller.State == PursuitState.Chasing && motor.IsRunning, "Natural combat ended before speed measurements completed.");
            Frame frame = Read();
            if (previous != null)
            {
                float delta = frame.Clock - previous.Clock;
                Require(delta >= -.0001f && frame.Sea >= previous.Sea - .001f &&
                    frame.PlayerFoam >= previous.PlayerFoam - .001f && frame.EnemyFoam >= previous.EnemyFoam - .001f &&
                    frame.PlayerRipple >= previous.PlayerRipple - .001f && frame.EnemyRipple >= previous.EnemyRipple - .001f,
                    "An accumulated sea or wake phase reset during acceleration.");
                float maxPlayerRate = Mathf.Max(frame.PlayerSpeed, previous.PlayerSpeed) / referenceSpeed * Get<float>(playerWake.Effect, "waterMotionMultiplier");
                float maxEnemyRate = Mathf.Max(frame.EnemySpeed, previous.EnemySpeed) / referenceSpeed * Get<float>(enemyWake.Effect, "waterMotionMultiplier");
                float playerStep = frame.PlayerFoam - previous.PlayerFoam, enemyStep = frame.EnemyFoam - previous.EnemyFoam;
                float maxPlayerRipple = Mathf.Max(frame.PlayerSpeed, previous.PlayerSpeed) / referenceSpeed *
                    Get<float>(playerWake.Effect, "rippleCyclesPerSecond") * Mathf.PI * 2f;
                float maxEnemyRipple = Mathf.Max(frame.EnemySpeed, previous.EnemySpeed) / referenceSpeed *
                    Get<float>(enemyWake.Effect, "rippleCyclesPerSecond") * Mathf.PI * 2f;
                Require(playerStep <= maxPlayerRate * (delta + .06f) + .02f &&
                    enemyStep <= maxEnemyRate * (delta + .06f) + .02f &&
                    frame.PlayerRipple - previous.PlayerRipple <= maxPlayerRipple * (delta + .06f) + .02f &&
                    frame.EnemyRipple - previous.EnemyRipple <= maxEnemyRipple * (delta + .06f) + .02f &&
                    frame.Sea - previous.Sea <= Mathf.Max(frame.PlayerSpeed, previous.PlayerSpeed) * (delta + .06f) + .02f,
                    "Changing actual sailing speed jumped an accumulated wake phase.");
                maximumPhaseStep = Mathf.Max(maximumPhaseStep, Mathf.Max(playerStep, enemyStep));
                continuitySamples++;
            }
            previous = frame;
            KeepAlive();
        }

        private async Task<object> Measure(string label, float seconds)
        {
            CheckOwners();
            Frame first = Read();
            await Wait(() => Clock - first.Clock >= seconds, seconds + 1f, "The " + label + " sampling window did not advance.", Tick);
            Frame last = Read();
            CheckOwners();
            float elapsed = last.Clock - first.Clock;
            float seaRate = (last.Sea - first.Sea) / elapsed;
            float playerRate = (last.PlayerFoam - first.PlayerFoam) / elapsed;
            float enemyRate = (last.EnemyFoam - first.EnemyFoam) / elapsed;
            float playerRippleRate = (last.PlayerRipple - first.PlayerRipple) / elapsed;
            float enemyRippleRate = (last.EnemyRipple - first.EnemyRipple) / elapsed;
            float expectedPlayerRate = playerWake.Owner.SailingSpeed / playerWake.Owner.SailingReferenceSpeed * Get<float>(playerWake.Effect, "waterMotionMultiplier");
            float expectedEnemyRate = enemyWake.Owner.SailingSpeed / enemyWake.Owner.SailingReferenceSpeed * Get<float>(enemyWake.Effect, "waterMotionMultiplier");
            float expectedPlayerRipple = playerWake.Owner.SailingSpeed / playerWake.Owner.SailingReferenceSpeed * Get<float>(playerWake.Effect, "rippleCyclesPerSecond") * Mathf.PI * 2f;
            float expectedEnemyRipple = enemyWake.Owner.SailingSpeed / enemyWake.Owner.SailingReferenceSpeed * Get<float>(enemyWake.Effect, "rippleCyclesPerSecond") * Mathf.PI * 2f;
            float expectedIsland = island.CruiseScrollSpeed * motor.PlayerSpeed / referenceSpeed;
            Near(seaRate, motor.PlayerSpeed, label + " sea travel rate");
            Near(playerRate, expectedPlayerRate, label + " player foam rate");
            Near(enemyRate, expectedEnemyRate, label + " enemy foam rate");
            Near(playerRippleRate, expectedPlayerRipple, label + " player ripple rate");
            Near(enemyRippleRate, expectedEnemyRipple, label + " enemy ripple rate");
            Require(Mathf.Abs(island.CurrentScrollSpeed - expectedIsland) < .005f, label + " island did not scale with player speed.");
            CheckWaveProperty(playerWake);
            CheckWaveProperty(enemyWake);
            return new { label, elapsed, playerSpeed = motor.PlayerSpeed, enemySpeed = motor.EnemySpeed,
                seaRate, playerRate, expectedPlayerRate, enemyRate, expectedEnemyRate,
                playerRippleRate, expectedPlayerRipple, enemyRippleRate, expectedEnemyRipple,
                islandSpeed = island.CurrentScrollSpeed, expectedIsland };
        }

        private void CheckOwners()
        {
            Require(Mathf.Abs(Get<float>(environment, "currentFlowSpeed") - motor.PlayerSpeed) < .01f &&
                Mathf.Abs(Get<float>(environment, "currentEnemyFlowSpeed") - motor.EnemySpeed) < .01f,
                "Environment speed differs from the actual pursuit motor speed.");
            foreach (Ship ship in ships)
            {
                if (ship == null || ship.IsDead || !ship.isActiveAndEnabled) continue;
                float expected = ship.myShipData.ShipType == ShipType.Enemy ? motor.EnemySpeed : motor.PlayerSpeed;
                Require(ship.HasSailingSpeedOverride && Mathf.Abs(ship.SailingSpeed - expected) < .01f &&
                    Mathf.Abs(ship.SailingReferenceSpeed - referenceSpeed) < .001f,
                    "Shared owner speed/reference differs from its physical fleet: " + ship.name + ".");
                foreach (ShipBuoyancy buoyancy in ship.GetComponentsInChildren<ShipBuoyancy>(true))
                    Require(Get<float>(buoyancy, "cycleSpeedMultiplier") <= Get<float>(buoyancy, "maximumCycleSpeedMultiplier") + .001f,
                        "Actual-speed buoyancy exceeded its existing Inspector frequency cap.");
            }
        }

        private void CheckWaveProperty(Wake wake)
        {
            wake.Renderer.GetPropertyBlock(block);
            Require(Mathf.Abs(block.GetFloat("_WakeTime") - Get<float>(wake.Effect, "foamTime")) < .001f,
                "Visible wake shader phase differs from its accumulated actual-speed phase.");
        }

        private void RequireUnchanged(Frame first, Frame last, string label)
        {
            Require(Mathf.Abs(first.Clock - last.Clock) < .0001f && Mathf.Abs(first.Sea - last.Sea) < .0001f &&
                Mathf.Abs(first.PlayerFoam - last.PlayerFoam) < .0001f && Mathf.Abs(first.EnemyFoam - last.EnemyFoam) < .0001f &&
                Mathf.Abs(first.PlayerRipple - last.PlayerRipple) < .0001f && Mathf.Abs(first.EnemyRipple - last.EnemyRipple) < .0001f,
                label + " advanced a motor/sea/foam/ripple clock.");
        }

        private void KeepAlive()
        {
            if (controller.State != PursuitState.Entering && controller.State != PursuitState.Chasing) return;
            foreach (Ship ship in ships)
                if (ship != null && ship.isActiveAndEnabled && !ship.IsDead) ship.GetCompo<EntityHealth>()?.ResetHealth();
        }

        private Vector3 CleanCameraPosition()
        {
            var shake = camera.GetComponent<CameraImpactShake>();
            Vector3 offset = shake != null ? Get<Vector3>(shake, "lastLocalOffset") : Vector3.zero;
            return camera.transform.position - (camera.transform.parent != null ? camera.transform.parent.TransformVector(offset) : offset);
        }

        private async Task Wait(Func<bool> predicate, float seconds, string message, Action sample = null)
        {
            double deadline = EditorApplication.timeSinceStartup + seconds;
            while (!predicate())
            {
                Require(EditorApplication.timeSinceStartup - started < 24d, "Sailing-speed QA exceeded its 24-second wall budget.");
                Require(EditorApplication.timeSinceStartup < deadline, message);
                sample?.Invoke();
                await Task.Delay(20);
            }
            sample?.Invoke();
        }

        private void SetClock(float elapsed)
        {
            typeof(BountyPursuitController).GetField("<ElapsedSeconds>k__BackingField", Fields).SetValue(controller, elapsed);
        }

        private void RestoreCurrency(CurrencyType type, long expected)
        {
            long current = bank.GetCurrency(type);
            if (current < expected) bank.AddCurrency(type, expected - current);
            else if (current > expected) bank.TrySpendCurrency(type, current - expected);
        }

        private void Check(string message) => checks.Add(message);
    }

    private static void Near(float actual, float expected, string label)
    {
        Require(Mathf.Abs(actual - expected) <= Mathf.Max(.12f, Mathf.Abs(expected) * .1f),
            label + " mismatch: measured " + actual.ToString("F4") + ", expected " + expected.ToString("F4") + ".");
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

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException("Pursuit sailing-speed QA failed: " + message);
    }
}

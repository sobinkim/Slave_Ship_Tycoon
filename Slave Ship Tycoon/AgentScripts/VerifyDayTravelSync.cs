using System;
using System.Collections.Generic;
using System.Reflection;
using System.Threading.Tasks;
using SB.Core;
using SB.Core.EventBus;
using SB.Scripts;
using SB.Scripts.Bounty;
using SB.Scripts.Currency;
using UnityEditor;
using UnityEngine;

// Run only in a playing SampleScene. Runtime actors and test rewards are restored; no assets are saved.
public static class VerifyDayTravelSync
{
    private const BindingFlags Flags = BindingFlags.Instance | BindingFlags.NonPublic;
    private static T Get<T>(object owner, string name) => (T)owner.GetType().GetField(name, Flags).GetValue(owner);
    private static void Set(object owner, string name, object value) => owner.GetType().GetField(name, Flags).SetValue(owner, value);
    private static void Require(bool value, string message)
    {
        if (!value) throw new InvalidOperationException(message);
    }

    public static async Task<object> Run()
    {
        Require(EditorApplication.isPlaying && !EditorApplication.isPaused, "Run in unpaused Play mode.");
        var flow = UnityEngine.Object.FindFirstObjectByType<GameFlowManager>();
        var spawner = UnityEngine.Object.FindFirstObjectByType<StageSpawnManager>();
        var encounter = UnityEngine.Object.FindFirstObjectByType<StageEncounterDirector>();
        var creatures = UnityEngine.Object.FindFirstObjectByType<SeaCreatureSurvivalDirector>();
        var pursuit = UnityEngine.Object.FindFirstObjectByType<BountyPursuitController>();
        Require(flow != null && flow.enabled && spawner != null && encounter != null && creatures != null,
            "Daytime flow, spawner, encounter and creature components are required.");
        Require(pursuit == null || !pursuit.IsActive, "Retreat from pursuit before the daytime test.");
        var manager = Get<ParallaxLayerManager>(encounter, "parallaxLayers");
        var sea = manager != null ? Get<ParallaxLayer>(manager, "seaTravelLayer") : null;
        Require(sea != null && manager.SeaCruiseSpeed > 0f, "Assign the explicit daytime seaTravelLayer before testing.");
        var renderer = Get<SpriteRenderer[]>(sea, "tileRenderers")[0];
        var root = Get<Transform>(encounter, "enemyFleetRoot");
        var destination = Get<Transform>(encounter, "enemyFleetRootDestination");
        var camera = Camera.main;
        float zoom = camera.orthographicSize;
        float originalTimeScale = Time.timeScale;
        bool originalBackground = Application.runInBackground;
        var flowState = new Dictionary<string, object>();
        foreach (string field in new[] { "currentChapter", "currentStage", "currentStageType", "currentRouteType",
            "currentBattleIsBoss", "isChapterTransitionPending", "hasSuspendedTransport",
            "suspendedTransportChapter", "suspendedTransportStage" })
            flowState[field] = flow.GetType().GetField(field, Flags).GetValue(flow);
        var bank = CurrencyManager.Instance;
        var balances = new Dictionary<CurrencyType, long>();
        foreach (CurrencyType type in Enum.GetValues(typeof(CurrencyType)))
            if (bank != null) balances[type] = bank.GetCurrency(type);
        var ships = new List<Ship>();
        var healthBySlot = new Dictionary<Vector2Int, float>();
        var fixtureEntryPositions = new Dictionary<Transform, Vector3>();
        float mainHealth = 1f;
        spawner.CollectPlayerShips(ships);
        foreach (Ship ship in ships)
        {
            if (ship is MainShip) mainHealth = ship.GetCompo<EntityHealth>().NormalizedHealth;
            else healthBySlot[ship.myShipData.SpawnSlot] = ship.GetCompo<EntityHealth>().NormalizedHealth;
        }
        var reports = new List<object>();
        try
        {
            Application.runInBackground = true;
            Time.timeScale = 1f;
            flow.enabled = false;
            EndTestBattle();
            CheckArrivalMath(encounter);
            reports.Add(new { check = "normalized acceleration/braking, including overlapping blends", passed = true });

            float phaseBefore = Offset(renderer);
            manager.SetTravelSpeedMultiplier(2f);
            Require(Mathf.Abs(sea.CurrentScrollSpeed - sea.CruiseScrollSpeed * 2f) < .0001f,
                "Parallax speed multiplier was clamped at cruise speed.");
            Require(Offset(renderer) == phaseBefore, "Changing speed reset accumulated wave phase.");
            manager.SetTravelStrength(2f);
            Require(Mathf.Abs(sea.CurrentScrollSpeed - sea.CruiseScrollSpeed) < .0001f,
                "Legacy strength no longer clamps to one.");
            manager.SetTravelSpeedMultiplier(0f);

            spawner.SpawnStageBattle(1, 0, true);
            // Let first-use prefab/Animator work settle before sampling the short launch ramp.
            await Task.Delay(60);
            BattleSpawnData standardBattle = Get<BattleSpawnData>(encounter, "currentBattleSpawnData");
            encounter.PlayEncounterSequence(standardBattle, EncounterPresentation.Standard);
            reports.Add(await Arrival("standard", false));
            EndTestBattle();

            spawner.SpawnStageBattle(1, 0, true);
            reports.Add(await Arrival("boss", true));
            EndTestBattle();

            spawner.SpawnStageBattle(2, 1, false);
            reports.Add(await Arrival("transport", false));
            EndTestBattle();

            spawner.PlayTransportDeparture();
            await Task.Delay(320);
            Require(encounter.IsDeparturePreviewPlaying && Mathf.Abs(manager.SeaTravelSpeed - manager.SeaCruiseSpeed) < .001f,
                "Transport departure did not accelerate to cruise.");
            float beforeHandoff = manager.SeaTravelSpeed;
            spawner.SpawnStageBattle(2, 1, false);
            Require(encounter.IsPlaying && Mathf.Abs(manager.SeaTravelSpeed - beforeHandoff) < .001f,
                "The real transport spawner handoff restarted acceleration instead of continuing cruise.");
            reports.Add(await Arrival("transport departure handoff", false, false));
            EndTestBattle();

            // A short/random live approach may brake before reaching cruise. Give this runtime-only
            // fixture an explicit longer runway without changing production speed or braking rules.
            Transform[] fixtureEntries = Get<Transform[]>(creatures, "entryPoints");
            float fixtureFrontX = FrontFleetX(spawner, ships);
            float minimumEntryX = float.PositiveInfinity;
            foreach (Transform entry in fixtureEntries)
            {
                Require(entry != null, "Creature fixture entry point is missing.");
                minimumEntryX = Mathf.Min(minimumEntryX, entry.position.x);
            }
            float runway = creatures.CruiseSpeed * (Get<float>(creatures, "sailingBlendSeconds") * 2f + 1.25f);
            float fixtureEntryWorldShift = Mathf.Max(5f,
                fixtureFrontX + Get<float>(creatures, "encounterStartDistance") + runway - minimumEntryX);
            foreach (Transform entry in fixtureEntries)
            {
                Require(entry != null, "Creature fixture entry point is missing.");
                if (fixtureEntryPositions.ContainsKey(entry)) continue;
                fixtureEntryPositions[entry] = entry.localPosition;
                entry.position += Vector3.right * fixtureEntryWorldShift;
            }
            spawner.SpawnStageBattle(1, 1, false);
            Require(creatures.IsSailing, "Creature voyage did not start.");
            fixtureFrontX = FrontFleetX(spawner, ships);
            float fixtureCreatureX = float.PositiveInfinity;
            foreach (SeaCreatureEnemy creature in creatures.ActiveCreatures)
                if (!creature.IsDead && !creature.IsEngaged)
                    fixtureCreatureX = Mathf.Min(fixtureCreatureX, creature.transform.position.x);
            float fixtureInitialApproachGap = fixtureCreatureX - fixtureFrontX - Get<float>(creatures, "encounterStartDistance");
            Require(!float.IsInfinity(fixtureInitialApproachGap) && fixtureInitialApproachGap > creatures.CruiseSpeed,
                "Creature cruise fixture did not provide a full-speed approach runway: gap=" + fixtureInitialApproachGap + ".");
            float maxCreatureSpeed = 0f;
            float maxExtraSeaSpeed = 0f;
            float maxStableCruiseExtraSpeed = 0f;
            float stableCruiseSeconds = 0f;
            float stableCruiseCombinedTravel = 0f;
            int stableCruiseSamples = 0;
            object worstExtraSample = null;
            var creatureTrace = new List<object>();
            int creatureSamples = 0;
            float previousCamera = camera.transform.position.x;
            float previousOffset = Offset(renderer);
            float previousTime = Time.time;
            float previousDistance = creatures.DistanceTravelled;
            float previousSpeed = Get<float>(creatures, "sailingSpeed");
            var scrollReference = Get<Transform>(sea, "scrollReference");
            float previousReference = scrollReference != null ? scrollReference.position.x : 0f;
            double deadline = EditorApplication.timeSinceStartup + 8d;
            while (creatures.IsSailing)
            {
                Require(EditorApplication.timeSinceStartup < deadline, "Creature voyage did not brake into combat.");
                await Task.Delay(20);
                float speed = Get<float>(creatures, "sailingSpeed");
                if (creatures.IsSailing)
                {
                    Require(Mathf.Abs(manager.SeaTravelSpeed - speed) < .001f,
                        "Creature sea speed did not match actual sailing speed.");
                    spawner.CollectPlayerShips(ships);
                    foreach (Ship ship in ships)
                        if (!ship.IsDead) Require(ship.HasSailingSpeedOverride &&
                            Mathf.Abs(ship.SailingSpeed - speed) < .001f &&
                            Mathf.Abs(ship.SailingReferenceSpeed - creatures.CruiseSpeed) < .001f,
                            "Creature ship presentation did not receive actual speed.");
                }
                float deltaTime = Time.time - previousTime;
                if (deltaTime > 0f)
                {
                    float cameraDelta = camera.transform.position.x - previousCamera;
                    float waveDelta = Offset(renderer) - previousOffset;
                    float distanceDelta = creatures.DistanceTravelled - previousDistance;
                    float referenceX = scrollReference != null ? scrollReference.position.x : 0f;
                    float extraRate = waveDelta / deltaTime;
                    float combinedSpeed = (cameraDelta + waveDelta) / deltaTime;
                    bool braking = Get<bool>(creatures, "brakingForEncounter");
                    bool stableCruise = creatures.IsSailing && !braking && cameraDelta > 0f &&
                        Mathf.Abs(speed - creatures.CruiseSpeed) < .01f &&
                        Mathf.Abs(previousSpeed - creatures.CruiseSpeed) < .01f;
                    var sample = new {
                        sample = creatureSamples, frame = Time.frameCount, deltaTime, frameDeltaTime = Time.deltaTime,
                        cameraDelta, waveDelta, distanceDelta, extraRate, combinedSpeed, stableCruise,
                        cameraVelocity = cameraDelta / deltaTime, voyageVelocity = distanceDelta / deltaTime,
                        speed, previousSpeed, seaSpeed = manager.SeaTravelSpeed, seaCruiseSpeed = manager.SeaCruiseSpeed,
                        distance = creatures.DistanceTravelled, phase = creatures.Phase.ToString(),
                        braking,
                        referenceX, referenceDelta = referenceX - previousReference,
                        cachedReferenceX = Get<float>(sea, "previousReferenceX")
                    };
                    creatureTrace.Add(sample);
                    // Keep all transition/braking data: clamped final camera steps can legitimately need extra sea travel.
                    if (extraRate > maxExtraSeaSpeed)
                    {
                        maxExtraSeaSpeed = extraRate;
                        worstExtraSample = sample;
                    }
                    // Compare camera compensation only across an interval whose two endpoints are both cruising.
                    if (stableCruise)
                    {
                        stableCruiseSamples++;
                        stableCruiseSeconds += deltaTime;
                        stableCruiseCombinedTravel += cameraDelta + waveDelta;
                        maxStableCruiseExtraSpeed = Mathf.Max(maxStableCruiseExtraSpeed, extraRate);
                    }
                }
                maxCreatureSpeed = Mathf.Max(maxCreatureSpeed, speed);
                previousCamera = camera.transform.position.x;
                previousOffset = Offset(renderer);
                previousTime = Time.time;
                previousDistance = creatures.DistanceTravelled;
                previousSpeed = speed;
                previousReference = scrollReference != null ? scrollReference.position.x : 0f;
                creatureSamples++;
            }
            Require(creatures.Phase == SeaVoyagePhase.Combat && maxCreatureSpeed > .1f,
                "Creature sailing never reached combat through a moving voyage.");
            Require(stableCruiseSamples > 0 && stableCruiseSeconds > 0f,
                "Creature voyage produced no stable cruising interval for camera-compensation validation.");
            float stableCruiseCombinedSpeed = stableCruiseCombinedTravel / stableCruiseSeconds;
            Require(maxStableCruiseExtraSpeed < .15f &&
                Mathf.Abs(stableCruiseCombinedSpeed - creatures.CruiseSpeed) < Mathf.Max(.15f, creatures.CruiseSpeed * .08f),
                "Creature stable cruise duplicated camera travel: cruise=" + creatures.CruiseSpeed +
                ", measuredCombined=" + stableCruiseCombinedSpeed + ", maxStableExtra=" + maxStableCruiseExtraSpeed +
                ", stableSamples=" + stableCruiseSamples + ", allPhaseMaxExtra=" + maxExtraSeaSpeed +
                ", worstAllPhaseSample=" + Newtonsoft.Json.JsonConvert.SerializeObject(worstExtraSample) + ".");
            float combatCamera = camera.transform.position.x;
            float combatOffset = Offset(renderer);
            await Task.Delay(120);
            Require(Mathf.Abs(camera.transform.position.x - combatCamera) < .0001f &&
                Mathf.Abs(Offset(renderer) - combatOffset) < .0001f && manager.SeaTravelSpeed < .0001f,
                "Creature combat retained forward sailing motion.");
            reports.Add(new { check = "creature voyage", maxCreatureSpeed, maxExtraSeaSpeed, creatureSamples,
                fixtureEntryWorldShift, fixtureInitialApproachGap, fixtureEntryCount = fixtureEntryPositions.Count,
                stableCruiseSamples, stableCruiseSeconds, stableCruiseCombinedSpeed, maxStableCruiseExtraSpeed,
                worstExtraSample, creatureTrace,
                combatStopped = true, cameraCompensation = true });
            Require(Mathf.Abs(camera.orthographicSize - zoom) < .0001f, "Day travel changed camera zoom.");
            return new { passed = true, seaCruiseSpeed = manager.SeaCruiseSpeed, cameraSize = zoom, reports };

            async Task<object> Arrival(string label, bool pause, bool needsLaunch = true)
            {
                Require(encounter.IsPlaying, label + " entrance did not start.");
                float duration = Get<float>(encounter, "entrySeconds");
                float startX = root.position.x;
                float fixedY = root.position.y;
                float previousX = startX;
                float peakSpeed = 0f;
                float observedElapsed = Get<float>(encounter, "elapsed");
                float maximumFrameSeconds = 0f;
                float lastFrameSeconds = 0f;
                bool sawLaunch = false, sawBrake = false;
                int samples = 0;
                double timeout = EditorApplication.timeSinceStartup + duration + 2d;
                while (encounter.IsPlaying)
                {
                    Require(EditorApplication.timeSinceStartup < timeout, label + " entrance exceeded its duration.");
                    await Task.Delay(15);
                    Require(root.position.x <= previousX + .001f && Mathf.Abs(root.position.y - fixedY) < .0001f,
                        label + " changed enemy arrival direction or height.");
                    previousX = root.position.x;
                    float seaSpeed = manager.SeaTravelSpeed;
                    peakSpeed = Mathf.Max(peakSpeed, seaSpeed);
                    float elapsed = Get<float>(encounter, "elapsed");
                    lastFrameSeconds = Time.deltaTime;
                    maximumFrameSeconds = Mathf.Max(maximumFrameSeconds, lastFrameSeconds);
                    if (encounter.IsPlaying)
                    {
                        observedElapsed = Mathf.Max(observedElapsed, elapsed);
                        if (elapsed < duration * .4f && seaSpeed > 0f && seaSpeed < manager.SeaCruiseSpeed * .9f) sawLaunch = true;
                        if (elapsed > duration * .65f && seaSpeed < manager.SeaCruiseSpeed * .8f) sawBrake = true;
                        spawner.CollectPlayerShips(ships);
                        foreach (Ship ship in ships)
                            if (!ship.IsDead) Require(ship.HasSailingSpeedOverride &&
                                Mathf.Abs(ship.SailingSpeed - seaSpeed) < .001f &&
                                Mathf.Abs(ship.SailingReferenceSpeed - manager.SeaCruiseSpeed) < .001f,
                                label + " ship and sea speeds diverged.");
                    }
                    if (pause && elapsed > .3f && encounter.IsPlaying)
                    {
                        pause = false;
                        Time.timeScale = 0f;
                        await Task.Delay(40);
                        Vector3 pausedRoot = root.position;
                        float pausedOffset = Offset(renderer);
                        float pausedElapsed = Get<float>(encounter, "elapsed");
                        await Task.Delay(100);
                        Require(Vector3.Distance(root.position, pausedRoot) < .00001f && Offset(renderer) == pausedOffset &&
                            Get<float>(encounter, "elapsed") == pausedElapsed,
                            "Paused boss arrival moved its fleet or sea.");
                        Time.timeScale = 1f;
                    }
                    samples++;
                }
                Require(Mathf.Abs(root.position.x - destination.position.x) < .001f && startX > root.position.x,
                    label + " did not reach its original destination from the right.");
                // Completion clears encounter.elapsed; reconstruct its final step rather than using Time.time,
                // which can jump around an editor pause/resume or a long first-use frame.
                float observedDuration = observedElapsed + lastFrameSeconds;
                float durationTolerance = Mathf.Max(.15f, maximumFrameSeconds * 2f);
                Require(Mathf.Abs(observedDuration - duration) <= durationTolerance,
                    label + " changed total arrival duration: configured=" + duration +
                    ", observed=" + observedDuration + ", tolerance=" + durationTolerance + ".");
                Require(peakSpeed > manager.SeaCruiseSpeed * .9f && (!needsLaunch || sawLaunch) && sawBrake,
                    label + " did not accelerate, cruise and brake its sea: needsLaunch=" + needsLaunch +
                    ", sawLaunch=" + sawLaunch + ", sawBrake=" + sawBrake + ", peak=" + peakSpeed +
                    ", cruise=" + manager.SeaCruiseSpeed + ", duration=" + duration +
                    ", observedElapsed=" + observedElapsed + ", samples=" + samples + ".");
                Require(manager.SeaTravelSpeed < .0001f, label + " retained forward sea speed during combat.");
                float stoppedOffset = Offset(renderer);
                await Task.Delay(60);
                Require(Offset(renderer) == stoppedOffset, label + " waves kept travelling after arrival.");
                return new { label, duration, observedDuration, maximumFrameSeconds, samples, peakSpeed, sawLaunch, sawBrake,
                    startX, endX = root.position.x, height = fixedY, combatSeaStopped = true };
            }
        }
        finally
        {
            try
            {
                flow.enabled = false;
                creatures.StopEncounter();
                foreach (var entry in fixtureEntryPositions)
                    if (entry.Key != null) entry.Key.localPosition = entry.Value;
                encounter.CancelEncounterSequence();
                EndTestBattle();
                spawner.ClearSpawnedBattleParticipants();
                foreach (var state in flowState) Set(flow, state.Key, state.Value);
                flow.enabled = true;
                flow.StartStage();
                spawner.CollectPlayerShips(ships);
                foreach (Ship ship in ships)
                {
                    if (ship is MainShip) ship.GetCompo<EntityHealth>().ResetHealth(mainHealth);
                    else if (healthBySlot.TryGetValue(ship.myShipData.SpawnSlot, out float health))
                        ship.GetCompo<EntityHealth>().ResetHealth(health);
                }
                if (bank != null)
                    foreach (var balance in balances)
                    {
                        long change = bank.GetCurrency(balance.Key) - balance.Value;
                        if (change > 0) bank.TrySpendCurrency(balance.Key, change);
                        else if (change < 0) bank.AddCurrency(balance.Key, -change);
                    }
            }
            finally
            {
                Time.timeScale = originalTimeScale;
                Application.runInBackground = originalBackground;
            }
        }
    }

    private static void EndTestBattle() => Bus<StageBattleEndedEvent>.Raise(new StageBattleEndedEvent(false));

    private static float FrontFleetX(StageSpawnManager spawner, List<Ship> ships)
    {
        spawner.CollectPlayerShips(ships);
        float front = float.NegativeInfinity;
        foreach (Ship ship in ships)
            if (!ship.IsDead && !(ship is MainShip)) front = Mathf.Max(front, ship.transform.position.x);
        if (float.IsNegativeInfinity(front))
            foreach (Ship ship in ships)
                if (!ship.IsDead) front = Mathf.Max(front, ship.transform.position.x);
        Require(!float.IsInfinity(front), "The creature cruise fixture needs a live player fleet.");
        return front;
    }

    private static float Offset(SpriteRenderer renderer)
    {
        var properties = new MaterialPropertyBlock();
        renderer.GetPropertyBlock(properties);
        return properties.GetFloat("_TravelOffset");
    }

    private static void CheckArrivalMath(StageEncounterDirector encounter)
    {
        float oldDuration = Get<float>(encounter, "entrySeconds");
        float oldAcceleration = Get<float>(encounter, "accelerationSeconds");
        float oldBrake = Get<float>(encounter, "arrivalBlendSeconds");
        bool oldContinued = Get<bool>(encounter, "continuedSailing");
        var evaluate = encounter.GetType().GetMethod("EvaluateArrival", Flags);
        try
        {
            foreach (float duration in new[] { .1f, 1.1f, 1.7f })
                foreach (bool continued in new[] { false, true })
                {
                    Set(encounter, "entrySeconds", duration);
                    Set(encounter, "accelerationSeconds", .2f);
                    Set(encounter, "arrivalBlendSeconds", .4f);
                    Set(encounter, "continuedSailing", continued);
                    float previous = -1f;
                    for (int step = 0; step <= 100; step++)
                    {
                        var arguments = new object[] { duration * step / 100f, 0f, 0f };
                        evaluate.Invoke(encounter, arguments);
                        float travelled = (float)arguments[1], strength = (float)arguments[2];
                        Require(travelled >= previous - .00001f && travelled >= 0f && travelled <= 1f &&
                            strength >= 0f && strength <= 1.00001f, "Arrival integration is invalid or nonmonotonic.");
                        if (step == 0) Require(travelled == 0f, "Arrival integration did not start at zero.");
                        if (step == 100) Require(Mathf.Abs(travelled - 1f) < .00001f && strength < .00001f,
                            "Arrival integration did not end exactly at rest and destination.");
                        previous = travelled;
                    }
                }
        }
        finally
        {
            Set(encounter, "entrySeconds", oldDuration);
            Set(encounter, "accelerationSeconds", oldAcceleration);
            Set(encounter, "arrivalBlendSeconds", oldBrake);
            Set(encounter, "continuedSailing", oldContinued);
        }
    }
}

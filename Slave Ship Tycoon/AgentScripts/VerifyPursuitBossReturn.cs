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

public static class VerifyPursuitBossReturn
{
    private const BindingFlags Flags = BindingFlags.Instance | BindingFlags.NonPublic;
    private static T Get<T>(object owner, string name) => (T)owner.GetType().GetField(name, Flags).GetValue(owner);
    private static void Set(object owner, string name, object value) => owner.GetType().GetField(name, Flags).SetValue(owner, value);
    private static void Check(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }

    public static async Task<object> Run()
    {
        Check(EditorApplication.isPlaying && !EditorApplication.isPaused, "Run in an unpaused Play mode session.");
        var pursuit = UnityEngine.Object.FindFirstObjectByType<BountyPursuitController>();
        var flow = UnityEngine.Object.FindFirstObjectByType<GameFlowManager>();
        var spawner = UnityEngine.Object.FindFirstObjectByType<StageSpawnManager>();
        var encounter = UnityEngine.Object.FindFirstObjectByType<StageEncounterDirector>();
        Check(pursuit != null && flow != null && spawner != null && encounter != null && flow.enabled,
            "Enabled GameFlow, pursuit, spawner and encounter components are required.");
        var intro = Get<BountyPursuitIntro>(pursuit, "introduction");
        var enemyRoot = Get<Transform>(encounter, "enemyFleetRoot");
        var destination = Get<Transform>(encounter, "enemyFleetRootDestination");
        var camera = Get<Camera>(intro, "gameplayCamera");
        Check(enemyRoot != null && destination != null && camera != null, "Scene references are incomplete.");

        float oldTimeScale = Time.timeScale;
        bool oldBackground = Application.runInBackground;
        bool flowWasEnabled = flow.enabled;
        var currency = CurrencyManager.Instance;
        var balances = new Dictionary<CurrencyType, long>();
        foreach (CurrencyType type in Enum.GetValues(typeof(CurrencyType)))
            if (currency != null) balances[type] = currency.GetCurrency(type);
        var oldHealth = new Dictionary<Vector2Int, float>();
        float mainHealth = 1f;
        bool capturedFlow = false;
        int chapter = 0, stage = 0;
        StageRoomType room = default;
        ChapterRouteType route = default;
        var ships = new List<Ship>();
        var samples = new List<object>();
        try
        {
            Application.runInBackground = true;
            Time.timeScale = 1f;
            if (pursuit.IsActive) pursuit.Retreat();
            await Wait(() => pursuit.CanEnter, 1.5f, "Farming did not allow pursuit entry.");
            chapter = Get<int>(flow, "currentChapter");
            stage = Get<int>(flow, "currentStage");
            room = Get<StageRoomType>(flow, "currentStageType");
            route = Get<ChapterRouteType>(flow, "currentRouteType");
            capturedFlow = true;
            spawner.CollectPlayerShips(ships);
            foreach (Ship ship in ships)
            {
                float ratio = ship.GetCompo<EntityHealth>().NormalizedHealth;
                if (ship is MainShip) mainHealth = ratio;
                else oldHealth[ship.myShipData.SpawnSlot] = ratio;
            }
            Vector3 authoredStart = Get<Vector3>(encounter, "enemyFleetRootStartPosition");
            Check(pursuit.Enter(0), "Pursuit entry failed.");
            Vector3 cameraOrigin = Get<Vector3>(intro, "cameraPosition");
            Quaternion cameraRotation = Get<Quaternion>(intro, "cameraRotation");
            float cameraSize = camera.orthographicSize;
            Vector3 introDestination = Get<Vector3>(intro, "enemyCombatPosition");
            float pursuitStart = enemyRoot.position.x;
            Check(intro.IsPlaying && pursuit.State == PursuitState.Entering && pursuitStart < introDestination.x,
                "The pursuit did not begin left of its combat position.");
            float previousX = pursuitStart;
            float entryDeadline = Time.realtimeSinceStartup + 3.32f;
            while (Time.realtimeSinceStartup < entryDeadline)
            {
                await Task.Delay(25);
                Check(intro.IsPlaying && pursuit.ElapsedSeconds == 0f, "Pursuit combat began before the intro completed.");
                Check(enemyRoot.position.x >= previousX - .002f, "Pursuit enemy entry moved left.");
                previousX = enemyRoot.position.x;
                samples.Add(new { phase = "pursuit", x = enemyRoot.position.x, y = enemyRoot.position.y });
            }
            Check(previousX > pursuitStart + 1f && Mathf.Abs(previousX - introDestination.x) < .01f,
                "Pursuit enemy did not arrive from the left at its Timeline combat position.");
            pursuit.Retreat();
            Check(!intro.IsPlaying && !pursuit.Motor.IsRunning && !pursuit.IsActive, "Retreat retained pursuit ownership.");
            Check(Vector3.Distance(enemyRoot.position, authoredStart) < .001f, "Retreat changed the authored normal encounter start.");
            Check(Vector3.Distance(camera.transform.position, cameraOrigin) < .00001f &&
                Quaternion.Angle(camera.transform.rotation, cameraRotation) < .001f &&
                Mathf.Abs(camera.orthographicSize - cameraSize) < .00001f, "Retreat failed to restore the camera.");

            var cargo = Get<CargoManager>(flow, "cargoManager");
            bool usedGameFlow = false;
            string fallbackReason = null;
            if (flow.CanStartBossBattle && cargo != null && cargo.HasValidLoadout)
            {
                flow.StartBossBattle();
                usedGameFlow = Get<bool>(flow, "currentBattleIsBoss") && encounter.IsPlaying;
                if (!usedGameFlow) fallbackReason = "GameFlow did not start its boss encounter.";
            }
            else fallbackReason = cargo == null || !cargo.HasValidLoadout
                ? "Current cargo loadout is not valid for the GameFlow boss challenge."
                : "The current GameFlow state does not allow its boss challenge.";
            if (!usedGameFlow)
            {
                // Retreat queued a normal stage; cancel that queue so it cannot replace the explicit test boss.
                typeof(GameFlowManager).GetMethod("CancelQueuedStageRestart", Flags).Invoke(flow, null);
                spawner.SpawnStageBattle(1, 0, true);
            }
            Check(encounter.IsPlaying && !intro.IsPlaying && !pursuit.Motor.IsRunning, "The normal boss did not own its existing entrance.");
            float bossStart = enemyRoot.position.x;
            float bossY = enemyRoot.position.y;
            Check(bossStart > destination.position.x, "The normal boss did not start on the right.");
            Check(Vector3.Distance(enemyRoot.position, authoredStart) < .001f, "The normal boss start pose changed after pursuit.");
            previousX = bossStart;
            float bossDeadline = Time.realtimeSinceStartup + 5f;
            int bossSamples = 0;
            while (encounter.IsPlaying)
            {
                Check(Time.realtimeSinceStartup < bossDeadline, "Boss entry did not finish.");
                await Task.Delay(25);
                Check(enemyRoot.position.x <= previousX + .002f, "The normal boss moved right during entry.");
                Check(Mathf.Abs(enemyRoot.position.y - bossY) < .0001f, "The normal boss changed authored fleet height.");
                previousX = enemyRoot.position.x;
                bossSamples++;
                samples.Add(new { phase = "boss", x = enemyRoot.position.x, y = enemyRoot.position.y });
            }
            Check(bossSamples > 2 && previousX < bossStart - .1f &&
                Mathf.Abs(previousX - destination.position.x) < .001f, "The normal boss failed to arrive from the right.");
            return new {
                pursuitDirection = "left to right", pursuitStart, pursuitEnd = introDestination.x,
                bossDirection = "right to left", bossStart, bossEnd = enemyRoot.position.x,
                bossY, bossSamples, usedGameFlow, bossChapter = usedGameFlow ? chapter : 1,
                fallbackReason, cameraRestored = true, samples
            };
        }
        finally
        {
            try
            {
                if (pursuit.IsActive) pursuit.Retreat();
                if (capturedFlow)
                {
                    // Stop test combat without emitting a stage failure or progressing the chapter.
                    flow.enabled = false;
                    Bus<StageBattleEndedEvent>.Raise(new StageBattleEndedEvent(false));
                    spawner.ClearSpawnedBattleParticipants();
                    Set(flow, "currentChapter", chapter);
                    Set(flow, "currentStage", stage);
                    Set(flow, "currentStageType", room);
                    Set(flow, "currentRouteType", route);
                    Set(flow, "currentBattleIsBoss", false);
                    flow.enabled = flowWasEnabled;
                    if (flowWasEnabled)
                    {
                        flow.StartStage();
                        spawner.CollectPlayerShips(ships);
                        foreach (Ship ship in ships)
                        {
                            if (ship is MainShip) ship.GetCompo<EntityHealth>().ResetHealth(mainHealth);
                            else if (oldHealth.TryGetValue(ship.myShipData.SpawnSlot, out float ratio))
                                ship.GetCompo<EntityHealth>().ResetHealth(ratio);
                        }
                    }
                }
                if (currency != null)
                    foreach (var entry in balances)
                    {
                        long difference = currency.GetCurrency(entry.Key) - entry.Value;
                        if (difference > 0) currency.TrySpendCurrency(entry.Key, difference);
                        else if (difference < 0) currency.AddCurrency(entry.Key, -difference);
                    }
            }
            finally
            {
                Time.timeScale = oldTimeScale;
                Application.runInBackground = oldBackground;
            }
        }
    }

    private static async Task Wait(Func<bool> predicate, float timeout, string message)
    {
        float deadline = Time.realtimeSinceStartup + timeout;
        while (!predicate())
        {
            Check(Time.realtimeSinceStartup < deadline, message);
            await Task.Delay(10);
        }
    }
}

using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using System.Threading.Tasks;
using UnityEngine;
using UnityEditor;
using SB.Core;
using SB.Core.EventBus;
using SB.Scripts;

public static class VerifyEncounterFlow
{
    private const BindingFlags Flags = BindingFlags.Instance | BindingFlags.NonPublic;
    private static T Field<T>(object owner, string name) => (T)owner.GetType().GetField(name, Flags).GetValue(owner);
    private static void Set(object owner, string name, object value) => owner.GetType().GetField(name, Flags).SetValue(owner, value);
    private static void Check(bool condition, string message) { if (!condition) throw new Exception(message); }
    private static async Task Wait(Func<bool> condition, float timeout, string message)
    {
        float deadline = Time.realtimeSinceStartup + timeout;
        while (!condition())
        {
            Check(Time.realtimeSinceStartup < deadline, message);
            await Task.Delay(25);
        }
    }
    private static void Capture(string name)
    {
        System.IO.Directory.CreateDirectory("Temp/EncounterReview");
        ScreenCapture.CaptureScreenshot("Temp/EncounterReview/" + name + ".png");
    }
    private static async Task<object> Arrival(StageSpawnManager spawner, StageEncounterDirector director, int chapter, int stage, bool boss, float expectedSeconds)
    {
        spawner.SpawnStageBattle(chapter, stage, boss);
        Check(director.IsPlaying, "Expected fleet entrance to start.");
        Transform root = Field<Transform>(director, "enemyFleetRoot");
        float previousX = root.position.x;
        float start = Time.time;
        float maxStrength = 0f;
        var players = new List<Ship>();
        spawner.CollectPlayerShips(players);
        while (director.IsPlaying)
        {
            Check(root.position.x <= previousX + 0.001f, "Enemy fleet moved to the right.");
            previousX = root.position.x;
            foreach (Ship ship in players) if (ship != null && !ship.IsDead) maxStrength = Mathf.Max(maxStrength, ship.SailingPresentationStrength);
            Check(Time.time - start < expectedSeconds + 0.5f, "Entrance exceeded its configured duration.");
            await Task.Delay(25);
        }
        float seconds = Time.time - start;
        Check(Mathf.Abs(seconds - expectedSeconds) < 0.2f, "Entrance timing mismatch.");
        Check(maxStrength > 0.8f, "Fleet never reached sailing strength.");
        Transform[] slots = Field<Transform[]>(spawner, "spawnPoints");
        int enemies = 0;
        foreach (Enemy enemy in UnityEngine.Object.FindObjectsByType<Enemy>(FindObjectsSortMode.None))
        {
            if (enemy.IsDead || enemy is SeaCreatureEnemy) continue;
            int slot = enemy.myShipData.SpawnSlot.y * StageEnemyLayout.ColumnCount + enemy.myShipData.SpawnSlot.x;
            Check(Vector3.Distance(enemy.transform.position, slots[slot].position) < 0.01f, "Enemy did not finish at its authored slot.");
            Check(!enemy.HasSailingPresentationOverride, "Enemy retained the sailing override after contact.");
            enemies++;
        }
        foreach (Ship ship in players) Check(!ship.HasSailingPresentationOverride, "Player retained the sailing override after contact.");
        return new { chapter, stage, boss, seconds, enemies, maxStrength };
    }
    public static async Task<object> Run()
    {
        Check(EditorApplication.isPlaying, "Play mode required.");
        var flow = UnityEngine.Object.FindFirstObjectByType<GameFlowManager>();
        var spawner = UnityEngine.Object.FindFirstObjectByType<StageSpawnManager>();
        var director = UnityEngine.Object.FindFirstObjectByType<StageEncounterDirector>();
        var creatures = UnityEngine.Object.FindFirstObjectByType<SeaCreatureSurvivalDirector>();
        var camera = Camera.main;
        float cameraSize = camera.orthographicSize;
        bool flowWasEnabled = flow.enabled;
        int chapterBefore = Field<int>(flow, "currentChapter");
        int stageBefore = Field<int>(flow, "currentStage");
        ChapterRouteType routeBefore = Field<ChapterRouteType>(flow, "currentRouteType");
        var errors = new List<string>();
        Application.LogCallback logger = (message, trace, type) => { if (type == LogType.Exception || type == LogType.Error) errors.Add(message); };
        Application.logMessageReceived += logger;
        try
        {
            flow.enabled = false;
            var transport = await Arrival(spawner, director, 2, 1, false, 1.1f);
            Capture("transport-arrival");
            spawner.SpawnStageBattle(2, 1, false);
            await Task.Delay(150);
            spawner.ClearSpawnedEnemies();
            Check(!director.IsPlaying && !director.IsDeparturePreviewPlaying, "Cancel left an active entrance.");
            var players = new List<Ship>();
            spawner.CollectPlayerShips(players);
            foreach (Ship ship in players) Check(!ship.HasSailingPresentationOverride, "Cancel leaked the player sailing override.");
            spawner.PlayTransportDeparture();
            await Task.Delay(260);
            Check(director.IsDeparturePreviewPlaying, "Departure preview did not start.");
            foreach (Ship ship in players) if (!ship.IsDead) Check(ship.SailingPresentationStrength > 0.8f, "Departure preview did not animate the fleet.");
            var afterPreview = await Arrival(spawner, director, 2, 1, false, 1.1f);
            var boss = await Arrival(spawner, director, 1, 0, true, 1.7f);
            Capture("boss-arrival");
            var fleetBoss = await Arrival(spawner, director, 3, 0, true, 1.7f);
            spawner.SpawnStageBattle(1, 1, false);
            Check(creatures.IsRunning, "Creature encounter did not start.");
            SeaCreatureEnemy waiting = null;
            foreach (var creature in UnityEngine.Object.FindObjectsByType<SeaCreatureEnemy>(FindObjectsSortMode.None)) if (!creature.IsDead && !creature.IsEngaged) { waiting = creature; break; }
            Check(waiting != null, "No first group waiting to approach.");
            float initialX = waiting.transform.position.x;
            await Task.Delay(150);
            Check(waiting.transform.position.x < initialX, "First creature group stayed parked.");
            await Wait(() => creatures.Phase == SeaVoyagePhase.Combat, 8f, "Creature approach never reached combat.");
            spawner.CollectPlayerShips(players);
            foreach (Ship ship in players) Check(!ship.HasSailingPresentationOverride, "Creature contact leaked sailing override.");
            Capture("creature-contact");
            int waves = creatures.WavesPerEncounter;
            int finalDying = 0;
            for (int i = 0; i < 45 && creatures.Phase == SeaVoyagePhase.Combat; i++)
            {
                foreach (var creature in UnityEngine.Object.FindObjectsByType<SeaCreatureEnemy>(FindObjectsSortMode.None))
                    if (!creature.IsDead) creature.GetCompo<EntityHealth>().ApplyDamage(1000000f);
                await Task.Delay(35);
            }
            await Wait(() => creatures.Phase == SeaVoyagePhase.Sailing, 2f, "Final kill did not resume sailing.");
            finalDying = ((ICollection)Field<object>(creatures, "dyingCreatures")).Count;
            Check(finalDying > 0, "Departure still waited for all sinking bodies.");
            await Wait(() => { foreach (var next in UnityEngine.Object.FindObjectsByType<SeaCreatureEnemy>(FindObjectsSortMode.None)) if (!next.IsDead) return true; return false; }, 2f, "Next creature group was not previewed promptly.");
            Check(Mathf.Approximately(cameraSize, camera.orthographicSize), "Camera zoom changed.");
            Check(errors.Count == 0, "Runtime errors: " + string.Join(" | ", errors));
            return new { transport, afterPreview, boss, fleetBoss, cancellationPassed = true, creatureApproachPassed = true, waves, sinkingBodiesAtDeparture = finalDying, cameraSize, errors };
        }
        finally
        {
            Application.logMessageReceived -= logger;
            creatures.StopEncounter();
            spawner.ClearSpawnedEnemies();
            Set(flow, "currentChapter", chapterBefore);
            Set(flow, "currentStage", stageBefore);
            Set(flow, "currentRouteType", routeBefore);
            flow.enabled = flowWasEnabled;
            if (flowWasEnabled) flow.StartStage();
        }
    }
}


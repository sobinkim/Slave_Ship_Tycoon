using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Threading.Tasks;
using SB.Core;
using SB.Scripts;
using SB.Scripts.Bounty;
using SB.Scripts.Currency;
using SB.Scripts.Upgrade;
using UnityEditor;
using UnityEngine;

public static class ReviewPursuitRushWind
{
    private const BindingFlags Fields = BindingFlags.Instance | BindingFlags.NonPublic;
    private static T Get<T>(object owner, string name) => (T)owner.GetType().GetField(name, Fields).GetValue(owner);
    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }

    public static async Task<object> Run()
    {
        Require(EditorApplication.isPlaying && !EditorApplication.isPaused, "Unpaused Play Mode required.");
        var controller = GameObject.Find("BountyPursuit").GetComponent<BountyPursuitController>();
        var wind = GameObject.Find("BountyPursuit/RushWindEffect").GetComponent<PursuitRushWindEffect>();
        var renderer = wind.GetComponent<MeshRenderer>();
        var filter = wind.GetComponent<MeshFilter>();
        var upgrades = Get<ShipUpgradeManager>(controller.Motor, "upgradeManager").MainShipUpgradeData;
        var bank = Get<CurrencyManager>(controller, "currencyManager");
        var camera = Get<Camera>(wind, "gameplayCamera");
        float originalMaximum = upgrades.pursuitMaxSpeed;
        float originalAcceleration = upgrades.pursuitAcceleration;
        float originalScale = Time.timeScale;
        bool originalBackground = Application.runInBackground;
        float originalSize = camera.orthographicSize;
        var currencies = new Dictionary<CurrencyType, long>();
        foreach (CurrencyType type in Enum.GetValues(typeof(CurrencyType))) currencies[type] = bank.GetCurrency(type);
        string folder = Path.GetFullPath("Artifacts/PursuitRushWind/SpeedTuned");
        Directory.CreateDirectory(folder);
        var errors = new List<string>();
        Application.LogCallback logger = (message, stack, type) => {
            if ((type == LogType.Error || type == LogType.Exception) && !message.Contains("MerchantLedger needs an icon."))
                errors.Add(message);
        };
        Application.logMessageReceived += logger;
        float peakStrength = 0f;
        float peakGap = 0f;
        int peakCount = 0;
        float farStrength = 0f;
        float nearStrength = 0f;
        int movementSamples = 0;
        bool paused = false;
        bool capturedFar = false;
        bool caughtUp = false;
        float firstVisibleSpeed = 0f;
        int belowThresholdSamples = 0;
        byte peakVertexAlpha = 0;
        try
        {
            Application.runInBackground = true;
            Time.timeScale = 1f;
            if (controller.IsActive) controller.Retreat();
            await Wait(() => controller.CanEnter, 3f);
            upgrades.pursuitMaxSpeed = 4.8f;
            upgrades.pursuitAcceleration = 1.8f;
            Require(controller.Enter(0), "Pursuit entry failed.");
            await Task.Delay(150);
            Require(controller.State == PursuitState.Entering && !renderer.enabled, "Wind must stay hidden in the intro.");
            await Wait(() => controller.State == PursuitState.Chasing, 7f);
            var battle = Get<BattleSpawnData>(controller, "currentBattle");
            float started = Time.realtimeSinceStartup;
            float previousX = 0f;
            bool havePreviousX = false;
            while (Time.realtimeSinceStartup - started < 22f)
            {
                KeepAlive(battle);
                var motor = controller.Motor;
                if (firstVisibleSpeed == 0f)
                {
                    float progress = Mathf.InverseLerp(controller.Definition.CruiseSpeed,
                        controller.Definition.BurstSpeed, motor.PlayerSpeed);
                    if (progress <= Get<float>(wind, "windStartSpeedProgress"))
                    {
                        Require(!renderer.enabled && wind.Strength == 0f, "Wind appeared below its speed threshold.");
                        belowThresholdSamples++;
                    }
                    else if (renderer.enabled && wind.Strength > .001f) firstVisibleSpeed = motor.PlayerSpeed;
                }
                peakGap = Mathf.Max(peakGap, motor.Gap);
                peakStrength = Mathf.Max(peakStrength, wind.Strength);
                peakCount = Mathf.Max(peakCount, wind.VisibleStreakCount);
                if (renderer.enabled && wind.VisibleStreakCount > 0)
                {
                    foreach (var color in filter.sharedMesh.colors32)
                        if (color.a > peakVertexAlpha) peakVertexAlpha = color.a;
                    float x = filter.sharedMesh.vertices[0].x;
                    if (havePreviousX && x < previousX) movementSamples++;
                    previousX = x;
                    havePreviousX = true;
                }
                if (!paused && motor.Gap > 5.8f && wind.Strength > .15f)
                {
                    Time.timeScale = 0f;
                    // Time.deltaTime changes on the next frame after assigning timeScale.
                    await Task.Delay(60);
                    var before = filter.sharedMesh.vertices;
                    var beforeColors = filter.sharedMesh.colors32;
                    float frozenStrength = wind.Strength;
                    await Task.Delay(220);
                    var after = filter.sharedMesh.vertices;
                    var afterColors = filter.sharedMesh.colors32;
                    for (int i = 0; i < before.Length; i++)
                        Require(before[i] == after[i] && beforeColors[i].Equals(afterColors[i]), "Wind moved during pause.");
                    Require(wind.Strength == frozenStrength, "Wind intensity changed during pause.");
                    paused = true;
                    Time.timeScale = 1f;
                }
                if (!capturedFar && motor.Gap > 6.8f && wind.Strength > .25f)
                {
                    farStrength = wind.Strength;
                    ScreenCapture.CaptureScreenshot(Path.Combine(folder, "Far-Gap.png"));
                    capturedFar = true;
                }
                if (capturedFar && motor.Gap <= motor.FollowDistance + .1f &&
                    !motor.IsEnemyBursting && wind.Strength < farStrength * .5f)
                {
                    nearStrength = wind.Strength;
                    caughtUp = true;
                    ScreenCapture.CaptureScreenshot(Path.Combine(folder, "Caught-Up.png"));
                    break;
                }
                Require(controller.State == PursuitState.Chasing, "Pursuit ended before the wind review completed.");
                await Task.Delay(20);
            }
            Require(capturedFar && caughtUp, "Natural burst and catch-up were not observed.");
            Require(paused && movementSamples > 3, "Pause or leftward movement was not observed.");
            Require(Mathf.Abs(camera.orthographicSize - originalSize) < .0001f, "Wind changed camera framing.");
            await Task.Delay(100);
            Time.timeScale = 0f;
            controller.Retreat();
            await Task.Delay(80);
            Require(!renderer.enabled && wind.VisibleStreakCount == 0, "Retreat left wind on screen while paused.");
            Time.timeScale = 1f;
            await Wait(() => controller.CanEnter, 3f);
            Require(controller.Enter(1), "Smoke convoy re-entry failed.");
            await Task.Delay(100);
            Require(!renderer.enabled && wind.Strength == 0f, "Wind leaked into the next intro.");
            controller.Retreat();
            Require(errors.Count == 0, string.Join("\n", errors));
            Require(belowThresholdSamples > 0 && firstVisibleSpeed > controller.Definition.CruiseSpeed,
                "Delayed speed threshold was not observed.");
            return new { peakGap, peakStrength, peakCount, farStrength, nearStrength, movementSamples,
                firstVisibleSpeed, belowThresholdSamples, peakVertexAlpha,
                introHidden = true, pauseFrozen = paused, retreatCleared = true, repeatedEntryClean = true,
                cameraPreserved = true, newErrors = errors, screenshots = folder };
        }
        finally
        {
            if (controller.IsActive) controller.Retreat();
            upgrades.pursuitMaxSpeed = originalMaximum;
            upgrades.pursuitAcceleration = originalAcceleration;
            foreach (var currency in currencies)
                bank.AddCurrency(currency.Key, currency.Value - bank.GetCurrency(currency.Key));
            Time.timeScale = originalScale;
            Application.runInBackground = originalBackground;
            Application.logMessageReceived -= logger;
        }
    }

    public static async Task<object> ReviewResult()
    {
        Require(EditorApplication.isPlaying && !EditorApplication.isPaused, "Unpaused Play Mode required.");
        var controller = GameObject.Find("BountyPursuit").GetComponent<BountyPursuitController>();
        var wind = GameObject.Find("BountyPursuit/RushWindEffect").GetComponent<PursuitRushWindEffect>();
        var upgrades = Get<ShipUpgradeManager>(controller.Motor, "upgradeManager").MainShipUpgradeData;
        float originalMaximum = upgrades.pursuitMaxSpeed;
        float originalAcceleration = upgrades.pursuitAcceleration;
        float originalScale = Time.timeScale;
        bool originalBackground = Application.runInBackground;
        try
        {
            Application.runInBackground = true;
            Time.timeScale = 1f;
            if (controller.IsActive) controller.Retreat();
            await Wait(() => controller.CanEnter, 3f);
            upgrades.pursuitMaxSpeed = 4.8f;
            upgrades.pursuitAcceleration = 1.8f;
            Require(controller.Enter(0), "Pursuit entry failed.");
            await Wait(() => controller.State == PursuitState.Chasing, 7f);
            var battle = Get<BattleSpawnData>(controller, "currentBattle");
            float deadline = Time.realtimeSinceStartup + 12f;
            while (wind.Strength < .2f)
            {
                KeepAlive(battle);
                Require(Time.realtimeSinceStartup < deadline, "Active rush wind was not observed.");
                await Task.Delay(20);
            }
            float before = wind.Strength;
            Get<BattleManager>(controller, "battleManager").EndPursuit(false);
            Require(controller.State == PursuitState.Result, "Expected the existing result flow.");
            await Task.Delay(450);
            Require(wind.Strength == 0f && !wind.GetComponent<MeshRenderer>().enabled,
                "Result braking left wind visible.");
            await Wait(() => controller.State == PursuitState.Inactive, 3f);
            Require(!wind.GetComponent<MeshRenderer>().enabled, "Wind leaked into normal sailing.");
            return new { beforeResultStrength = before, resultFadeCleared = true, normalSailingHidden = true };
        }
        finally
        {
            if (controller.IsActive) controller.Retreat();
            upgrades.pursuitMaxSpeed = originalMaximum;
            upgrades.pursuitAcceleration = originalAcceleration;
            Time.timeScale = originalScale;
            Application.runInBackground = originalBackground;
        }
    }

    private static void KeepAlive(BattleSpawnData battle)
    {
        battle.MainShip.GetCompo<EntityHealth>().ResetHealth(1f);
        foreach (Ship ship in battle.EscortShips) ship.GetCompo<EntityHealth>().ResetHealth(1f);
        foreach (Enemy enemy in battle.EnemySpawnData.Enemies) enemy.GetCompo<EntityHealth>().ResetHealth(1f);
    }

    private static async Task Wait(Func<bool> condition, float timeout)
    {
        float end = Time.realtimeSinceStartup + timeout;
        while (!condition())
        {
            if (Time.realtimeSinceStartup >= end) throw new TimeoutException("Pursuit state transition timed out.");
            await Task.Delay(20);
        }
    }
}

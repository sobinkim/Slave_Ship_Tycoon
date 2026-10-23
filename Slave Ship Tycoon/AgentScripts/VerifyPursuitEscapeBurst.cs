using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Threading.Tasks;
using UnityEngine;
using SB.Core;
using SB.Scripts;
using SB.Scripts.Bounty;

public static class VerifyPursuitEscapeBurst
{
    private const BindingFlags Flags = BindingFlags.Instance | BindingFlags.NonPublic;
    private static T Get<T>(object owner, string name) => (T)owner.GetType().GetField(name, Flags).GetValue(owner);
    private static void Check(bool value, string message) { if(!value) throw new Exception(message); }
    private static async Task Wait(Func<bool> condition, float timeout, string message)
    {
        float end = Time.realtimeSinceStartup + timeout;
        while(!condition()) { Check(Time.realtimeSinceStartup < end, message); await Task.Delay(20); }
    }
    private static void Capture(string name)
    {
        string folder = Path.GetFullPath("Temp/PursuitEscapeBurst");
        Directory.CreateDirectory(folder);
        ScreenCapture.CaptureScreenshot(Path.Combine(folder, name + ".png"));
    }
    public static async Task<object> Run()
    {
        var controller = UnityEngine.Object.FindFirstObjectByType<BountyPursuitController>();
        var environment = UnityEngine.Object.FindFirstObjectByType<BountyNightEnvironment>();
        if(controller.IsActive) controller.ReturnToFarming();
        await Task.Delay(100);
        var errors = new List<string>();
        Application.LogCallback logger = (message, trace, type) => { if(type == LogType.Exception || type == LogType.Error) errors.Add(message); };
        Application.logMessageReceived += logger;
        float oldTimeScale = Time.timeScale;
        try
        {
            Check(controller.Enter(0), "Basic convoy entry failed.");
            await Wait(() => controller.State == PursuitState.Chasing, 4f, "Chase did not begin.");
            float start = Time.time, escapeLimit = controller.Definition.EscapeSeconds, zoom = Camera.main.orthographicSize;
            var target = Get<Enemy>(controller, "target");
            var main = target.GetComponent<ShipBuoyancy>();
            ShipBuoyancy escort = null;
            ShipBuoyancy leadEscort = null;
            var logicalPositions = new Dictionary<Ship, Vector3>();
            foreach(var buoy in UnityEngine.Object.FindObjectsByType<ShipBuoyancy>(FindObjectsSortMode.None))
            {
                var ship = Get<Ship>(buoy, "owner");
                logicalPositions.Add(ship, ship.transform.position);
                if(ship is Enemy && ship != target && ship.myShipData.SpawnSlot.x == 0) escort = buoy;
                if(ship is Enemy && ship != target && ship.myShipData.SpawnSlot.y == target.myShipData.SpawnSlot.y &&
                    ship.myShipData.SpawnSlot.x > target.myShipData.SpawnSlot.x) leadEscort = buoy;
            }
            Check(escort != null, "Reference escort missing.");
            float firstBurstAt = -1f, responseAt = -1f, maximumAdvance = 0f, maximumFlow = 0f, previousAdvance = 0f;
            float nextCooldown = 0f;
            bool paused = false, peakCaptured = false, responseCaptured = false, recovered = false;
            while(Time.time - start < 10f)
            {
                Check(controller.State == PursuitState.Chasing, "Battle ended during burst review.");
                float strength = Get<float>(environment, "escapeBurstStrength");
                float response = Get<float>(environment, "responseBurstStrength");
                float advance = Get<float>(main, "sailingOffsetX") - Get<float>(escort, "sailingOffsetX");
                maximumAdvance = Mathf.Max(maximumAdvance, advance);
                maximumFlow = Mathf.Max(maximumFlow, Get<float>(environment, "currentFlowSpeed"));
                Check(Mathf.Abs(advance - previousAdvance) < .1f, "Burst offset jumped.");
                previousAdvance = advance;
                if(leadEscort != null)
                    Check(Mathf.Abs(Get<float>(leadEscort, "sailingOffsetX") - Get<float>(main, "sailingOffsetX") +
                        Get<float>(environment, "enemyPresentationInset")) < .005f, "Main pirate caught its leading escort.");
                foreach(var entry in logicalPositions)
                    if(entry.Key != null && !entry.Key.IsDead) Check(Vector3.Distance(entry.Value, entry.Key.transform.position) < .001f, "Burst moved a combat slot.");
                if(firstBurstAt < 0f && strength > .02f) firstBurstAt = Time.time - start;
                if(responseAt < 0f && response > .02f) responseAt = Time.time - start;
                if(Time.time - start > 4f && firstBurstAt < 0f) Capture("before");
                if(strength > .97f && !peakCaptured) { Capture("main-accelerating"); peakCaptured = true; }
                if(response > .97f && !responseCaptured) { Capture("player-responding"); responseCaptured = true; }
                if(strength > .5f && !paused)
                {
                    float elapsed = Get<float>(environment, "burstElapsed");
                    Time.timeScale = 0f;
                    await Task.Delay(200);
                    Check(Mathf.Approximately(elapsed, Get<float>(environment, "burstElapsed")), "Burst advanced during pause.");
                    Time.timeScale = oldTimeScale;
                    paused = true;
                }
                if(peakCaptured && !Get<bool>(environment, "burstActive") && !recovered)
                {
                    Check(Mathf.Abs(advance) < .005f, "Main pirate did not recover its baseline gap.");
                    nextCooldown = Get<float>(environment, "burstCooldown");
                    Check(nextCooldown >= 8f && nextCooldown <= 12f, "Next burst interval out of range.");
                    Capture("recovered");
                    recovered = true;
                }
                await Task.Delay(40);
            }
            Check(firstBurstAt >= 4.4f && firstBurstAt < 4.9f, "First burst timing mismatch.");
            Check(responseAt - firstBurstAt > .25f && responseAt - firstBurstAt < .6f, "Player response did not lag the pirate.");
            Check(maximumAdvance > .43f && maximumAdvance <= .451f, "Main pirate burst distance mismatch.");
            Check(maximumFlow > 4.4f && maximumFlow < 4.6f, "Response sea speed mismatch.");
            Check(peakCaptured && responseCaptured && recovered && paused, "Missing burst phase.");
            Check(Mathf.Approximately(controller.Definition.EscapeSeconds, escapeLimit), "Escape duration changed.");
            controller.Retreat();
            await Task.Delay(150);
            Check(Get<float>(environment, "escapeBurstStrength") == 0f && Get<float>(environment, "responseBurstStrength") == 0f, "Retreat leaked burst values.");

            Check(controller.Enter(1), "Smoke convoy entry failed.");
            await Wait(() => controller.State == PursuitState.Chasing, 4f, "Smoke convoy did not start.");
            await Wait(() => Get<float>(environment, "escapeBurstStrength") > .6f, 7f, "Smoke convoy never burst.");
            typeof(BountyPursuitController).GetField("<ElapsedSeconds>k__BackingField", Flags).SetValue(controller, controller.Definition.EscapeSeconds - .05f);
            await Wait(() => controller.State == PursuitState.Result, 1f, "Timeout during burst did not finish.");
            Check(!Get<bool>(environment, "isChasing"), "Result kept scheduling bursts.");
            controller.Retry();
            await Wait(() => controller.State == PursuitState.Chasing, 4f, "Retry did not start.");
            Check(Get<float>(environment, "escapeBurstStrength") == 0f, "Retry retained old burst.");
            await Wait(() => Get<float>(environment, "escapeBurstStrength") > .6f, 7f, "Retry burst never started.");
            Get<Enemy>(controller, "target").GetCompo<EntityHealth>().ApplyDamage(1000000f);
            await Wait(() => controller.State == PursuitState.Result, 1f, "Target kill during burst did not finish.");
            Check(controller.Result == PursuitResult.Success, "Burst target kill was not a success.");
            await Wait(() => !controller.IsActive, 3f, "Success did not return to farming.");
            Check(Get<float>(environment, "escapeBurstStrength") == 0f && Get<float>(environment, "responseBurstStrength") == 0f, "Return leaked burst values.");
            Check(Mathf.Approximately(zoom, Camera.main.orthographicSize), "Camera zoom changed.");
            Check(errors.Count == 0, string.Join(" | ", errors));
            return new { firstBurstAt, responseDelay = responseAt - firstBurstAt, maximumAdvance, maximumFlow, nextCooldown,
                pausePassed = paused, retreatPassed = true, timeoutRetryPassed = true, successPassed = true, escapeLimit, errors };
        }
        finally
        {
            Time.timeScale = oldTimeScale;
            if(controller.IsActive) controller.ReturnToFarming();
            Application.logMessageReceived -= logger;
        }
    }
}

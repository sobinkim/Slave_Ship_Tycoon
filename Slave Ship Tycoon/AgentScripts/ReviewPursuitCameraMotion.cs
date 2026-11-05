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

public static class ReviewPursuitCameraMotion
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
        var pursuit = GameObject.Find("BountyPursuit").GetComponent<BountyPursuitController>();
        var motion = GameObject.Find("BountyPursuit/CameraMotion").GetComponent<PursuitCameraMotion>();
        var effects = Get<CameraImpactShake>(motion, "cameraEffects");
        var camera = effects.GetComponent<Camera>();
        var intro = Get<BountyPursuitIntro>(pursuit, "introduction");
        var bank = Get<CurrencyManager>(pursuit, "currencyManager");
        var upgrades = Get<ShipUpgradeManager>(pursuit.Motor, "upgradeManager").MainShipUpgradeData;
        float oldMaximum = upgrades.pursuitMaxSpeed;
        float oldAcceleration = upgrades.pursuitAcceleration;
        float oldScale = Time.timeScale;
        bool oldBackground = Application.runInBackground;
        bool motionWasEnabled = motion.enabled;
        var currencies = new Dictionary<CurrencyType, long>();
        foreach (CurrencyType type in Enum.GetValues(typeof(CurrencyType))) currencies[type] = bank.GetCurrency(type);
        string folder = Path.GetFullPath("Artifacts/PursuitCameraMotion/VisualTuned");
        Directory.CreateDirectory(folder);
        var errors = new List<string>();
        var samples = new List<object>();
        Application.LogCallback logger = (message, stack, type) => {
            if ((type == LogType.Error || type == LogType.Exception) && !message.Contains("MerchantLedger needs an icon."))
                errors.Add(message);
        };
        Application.logMessageReceived += logger;
        try
        {
            Time.timeScale = 1f;
            Application.runInBackground = true;
            motion.enabled = true;
            if (pursuit.IsActive) pursuit.Retreat();
            await Wait(() => pursuit.CanEnter, 3f);
            Vector3 baseLocal = StableLocal(camera, effects);
            Quaternion rotation = camera.transform.localRotation;
            float size = camera.orthographicSize;
            Transform parent = camera.transform.parent;
            upgrades.pursuitMaxSpeed = 4.8f;
            upgrades.pursuitAcceleration = 1.8f;
            Require(pursuit.Enter(0), "Pursuit entry failed.");
            await Task.Delay(180);
            Require(motion.Offset == Vector2.zero && effects.PursuitOffset == Vector2.zero, "Motion leaked into the intro.");
            await Wait(() => pursuit.State == PursuitState.Chasing, 7f);
            var battle = Get<BattleSpawnData>(pursuit, "currentBattle");
            float start = Time.realtimeSinceStartup;
            float peakLag = 0f, peakPulse = 0f, maximumDrift = 0f;
            int impactSamples = 0;
            bool paused = false, captured = false, caughtUp = false;
            while (Time.realtimeSinceStartup - start < 22f)
            {
                KeepAlive(battle);
                float lag = -effects.PursuitOffset.x;
                peakLag = Mathf.Max(peakLag, lag);
                peakPulse = Mathf.Max(peakPulse, Mathf.Abs(effects.PursuitOffset.y));
                float drift = Vector3.Distance(StableLocal(camera, effects), baseLocal);
                maximumDrift = Mathf.Max(maximumDrift, drift);
                Require(drift < .0001f, "Camera offsets accumulated drift.");
                Require(Mathf.Abs(camera.orthographicSize - size) < .00001f && camera.transform.parent == parent &&
                    Quaternion.Angle(camera.transform.localRotation, rotation) < .001f, "Camera framing or hierarchy changed.");
                Require(lag <= Get<float>(motion, "maximumLagDistance") + .0001f, "Lag exceeded its limit.");
                if (Get<Vector3>(effects, "lastLocalOffset").sqrMagnitude > .000001f) impactSamples++;
                samples.Add(new { time = Time.realtimeSinceStartup - start, gap = pursuit.Motor.Gap,
                    speed = pursuit.Motor.PlayerSpeed, x = effects.PursuitOffset.x, y = effects.PursuitOffset.y, drift });
                if (!paused && pursuit.Motor.Gap > 5.8f && lag > .06f)
                {
                    Bus<CameraShakeRequestedEvent>.Raise(new CameraShakeRequestedEvent(.04f, .35f));
                    await Task.Delay(40);
                    Time.timeScale = 0f;
                    await Task.Delay(60);
                    Vector3 frozen = camera.transform.localPosition;
                    Vector2 frozenOffset = motion.Offset;
                    await Task.Delay(200);
                    Require(camera.transform.localPosition == frozen && motion.Offset == frozenOffset,
                        "Camera moved during pause with an active impact.");
                    motion.enabled = false;
                    Require(effects.PursuitOffset == Vector2.zero &&
                        Vector3.Distance(StableLocal(camera, effects), baseLocal) < .0001f,
                        "Disabling pursuit motion did not remove its offset.");
                    motion.enabled = true;
                    Time.timeScale = 1f;
                    paused = true;
                }
                if (!captured && pursuit.Motor.Gap > 6.8f && lag > .08f)
                {
                    ScreenCapture.CaptureScreenshot(Path.Combine(folder, "High-Speed.png"));
                    captured = true;
                }
                if (captured && pursuit.Motor.Gap <= pursuit.Motor.FollowDistance + .1f &&
                    Mathf.Abs(effects.PursuitOffset.x) < .02f)
                {
                    caughtUp = true;
                    ScreenCapture.CaptureScreenshot(Path.Combine(folder, "Caught-Up.png"));
                    break;
                }
                Require(pursuit.State == PursuitState.Chasing, "Pursuit ended before camera review completed.");
                await Task.Delay(15);
            }
            Require(captured && caughtUp && paused && peakPulse > .015f && peakLag > .55f,
                "Natural acceleration, lag, short pulse, catch-up or pause was not observed.");
            // Wait for another real acceleration, then test result -> retry before the offset settles.
            float deadline = Time.realtimeSinceStartup + 9f;
            while (-effects.PursuitOffset.x < .05f)
            {
                KeepAlive(battle);
                Require(Time.realtimeSinceStartup < deadline, "A second acceleration was not observed.");
                await Task.Delay(20);
            }
            Get<BattleManager>(pursuit, "battleManager").EndPursuit(false);
            float resultStartLag = Mathf.Abs(effects.PursuitOffset.x);
            await Task.Delay(300);
            Require(Mathf.Abs(effects.PursuitOffset.x) < resultStartLag, "Result camera did not ease back.");
            pursuit.Retry();
            Require(pursuit.State == PursuitState.Entering && effects.PursuitOffset == Vector2.zero,
                "Retry retained the previous camera offset.");
            Vector3 capturedOrigin = Get<Vector3>(intro, "cameraPosition");
            Require(Vector3.Distance(capturedOrigin, camera.transform.parent.TransformPoint(baseLocal)) < .0001f,
                "Retry captured a displaced camera origin.");
            await Task.Delay(120);
            Time.timeScale = 0f;
            pursuit.Retreat();
            Require(motion.Offset == Vector2.zero && effects.PursuitOffset == Vector2.zero &&
                Vector3.Distance(StableLocal(camera, effects), baseLocal) < .0001f,
                "Retreat while paused did not restore the camera.");
            Require(errors.Count == 0, string.Join("\n", errors));
            var result = new { peakLag, peakPulse, maximumDrift, impactSamples, sampleCount = samples.Count,
                naturalCatchUp = caughtUp, pauseWithImpactFrozen = paused, componentDisableClean = true,
                resultEaseOut = true, retryOriginClean = true, pausedRetreatRestored = true,
                cameraSize = size, framingPreserved = true, newErrors = errors, screenshots = folder };
            File.WriteAllText(Path.Combine(folder, "Review-Report.json"),
                Newtonsoft.Json.JsonConvert.SerializeObject(new { result, samples }, Newtonsoft.Json.Formatting.Indented));
            return result;
        }
        finally
        {
            if (pursuit.IsActive) pursuit.Retreat();
            motion.enabled = motionWasEnabled;
            upgrades.pursuitMaxSpeed = oldMaximum;
            upgrades.pursuitAcceleration = oldAcceleration;
            foreach (var balance in currencies) bank.AddCurrency(balance.Key, balance.Value - bank.GetCurrency(balance.Key));
            Time.timeScale = oldScale;
            Application.runInBackground = oldBackground;
            Application.logMessageReceived -= logger;
        }
    }

    private static Vector3 StableLocal(Camera camera, CameraImpactShake effects) =>
        camera.transform.localPosition - Get<Vector3>(effects, "lastLocalOffset") - (Vector3)effects.PursuitOffset;

    private static void KeepAlive(BattleSpawnData battle)
    {
        battle.MainShip.GetCompo<EntityHealth>().ResetHealth(1f);
        foreach (Ship ship in battle.EscortShips) ship.GetCompo<EntityHealth>().ResetHealth(1f);
        foreach (Enemy enemy in battle.EnemySpawnData.Enemies) enemy.GetCompo<EntityHealth>().ResetHealth(1f);
    }

    private static async Task Wait(Func<bool> condition, float timeout)
    {
        float deadline = Time.realtimeSinceStartup + timeout;
        while (!condition())
        {
            Require(Time.realtimeSinceStartup < deadline, "Pursuit transition timed out.");
            await Task.Delay(20);
        }
    }
}

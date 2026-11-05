using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Threading.Tasks;
using SB.Core;
using SB.Scripts;
using SB.Scripts.Bounty;
using SB.Scripts.Currency;
using UnityEditor;
using UnityEngine;

public static class CapturePursuitCameraCandidates
{
    private const BindingFlags Fields = BindingFlags.Instance | BindingFlags.NonPublic;
    private static T Get<T>(object owner, string name) => (T)owner.GetType().GetField(name, Fields).GetValue(owner);
    private static readonly string[] Settings = {
        "highSpeedLagDistance", "accelerationLagDistance", "maximumLagDistance", "lagResponseSeconds",
        "fullSpeedProgress", "pulseDistance", "pulseSeconds", "pulseFrequency"
    };

    public static async Task<object> Run(bool previewOnly = false)
    {
        if (!EditorApplication.isPlaying || EditorApplication.isPaused) throw new InvalidOperationException("Unpaused Play Mode required.");
        var pursuit = GameObject.Find("BountyPursuit").GetComponent<BountyPursuitController>();
        var motion = GameObject.Find("BountyPursuit/CameraMotion").GetComponent<PursuitCameraMotion>();
        var effects = Get<SB.Scripts.Visual.CameraImpactShake>(motion, "cameraEffects");
        var camera = effects.GetComponent<Camera>();
        var bank = Get<CurrencyManager>(pursuit, "currencyManager");
        float oldScale = Time.timeScale;
        bool oldBackground = Application.runInBackground;
        var original = new float[Settings.Length];
        for (int i = 0; i < Settings.Length; i++) original[i] = Get<float>(motion, Settings[i]);
        var balances = new Dictionary<CurrencyType, long>();
        foreach (CurrencyType type in Enum.GetValues(typeof(CurrencyType))) balances[type] = bank.GetCurrency(type);
        string folder = Path.GetFullPath(previewOnly ? "Artifacts/PursuitCameraMotion/FinalPreview" : "Artifacts/PursuitCameraMotion/VisualReview");
        Directory.CreateDirectory(folder);
        var profiles = new List<object>();
        var errors = new List<string>();
        Application.LogCallback logger = (message, stack, type) => {
            if ((type == LogType.Error || type == LogType.Exception) && !message.Contains("MerchantLedger needs an icon.")) errors.Add(message);
        };
        Application.logMessageReceived += logger;
        try
        {
            Application.runInBackground = true;
            string[] names = { "A-Current", "B-Strong", "C-Balanced" };
            float[][] values = {
                original,
                new float[] { .85f, 1f, 1.1f, .06f, .65f, .1f, .38f, 4.5f },
                new float[] { .7f, .7f, .95f, .08f, .5f, .075f, .35f, 5f }
            };
            if (previewOnly)
            {
                names = new string[] { "Final" };
                values = new float[][] { original };
            }
            for (int profile = 0; profile < names.Length; profile++)
            {
                Time.timeScale = 1f;
                if (pursuit.IsActive) pursuit.Retreat();
                await Wait(() => pursuit.CanEnter, 3f);
                for (int i = 0; i < Settings.Length; i++) motion.GetType().GetField(Settings[i], Fields).SetValue(motion, values[profile][i]);
                string profileFolder = Path.Combine(folder, names[profile]);
                Directory.CreateDirectory(profileFolder);
                if (!pursuit.Enter(0)) throw new InvalidOperationException("Pursuit entry failed.");
                var battle = Get<BattleSpawnData>(pursuit, "currentBattle");
                Time.timeScale = 2f;
                double deadline = EditorApplication.timeSinceStartup + 12f;
                while (pursuit.State == PursuitState.Entering || pursuit.ElapsedSeconds < 5.4f)
                {
                    KeepAlive(battle);
                    if (EditorApplication.timeSinceStartup >= deadline) throw new TimeoutException("Pursuit did not reach the visual review.");
                    await Task.Delay(10);
                }
                Time.timeScale = 1f;
                float[] captureTimes = { 5.75f, 6.1f, 6.3f, 6.5f, 6.75f, 7.1f, 7.6f, 8.2f };
                if (previewOnly)
                {
                    captureTimes = new float[40];
                    for (int i = 0; i < captureTimes.Length; i++) captureTimes[i] = 5.65f + i * .08f;
                }
                var frames = new List<object>();
                float peakLag = 0f, peakPulse = 0f;
                for (int frame = 0; frame < captureTimes.Length; frame++)
                {
                    while (pursuit.ElapsedSeconds < captureTimes[frame])
                    {
                        KeepAlive(battle);
                        peakLag = Mathf.Max(peakLag, -motion.Offset.x);
                        peakPulse = Mathf.Max(peakPulse, Mathf.Abs(motion.Offset.y));
                        await Task.Delay(10);
                    }
                    string file = frame.ToString("00") + ".png";
                    ScreenCapture.CaptureScreenshot(Path.Combine(profileFolder, file));
                    frames.Add(new { file, time = pursuit.ElapsedSeconds, speed = pursuit.Motor.PlayerSpeed,
                        gap = pursuit.Motor.Gap, cameraX = motion.Offset.x, cameraY = motion.Offset.y,
                        playerViewportX = camera.WorldToViewportPoint(battle.MainShip.transform.position).x });
                    await Task.Delay(30);
                }
                profiles.Add(new { name = names[profile], settings = values[profile], peakLag, peakPulse, frames });
                pursuit.Retreat();
            }
            File.WriteAllText(Path.Combine(folder, "Profiles.json"),
                Newtonsoft.Json.JsonConvert.SerializeObject(new { settings = Settings, profiles, errors }, Newtonsoft.Json.Formatting.Indented));
            return new { folder, profiles = profiles.Count, framesPerProfile = previewOnly ? 40 : 8, errors };
        }
        finally
        {
            if (pursuit.IsActive) pursuit.Retreat();
            for (int i = 0; i < Settings.Length; i++) motion.GetType().GetField(Settings[i], Fields).SetValue(motion, original[i]);
            foreach (var balance in balances) bank.AddCurrency(balance.Key, balance.Value - bank.GetCurrency(balance.Key));
            Time.timeScale = oldScale;
            Application.runInBackground = oldBackground;
            Application.logMessageReceived -= logger;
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
        double end = EditorApplication.timeSinceStartup + timeout;
        while (!condition())
        {
            if (EditorApplication.timeSinceStartup >= end) throw new TimeoutException("Pursuit transition timed out.");
            await Task.Delay(10);
        }
    }
}

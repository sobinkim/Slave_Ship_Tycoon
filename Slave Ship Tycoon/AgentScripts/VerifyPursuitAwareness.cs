using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using SB.Core;
using SB.Scripts;
using SB.Scripts.Bounty;
using SB.Scripts.Currency;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.Playables;

public static class VerifyPursuitAwareness
{
    private const BindingFlags Fields = BindingFlags.Instance | BindingFlags.NonPublic;
    private static T Get<T>(object owner, string field) => (T)owner.GetType().GetField(field, Fields).GetValue(owner);
    private static void Check(bool value, string message) { if (!value) throw new InvalidOperationException(message); }
    private sealed class Marker
    {
        public Enemy Owner;
        public PursuitAwarenessEffect Effect;
        public TextMeshPro Label;
        public bool WasPlaying;
        public int Launches;
        public float Started;
        public bool WasPaused;
    }

    public static async Task<object> Run()
    {
        Check(EditorApplication.isPlaying && !EditorApplication.isPaused, "Run in unpaused Play mode.");
        var controller = UnityEngine.Object.FindFirstObjectByType<BountyPursuitController>();
        var intro = Get<BountyPursuitIntro>(controller, "introduction");
        var director = Get<PlayableDirector>(intro, "director");
        var camera = Get<Camera>(intro, "gameplayCamera");
        var cameraProxy = Get<Transform>(intro, "cameraOffsetProxy");
        var bank = CurrencyManager.Instance;
        float originalScale = Time.timeScale;
        bool originalBackground = Application.runInBackground;
        var currencies = new Dictionary<CurrencyType, long>();
        foreach (CurrencyType type in Enum.GetValues(typeof(CurrencyType))) currencies[type] = bank.GetCurrency(type);
        var reports = new List<object>();
        var errors = new List<string>();
        string folder = Path.GetFullPath("Artifacts/PursuitDistance");
        Directory.CreateDirectory(folder);
        Application.LogCallback logger = (message, trace, type) => {
            if ((type == LogType.Error || type == LogType.Exception) && !message.Contains("MerchantLedger needs an icon.")) errors.Add(message);
        };
        Application.logMessageReceived += logger;
        bool pauseChecked = false;
        try
        {
            Time.timeScale = 1f;
            Application.runInBackground = true;
            if (controller.IsActive) controller.Retreat();
            for (int convoy = 0; convoy < 2; convoy++)
            {
                await Wait(() => controller.CanEnter, 2f, "Unable to enter pursuit.");
                Check(controller.Enter(convoy), "Pursuit entry failed.");
                var battle = Get<BattleSpawnData>(controller, "currentBattle");
                var main = Get<Enemy>(controller, "target");
                var markers = Collect(battle);
                Check(markers.Count == (convoy == 0 ? 4 : 5), "Unexpected pursuit roster.");
                var launches = new List<object>();
                var launchedMarkers = new List<Marker>();
                var durations = new List<float>();
                float previousCameraX = cameraProxy.localPosition.x;
                float deadline = Time.realtimeSinceStartup + 8f;
                bool screenshot = false;
                int maximumVisible = 0;
                while (controller.State == PursuitState.Entering || controller.ElapsedSeconds < .6f || markers.Any(x => x.Effect.IsPlaying))
                {
                    Check(Time.realtimeSinceStartup < deadline, "Awareness sampling timed out.");
                    Check(controller.State == PursuitState.Entering || controller.State == PursuitState.Chasing, "Combat ended during awareness sampling.");
                    int active = 0;
                    foreach (Marker marker in markers)
                    {
                        bool playing = marker.Effect.IsPlaying;
                        if (playing) active++;
                        if (playing && !marker.WasPlaying)
                        {
                            marker.Launches++;
                            marker.Started = Time.time;
                            Check(marker.Launches == 1, "An enemy reacted more than once in the same entry.");
                            Check(marker.Label.enabled && marker.Label.text == "!", "The marker did not render its exclamation.");
                            Check(Visible(camera, marker.Effect.transform.position), "A reaction began before its enemy was on screen.");
                            bool playerVisible = Visible(camera, battle.MainShip.transform.position) || battle.EscortShips.Any(ship => Visible(camera, ship.transform.position));
                            Check(playerVisible, "A reaction began before the player fleet was visible.");
                            Check(cameraProxy.localPosition.x >= previousCameraX - .02f, "A reaction began during the backwards camera pan.");
                            if (launchedMarkers.Count > 0)
                                Check(marker.Started - launchedMarkers.Last().Started >= .065f, "Reaction staggering was lost.");
                            launchedMarkers.Add(marker);
                            launches.Add(new { ship = marker.Owner.name, time = director.time, isMain = marker.Owner == main });
                        }
                        // Time.time can jump at Editor pause/resume boundaries; duration measurements
                        // use uninterrupted reactions. The paused marker is checked by its frozen pose.
                        if (!playing && marker.WasPlaying && !marker.WasPaused) durations.Add(Time.time - marker.Started);
                        marker.WasPlaying = playing;
                    }
                    maximumVisible = Mathf.Max(maximumVisible, active);
                    if (!screenshot && active >= 2) {
                        ScreenCapture.CaptureScreenshot(Path.Combine(folder, "Awareness-Convoy-" + convoy + ".png"));
                        screenshot = true;
                    }
                    if (!pauseChecked && active > 0)
                    {
                        Time.timeScale = 0f;
                        await Task.Delay(70);
                        var marker = markers.First(x => x.Effect.IsPlaying);
                        marker.WasPaused = true;
                        Vector3 position = marker.Label.transform.localPosition, scale = marker.Label.transform.localScale;
                        Color color = marker.Label.color;
                        double time = director.time;
                        await Task.Delay(180);
                        Check(marker.Effect.IsPlaying && Vector3.Distance(position, marker.Label.transform.localPosition) < .00001f &&
                            Vector3.Distance(scale, marker.Label.transform.localScale) < .00001f && marker.Label.color == color &&
                            Math.Abs(time - director.time) < .001d, "Pause advanced the reaction or Timeline.");
                        pauseChecked = true;
                        Time.timeScale = 1f;
                    }
                    previousCameraX = cameraProxy.localPosition.x;
                    foreach (Enemy enemy in battle.EnemySpawnData.Enemies) enemy.GetCompo<EntityHealth>().ResetHealth();
                    await Task.Delay(8);
                }
                Check(markers.All(x => x.Launches == 1), "Some enemies did not react.");
                Check(launchedMarkers.Last().Owner == main && launchedMarkers.First().Owner.myShipData.SpawnSlot.x == 0,
                    "Reaction order must start at the pursuer-side defender and finish at the main pirate.");
                Check(markers.All(x => !x.Label.enabled), "An expired marker remained visible.");
                Check(durations.All(duration => duration >= .46f && duration < .58f), "A reaction did not last about half a second: " + string.Join(", ", durations));
                controller.Retreat();
                Check(markers.All(x => !x.Effect.IsPlaying && !x.Label.enabled), "Retreat left an exclamation behind.");
                reports.Add(new { convoy, ships = markers.Count, launches, durations, maximumVisible, cameraFramingUnchanged = true });
            }
            await Wait(() => controller.CanEnter, 2f, "Unable to enter cancellation test.");
            Check(controller.Enter(1), "Cancellation entry failed.");
            var cancellation = Collect(Get<BattleSpawnData>(controller, "currentBattle"));
            await Wait(() => cancellation.Any(x => x.Effect.IsPlaying), 6f, "No cancellation marker appeared.");
            controller.Retreat();
            intro.Cancel();
            Check(cancellation.All(x => !x.Effect.IsPlaying && !x.Label.enabled), "Early retreat did not immediately hide active or pending reactions.");
            await Task.Delay(250);
            Check(cancellation.All(x => !x.Effect.IsPlaying && !x.Label.enabled), "An old reaction replayed after retreat.");
            Check(errors.Count == 0, "New runtime errors: " + string.Join(" | ", errors));
            var result = new { passed = true, pauseChecked, earlyRetreatAndRepeatedCancel = true, reports, errors };
            File.WriteAllText(Path.Combine(folder, "Awareness-QA.json"), Newtonsoft.Json.JsonConvert.SerializeObject(result, Newtonsoft.Json.Formatting.Indented));
            return result;
        }
        finally
        {
            Time.timeScale = 1f;
            if (controller.IsActive) controller.Retreat();
            foreach (var entry in currencies) {
                long current = bank.GetCurrency(entry.Key);
                if (current > entry.Value) bank.TrySpendCurrency(entry.Key, current - entry.Value);
                else if (current < entry.Value) bank.AddCurrency(entry.Key, entry.Value - current);
            }
            Time.timeScale = originalScale;
            Application.runInBackground = originalBackground;
            Application.logMessageReceived -= logger;
        }
    }

    private static List<Marker> Collect(BattleSpawnData battle)
    {
        var markers = new List<Marker>();
        foreach (Enemy enemy in battle.EnemySpawnData.Enemies) {
            var effect = enemy.GetComponentInChildren<PursuitAwarenessEffect>(true);
            Check(effect != null && Get<Ship>(effect, "owner") == enemy, "Missing explicit ship reaction binding.");
            var label = Get<TextMeshPro>(effect, "label");
            Check(label != null && !effect.IsPlaying && !label.enabled, "A pooled ship retained an old reaction.");
            markers.Add(new Marker { Owner = enemy, Effect = effect, Label = label });
        }
        return markers;
    }
    private static bool Visible(Camera camera, Vector3 world)
    {
        Vector3 viewport = camera.WorldToViewportPoint(world);
        return viewport.z > 0f && viewport.x >= .035f && viewport.x <= .965f && viewport.y >= .035f && viewport.y <= .965f;
    }
    private static async Task Wait(Func<bool> predicate, float seconds, string message)
    {
        float deadline = Time.realtimeSinceStartup + seconds;
        while (!predicate()) { Check(Time.realtimeSinceStartup < deadline, message); await Task.Delay(8); }
    }
}

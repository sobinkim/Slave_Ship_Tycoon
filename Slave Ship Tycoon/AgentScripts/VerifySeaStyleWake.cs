using System;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using SB.Scripts;
using UnityEditor;
using UnityEngine;

public static class VerifySeaStyleWake
{
    const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
    static void Check(bool value, string message) { if (!value) throw new InvalidOperationException(message); }
    public static async Task<string> DayPreview()
    {
        Check(Application.isPlaying, "Play Mode required");
        Application.runInBackground = true;
        Time.timeScale = 1;
        var pursuit = UnityEngine.Object.FindFirstObjectByType<SB.Scripts.Bounty.BountyPursuitController>();
        if (pursuit.IsActive) pursuit.ReturnToFarming();
        await Task.Delay(150);
        UnityEngine.Object.FindFirstObjectByType<SB.UI.Fleet.FleetToolkitScreen>()?.Close();
        var flow = UnityEngine.Object.FindFirstObjectByType<GameFlowManager>();
        UnityEngine.Object.FindFirstObjectByType<SeaCreatureSurvivalDirector>().StopEncounter();
        typeof(GameFlowManager).GetField("currentChapter", Private).SetValue(flow, 1);
        typeof(GameFlowManager).GetField("currentStage", Private).SetValue(flow, 1);
        flow.StartStage();
        // Keep the preview visible even if the short approach reaches combat during capture.
        var fleet = new System.Collections.Generic.List<Ship>();
        UnityEngine.Object.FindFirstObjectByType<StageSpawnManager>().CollectPlayerShips(fleet);
        var wakes = fleet.Where(s => !s.IsDead).SelectMany(s=>s.GetComponentsInChildren<ShipWakeEffect>()).ToArray();
        foreach (var wake in wakes) wake.SetSailingOverride(true);
        await Task.Delay(550);
        Check(wakes.Length > 0, "No day fleet");
        foreach (var wake in wakes)
        {
            var data = new SerializedObject(wake);
            var main = (SpriteRenderer)data.FindProperty("wakeRenderer").objectReferenceValue;
            Check(main.enabled && main.color.a > .1f, "Moving wake invisible");
            Check(main.size.x > 1.2f && main.size.y < .41f, "Wake dimensions changed");
            Check(AssetDatabase.GetAssetPath(main.sharedMaterial).EndsWith("/ShipSailingWake.mat"), "Night material leaked");
            var block = new MaterialPropertyBlock();
            main.GetPropertyBlock(block);
            Check(block.GetFloat("_WakeRole") == 0, "Bow role missing");
            var trails = data.FindProperty("trailingFoam");
            for (int i = 0; i < trails.arraySize; i++)
            {
                var foam = (SpriteRenderer)trails.GetArrayElementAtIndex(i).objectReferenceValue;
                foam.GetPropertyBlock(block);
                Check(block.GetFloat("_WakeRole") == 1, "Trailing wavelet role missing");
            }
        }
        Time.timeScale = 0;
        await Task.Delay(100); // Let the current frame finish with its already computed deltaTime.
        float clock = (float)typeof(ShipWakeEffect).GetField("foamTime", Private).GetValue(wakes[0]);
        await Task.Delay(180);
        Check(Mathf.Approximately(clock,(float)typeof(ShipWakeEffect).GetField("foamTime",Private).GetValue(wakes[0])), "Paused wake keeps flowing");
        return $"PASS: {wakes.Length} moving day wakes, original dimensions, day material restored, distinct bow/trail roles, scaled-time pause. Paused for day screenshot.";
    }

    public static async Task<string> StopAndResume()
    {
        Time.timeScale = 1;
        var director = UnityEngine.Object.FindFirstObjectByType<SeaCreatureSurvivalDirector>();
        foreach (var wake in UnityEngine.Object.FindObjectsByType<ShipWakeEffect>(FindObjectsSortMode.None)) wake.SetSailingOverride(false);
        var deadline = EditorApplication.timeSinceStartup + 12;
        while (director.Phase != SeaVoyagePhase.Combat && EditorApplication.timeSinceStartup < deadline) await Task.Delay(30);
        Check(director.Phase == SeaVoyagePhase.Combat,"No natural combat transition");
        await Task.Delay(550);
        var wakes = UnityEngine.Object.FindObjectsByType<ShipWakeEffect>(FindObjectsSortMode.None);
        foreach (var wake in wakes)
        {
            var data = new SerializedObject(wake);
            Check(!((SpriteRenderer)data.FindProperty("wakeRenderer").objectReferenceValue).enabled, "Wake remains in stationary combat");
        }
        var alive = wakes.Where(w=>!((Ship)new SerializedObject(w).FindProperty("owner").objectReferenceValue).IsDead).ToArray();
        foreach (var wake in alive) wake.SetSailingOverride(true);
        await Task.Delay(300);
        foreach (var wake in alive)
        {
            Check(wake.GetComponent<SpriteRenderer>().enabled,"Wake did not resume");
            wake.SetSailingOverride(false);
        }
        await Task.Delay(500);
        Check(wakes.All(w=>!w.GetComponent<SpriteRenderer>().enabled),"Wake did not fade a second time");
        Application.runInBackground = false;
        Time.timeScale = 1;
        return "PASS: natural sailing-to-combat fade, movement resumes wavelets, second stop fades; background execution restored.";
    }
}

using System;
using System.Linq;
using System.Threading.Tasks;
using SB.Scripts;
using UnityEditor;
using UnityEngine;

public static class StrengthenShipWake
{
    public static string Apply()
    {
        foreach (var path in new[] {
            "Assets/SB/Art/Materials/Sea/ShipSailingWake.mat",
            "Assets/SB/Content/Bounty/Materials/NightWake.mat" })
        {
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null || material.shader.name != "Fleet/Pursuit Wake")
                throw new InvalidOperationException("Unexpected wake material: " + path);
            material.SetColor("_CrestColor", new Color(.55f, .80f, .82f));
            material.SetColor("_FoamColor", new Color(.78f, .91f, .91f));
            material.SetFloat("_Opacity", .9f);
            material.SetFloat("_Thickness", .032f);
            material.SetFloat("_Breakup", .4f);
            EditorUtility.SetDirty(material);
        }
        AssetDatabase.SaveAssets();
        return "Updated only the day/night wake materials: opacity .9, thickness .032, breakup .4, brighter sea-colored crests.";
    }

    public static async Task<string> MovingDayPreview()
    {
        if (!Application.isPlaying) throw new InvalidOperationException("Play Mode required.");
        Application.runInBackground = true;
        Time.timeScale = 1f;
        var pursuit = UnityEngine.Object.FindFirstObjectByType<SB.Scripts.Bounty.BountyPursuitController>();
        if (pursuit.IsActive) pursuit.ReturnToFarming();
        UnityEngine.Object.FindFirstObjectByType<GameFlowManager>().StartStage();
        await Task.Delay(4000);
        var wakes = UnityEngine.Object.FindObjectsByType<ShipWakeEffect>(FindObjectsSortMode.None);
        foreach (var wake in wakes) wake.SetSailingOverride(true);
        await Task.Delay(450);
        Time.timeScale = 0f;
        await Task.Delay(100);
        return $"Day moving-water preview paused with {wakes.Length} wakes. Restore their sailing overrides after capture.";
    }

    public static string RestoreDayMovement()
    {
        foreach (var wake in UnityEngine.Object.FindObjectsByType<ShipWakeEffect>(FindObjectsSortMode.None))
            wake.SetSailingOverride(false);
        Time.timeScale = 1f;
        Application.runInBackground = false;
        return "Restored normal movement-driven wakes and runtime clock.";
    }
}

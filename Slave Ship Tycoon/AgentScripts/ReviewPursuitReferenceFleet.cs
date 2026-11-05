using System;
using System.IO;
using System.Reflection;
using System.Threading.Tasks;
using UnityEngine;
using UnityEditor;
using SB.Scripts;
using SB.Scripts.Bounty;

public static class ReviewPursuitReferenceFleet
{
    public static async Task<object> Run()
    {
        var spawner = UnityEngine.Object.FindFirstObjectByType<StageSpawnManager>();
        var controller = UnityEngine.Object.FindFirstObjectByType<BountyPursuitController>();
        if(controller.IsActive) controller.ReturnToFarming();
        await Task.Delay(100);
        var layout = (PlayerFleetLoadout)typeof(StageSpawnManager).GetField("runtimePlayerFleetLoadout", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(spawner);
        var original = new Ship[PlayerFleetLoadout.SlotCount];
        for(int i = 0; i < original.Length; i++) original[i] = layout.GetEscortAt(i);
        string[] names = { "HarpoonRaider", "IroncladDefender", "CrusherShip", "IroncladDefender", "HarpoonRaider", "IroncladDefender", "HealingSupportShip", "SmokeSupportShip" };
        string folder = Path.GetFullPath("Temp/PursuitMotionReview-Reference");
        Directory.CreateDirectory(folder);
        try
        {
            for(int i = 0; i < names.Length; i++) layout.SetEscortAt(i, AssetDatabase.LoadAssetAtPath<GameObject>("Assets/SB/Prefabs/PlayerShips/" + names[i] + ".prefab").GetComponent<Ship>());
            controller.EnterDefault();
            await Task.Delay(3000);
            for(int frame = 0; frame < 8; frame++)
            {
                ScreenCapture.CaptureScreenshot(Path.Combine(folder, "frame-" + frame.ToString("D2") + ".png"));
                await Task.Delay(500);
            }
            return new { folder, frames = 8, runtimeRosterOnly = true };
        }
        finally
        {
            if(controller.IsActive) controller.ReturnToFarming();
            for(int i = 0; i < original.Length; i++) layout.SetEscortAt(i, original[i]);
        }
    }
}

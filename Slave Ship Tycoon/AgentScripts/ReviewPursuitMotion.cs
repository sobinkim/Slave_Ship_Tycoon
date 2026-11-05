using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Threading.Tasks;
using UnityEngine;
using SB.Scripts;
using SB.Scripts.Bounty;

public static class ReviewPursuitMotion
{
    public static async Task<object> Run()
    {
        var pursuit = UnityEngine.Object.FindFirstObjectByType<BountyPursuitController>();
        var night = UnityEngine.Object.FindFirstObjectByType<BountyNightEnvironment>();
        if(!pursuit.IsActive) pursuit.EnterDefault();
        var flags = BindingFlags.Instance | BindingFlags.NonPublic;
        var buoyancies = UnityEngine.Object.FindObjectsByType<ShipBuoyancy>(FindObjectsSortMode.None);
        string folder = Path.GetFullPath("Temp/PursuitMotionReview-After");
        Directory.CreateDirectory(folder);
        var samples = new List<object>();
        for(int frame = 0; frame < 50; frame++)
        {
            var ships = new List<object>();
            foreach(var buoyancy in buoyancies)
            {
                if(buoyancy == null || !buoyancy.isActiveAndEnabled) continue;
                var owner = (Ship)typeof(ShipBuoyancy).GetField("owner", flags).GetValue(buoyancy);
                var root = (Transform)typeof(ShipBuoyancy).GetField("motionRoot", flags).GetValue(buoyancy);
                ships.Add(new { owner.name, dead = owner.IsDead, position = owner.transform.position.ToString("F3"), roll = root.localEulerAngles.z,
                    cycleMultiplier = typeof(ShipBuoyancy).GetField("cycleSpeedMultiplier", flags).GetValue(buoyancy),
                    movementBlend = typeof(ShipBuoyancy).GetField("movementBlend", flags).GetValue(buoyancy),
                    offset = typeof(ShipBuoyancy).GetField("sailingOffsetX", flags).GetValue(buoyancy),
                    visualX = root.localPosition.x,
                    tracking = owner.GetCompo<SB.Scripts.Projectiles.ShipProjectileAnchorCompo>()?.TrackMovementDuringFlight });
            }
            samples.Add(new { frame, time = Time.time, state = pursuit.State.ToString(),
                flowSpeed = typeof(BountyNightEnvironment).GetField("currentFlowSpeed", flags).GetValue(night),
                distance = typeof(BountyNightEnvironment).GetField("seaDistance", flags).GetValue(night), ships });
            ScreenCapture.CaptureScreenshot(Path.Combine(folder, "frame-" + frame.ToString("D2") + ".png"));
            await Task.Delay(200);
        }
        File.WriteAllText(Path.Combine(folder, "samples.json"), Newtonsoft.Json.JsonConvert.SerializeObject(samples));
        return new { folder, frames = samples.Count, state = pursuit.State.ToString(), buoyancies = buoyancies.Length };
    }
}

using System;
using System.Collections.Generic;
using System.Reflection;
using System.Threading.Tasks;
using UnityEngine;
using SB.Core;
using SB.Scripts;
using SB.Scripts.Bounty;
using SB.Scripts.Projectiles;

public static class VerifyPursuitMotionPolish
{
    private const BindingFlags Flags = BindingFlags.Instance | BindingFlags.NonPublic;
    private static T Get<T>(object owner, string name) => (T)owner.GetType().GetField(name, Flags).GetValue(owner);
    private static void Check(bool value, string message) { if(!value) throw new Exception(message); }
    private static async Task Wait(Func<bool> predicate, float seconds, string message)
    {
        float deadline = Time.realtimeSinceStartup + seconds;
        while(!predicate()) { Check(Time.realtimeSinceStartup < deadline, message); await Task.Delay(20); }
    }
    public static async Task<object> Run()
    {
        var controller = UnityEngine.Object.FindFirstObjectByType<BountyPursuitController>();
        var environment = UnityEngine.Object.FindFirstObjectByType<BountyNightEnvironment>();
        if(controller.IsActive) controller.ReturnToFarming();
        await Task.Delay(100);
        Vector3 cameraPosition = Camera.main.transform.position;
        float zoom = Camera.main.orthographicSize;
        var errors = new List<string>();
        Application.LogCallback logger = (message, trace, type) => { if(type == LogType.Exception || type == LogType.Error) errors.Add(message); };
        Application.logMessageReceived += logger;
        var results = new List<object>();
        try
        {
            for(int convoy = 0; convoy < 2; convoy++)
            {
                Check(controller.Enter(convoy), "Unable to enter convoy " + convoy);
                await Wait(() => controller.State == PursuitState.Chasing, 4f, "Entry never finished.");
                await Task.Delay(600);
                Vector3 chaseCameraPosition = Camera.main.transform.position;
                var buoys = UnityEngine.Object.FindObjectsByType<ShipBuoyancy>(FindObjectsSortMode.None);
                var logicalPositions = new Dictionary<Ship, Vector3>();
                foreach(var buoy in buoys) { var ship = Get<Ship>(buoy, "owner"); logicalPositions[ship] = ship.transform.position; }
                float minimumOffset = float.MaxValue, maximumOffset = float.MinValue, maximumRoll = 0f;
                for(int sample = 0; sample < 85; sample++)
                {
                    Check(controller.State == PursuitState.Chasing, "Pursuit ended before motion sampling completed.");
                    Check(Vector3.Distance(chaseCameraPosition, Camera.main.transform.position) < .25f, "Pursuit changed camera framing beyond existing impact shake.");
                    foreach(var buoy in buoys)
                    {
                        if(buoy == null || !buoy.isActiveAndEnabled) continue;
                        var ship = Get<Ship>(buoy, "owner");
                        if(ship.IsDead) continue;
                        Check(Vector3.Distance(ship.transform.position, logicalPositions[ship]) < .001f, "Combat slot moved.");
                        Check(Get<float>(buoy, "movementBlend") > .99f, "Chase lost movement strength.");
                        float cycle = Get<float>(buoy, "cycleSpeedMultiplier");
                        Check(cycle >= 1.29f && cycle <= 1.41f, "Incorrect chase frequency.");
                        float offset = Get<float>(buoy, "sailingOffsetX");
                        var roots = Get<Transform[]>(buoy, "sailingTranslationRoots");
                        var origins = Get<Vector3[]>(buoy, "translationOrigins");
                        Check(roots.Length == 2, "Water and HUD translation roots are missing.");
                        for(int i = 0; i < roots.Length; i++) Check(Mathf.Abs(roots[i].localPosition.x - origins[i].x - offset) < .001f, "Water or HUD detached from hull.");
                        Check(ship.GetCompo<ShipProjectileAnchorCompo>().TrackMovementDuringFlight, "Projectile is not following its moving visual target.");
                        var motion = Get<Transform>(buoy, "motionRoot");
                        maximumRoll = Mathf.Max(maximumRoll, Mathf.Abs(Mathf.DeltaAngle(0, motion.localEulerAngles.z)));
                        if(ship is MainShip) { minimumOffset = Mathf.Min(minimumOffset, offset); maximumOffset = Mathf.Max(maximumOffset, offset); }
                    }
                    await Task.Delay(100);
                }
                Check(maximumOffset - minimumOffset > .065f, "Catchup motion is missing.");
                Check(maximumRoll > 5.5f && maximumRoll < 6.1f, "Sailing roll amplitude mismatch.");
                if(convoy == 1)
                {
                    typeof(BountyPursuitController).GetField("<ElapsedSeconds>k__BackingField", Flags).SetValue(controller, controller.Definition.EscapeSeconds - .05f);
                    await Wait(() => controller.State == PursuitState.Result, 1f, "Timeout result did not start.");
                    await Task.Delay(650);
                    Check(Get<float>(environment, "currentFlowSpeed") < .001f, "Sea did not brake at the result.");
                    await Wait(() => !controller.IsActive, 3f, "Timeout did not return to farming.");
                }
                else controller.ReturnToFarming();
                await Task.Delay(150);
                foreach(var buoy in buoys)
                {
                    if(buoy == null) continue;
                    Check(!Get<bool>(buoy, "hasSailingSpeedOverride"), "Sailing speed override leaked after return.");
                    Check(Mathf.Abs(Get<float>(buoy, "sailingOffsetX")) < .001f, "Formation offset leaked after return.");
                    Check(!Get<Ship>(buoy, "owner").GetCompo<ShipProjectileAnchorCompo>().TrackMovementDuringFlight, "Projectile visual tracking leaked after return.");
                }
                results.Add(new { convoy, ships = buoys.Length, maximumRoll, minimumOffset, maximumOffset, cleanupPassed = true });
            }
            Check(controller.Enter(0), "Success check entry unavailable.");
            await Wait(() => controller.State == PursuitState.Chasing, 4f, "Success check never reached chase.");
            var target = Get<Enemy>(controller, "target");
            target.GetCompo<EntityHealth>().ApplyDamage(1000000f);
            await Wait(() => controller.State == PursuitState.Result, 1f, "Target death did not end pursuit.");
            Check(controller.Result == PursuitResult.Success, "Target death did not succeed.");
            await Wait(() => !controller.IsActive, 3f, "Success did not return to farming.");
            Check(Mathf.Approximately(zoom, Camera.main.orthographicSize), "Camera zoom changed.");
            Check(errors.Count == 0, string.Join(" | ", errors));
            return new { results, successPassed = true, timeoutPassed = true, retreatPassed = true, cameraSize = zoom, errors };
        }
        finally
        {
            if(controller.IsActive) controller.ReturnToFarming();
            Application.logMessageReceived -= logger;
        }
    }
}

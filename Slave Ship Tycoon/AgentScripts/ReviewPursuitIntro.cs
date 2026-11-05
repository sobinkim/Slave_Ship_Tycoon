using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using SB.Core;
using SB.Core.EventBus;
using SB.Scripts;
using SB.Scripts.Bounty;
using SB.Scripts.Visual;
using UnityEditor;
using UnityEngine;
using UnityEngine.Playables;

public static class ReviewPursuitIntro
{
    private const BindingFlags Flags = BindingFlags.Instance | BindingFlags.NonPublic;
    private static T Get<T>(object owner, string name) => (T)owner.GetType().GetField(name, Flags).GetValue(owner);
    private static void Check(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }

    private struct CameraPose
    {
        public Vector3 Position;
        public Quaternion Rotation;
        public float Size;
    }

    public static async Task<object> Run()
    {
        Check(EditorApplication.isPlaying && !EditorApplication.isPaused, "Run in an unpaused Play mode session.");
        var controller = UnityEngine.Object.FindFirstObjectByType<BountyPursuitController>();
        Check(controller != null, "BountyPursuitController is missing.");
        var intro = Get<BountyPursuitIntro>(controller, "introduction");
        Check(intro != null && controller.Motor != null, "Intro or pursuit motor is not assigned.");
        var director = Get<PlayableDirector>(intro, "director");
        var camera = Get<Camera>(intro, "gameplayCamera");
        var playerRoot = Get<Transform>(intro, "playerFleetRoot");
        var enemyRoot = Get<Transform>(intro, "enemyFleetRoot");
        var playerProxy = Get<Transform>(intro, "playerOffsetProxy");
        var enemyProxy = Get<Transform>(intro, "enemyOffsetProxy");
        var cameraProxy = Get<Transform>(intro, "cameraOffsetProxy");
        Check(director != null && camera != null && playerRoot != null && enemyRoot != null &&
            playerProxy != null && enemyProxy != null && cameraProxy != null, "Intro scene references are incomplete.");

        float originalTimeScale = Time.timeScale;
        float globalDeadline = Time.realtimeSinceStartup + 14f;
        string folder = Path.GetFullPath("Temp/PursuitIntroReview-" + DateTime.Now.ToString("yyyyMMdd-HHmmss"));
        Directory.CreateDirectory(folder);
        var samples = new List<object>();
        var checks = new List<object>();
        var errors = new List<string>();
        int completedEvents = 0;
        int battleEvents = 0;
        int earlyBattleEvents = 0;
        int completionCameraMismatches = 0;
        bool revealedOverlappingMotion = false;
        int screenshots = 0;
        Enemy currentTarget = null;
        CameraPose expectedCamera = default;
        bool hasExpectedCamera = false;
        float attemptStarted = 0f;
        Action completed = () =>
        {
            completedEvents++;
            bool restored = hasExpectedCamera && CameraMatches(camera, expectedCamera);
            if (!restored) completionCameraMismatches++;
            samples.Add(new {
                phase = "completed-event", realtime = Time.realtimeSinceStartup - attemptStarted,
                restoredCamera = restored, camera = Pose(camera), state = controller.State.ToString(),
                timer = controller.ElapsedSeconds, playing = intro.IsPlaying
            });
        };
        Action<BattleStartEvent> battleStarted = evt =>
        {
            if (currentTarget == null || !evt.SpawnData.Enemies.Any(enemy => enemy == currentTarget)) return;
            battleEvents++;
            if (intro.IsPlaying) earlyBattleEvents++;
            samples.Add(new {
                phase = "battle-start-event", realtime = Time.realtimeSinceStartup - attemptStarted,
                playing = intro.IsPlaying, directorTime = director.time, timer = controller.ElapsedSeconds
            });
        };
        Application.LogCallback logger = (message, trace, type) =>
        {
            if (type == LogType.Exception || type == LogType.Error) errors.Add(message);
        };
        intro.Completed += completed;
        Bus<BattleStartEvent>.OnEvent += battleStarted;
        Application.logMessageReceived += logger;

        try
        {
            Time.timeScale = 1f;
            if (controller.IsActive) controller.Retreat();
            await Wait(() => controller.CanEnter, 1.5f, globalDeadline, "Farming did not allow pursuit entry.");
            hasExpectedCamera = false;
            attemptStarted = Time.realtimeSinceStartup;
            Check(controller.Enter(0), "Unable to enter the first pursuit.");
            expectedCamera = CapturedCameraPose(intro, camera);
            hasExpectedCamera = true;
            currentTarget = Get<Enemy>(controller, "target");
            Check(intro.IsPlaying && controller.State == PursuitState.Entering, "Entry bypassed the intro.");
            BattleSpawnData battle = Get<BattleSpawnData>(controller, "currentBattle");
            var health = new Dictionary<Ship, float>();
            RecordHealth(battle.MainShip, health);
            foreach (Ship ship in battle.EscortShips) RecordHealth(ship, health);
            foreach (Enemy enemy in battle.EnemySpawnData.Enemies) RecordHealth(enemy, health);
            Check(enemyProxy.localPosition.x < -11f && playerProxy.localPosition.x < -8f,
                "The fleets did not start offscreen on the left.");

            // Native Game-view screenshots include all HUD, background, VFX and camera framing.
            const int frameCount = 21;
            float captureSeconds = (float)director.duration + .4f;
            float frameInterval = captureSeconds / (frameCount - 1);
            float previousPlayerX = playerRoot.position.x;
            float previousEnemyX = enemyRoot.position.x;
            for (int frame = 0; frame < frameCount; frame++)
            {
                await Until(attemptStarted + frame * frameInterval, globalDeadline);
                Check(Mathf.Abs(camera.orthographicSize - expectedCamera.Size) < .0001f, "Intro changed camera size.");
                if (intro.IsPlaying)
                {
                    if (enemyProxy.localPosition.x < -.01f && cameraProxy.localPosition.x < -1f &&
                        enemyRoot.position.x > previousEnemyX + .001f && playerRoot.position.x > previousPlayerX + .001f)
                        revealedOverlappingMotion = true;
                    Check(controller.State == PursuitState.Entering, "Combat state began while the intro was playing.");
                    Check(controller.ElapsedSeconds == 0f, "The escape timer advanced during the intro.");
                    Check(!controller.Motor.IsRunning, "The pursuit motor began during the intro.");
                    foreach (var entry in health)
                        Check(entry.Key != null && !entry.Key.IsDead &&
                            Mathf.Abs(entry.Key.GetCompo<EntityHealth>().NormalizedHealth - entry.Value) < .00001f,
                            "A ship took combat damage during the intro.");
                }
                samples.Add(new {
                    phase = "normal", frame, realtime = Time.realtimeSinceStartup - attemptStarted,
                    directorTime = director.time, duration = director.duration,
                    state = controller.State.ToString(), introPlaying = intro.IsPlaying,
                    timer = controller.ElapsedSeconds, motorRunning = controller.Motor.IsRunning,
                    playerProxy = V(playerProxy.localPosition), enemyProxy = V(enemyProxy.localPosition),
                    cameraProxy = V(cameraProxy.localPosition), playerRoot = V(playerRoot.position),
                    enemyRoot = V(enemyRoot.position), camera = Pose(camera),
                    expectedIntroPlayerRoot = V(controller.Motor.PlayerOrigin + playerProxy.localPosition),
                    expectedIntroEnemyRoot = V(controller.Motor.EnemyCombatPosition + enemyProxy.localPosition),
                    expectedIntroCamera = V(expectedCamera.Position + cameraProxy.localPosition)
                });
                ScreenCapture.CaptureScreenshot(Path.Combine(folder, "normal-" + frame.ToString("D2") + ".png"));
                screenshots++;
                previousPlayerX = playerRoot.position.x;
                previousEnemyX = enemyRoot.position.x;
            }
            Check(completedEvents == 1 && !intro.IsPlaying && controller.State == PursuitState.Chasing,
                "The normal intro did not complete exactly once into combat.");
            Check(battleEvents == 1 && earlyBattleEvents == 0, "Battle start timing was incorrect.");
            Check(completionCameraMismatches == 0, "The camera was not exactly restored at the completion event.");
            Check(revealedOverlappingMotion, "The camera did not reveal both fleets moving before the enemy reached its combat position.");
            Check(playerProxy.localPosition == Vector3.zero && enemyProxy.localPosition == Vector3.zero &&
                cameraProxy.localPosition == Vector3.zero, "A Timeline proxy retained its final offset.");
            checks.Add(new { normalEntry = true, battleEvents, completedEvents,
                noEarlyTimerOrDamage = true, cameraRestoredOnCompletion = true, revealedOverlappingMotion });
            // Remove any newly requested combat hit shake before comparing the underlying camera pose.
            StableCameraPose(camera);
            Check(CameraMatches(camera, expectedCamera), "The underlying camera pose drifted after intro completion.");
            controller.Retreat();
            // This assertion runs in the same call stack, before farming can move the camera again.
            Check(CameraMatches(camera, expectedCamera), "The normal retreat changed the restored camera pose.");
            await Wait(() => controller.CanEnter, 1.5f, globalDeadline, "Pursuit could not be re-entered after retreat.");

            hasExpectedCamera = false;
            attemptStarted = Time.realtimeSinceStartup;
            Check(controller.Enter(0), "Unable to enter the pause/cancel attempt.");
            expectedCamera = CapturedCameraPose(intro, camera);
            hasExpectedCamera = true;
            currentTarget = Get<Enemy>(controller, "target");
            await Until(attemptStarted + .55f, globalDeadline);
            Check(intro.IsPlaying, "The pause test missed the intro.");
            Time.timeScale = 0f;
            // Let the first zero-delta frame settle before comparing the frozen pose.
            await Until(Time.realtimeSinceStartup + .06f, globalDeadline);
            double pausedTime = director.time;
            Vector3 pausedPlayer = playerRoot.position;
            Vector3 pausedEnemy = enemyRoot.position;
            CameraPose pausedCamera = ReadCameraPose(camera);
            Vector3 pausedPlayerProxy = playerProxy.localPosition;
            Vector3 pausedEnemyProxy = enemyProxy.localPosition;
            Vector3 pausedCameraProxy = cameraProxy.localPosition;
            await Until(Time.realtimeSinceStartup + .35f, globalDeadline);
            Check(intro.IsPlaying && controller.State == PursuitState.Entering, "Pause ended the intro.");
            Check(Math.Abs(director.time - pausedTime) < .00001d, "Timeline time advanced while timeScale was zero.");
            Check(controller.ElapsedSeconds == 0f && !controller.Motor.IsRunning, "The pursuit advanced while paused.");
            Check(Vector3.Distance(playerRoot.position, pausedPlayer) < .00001f &&
                Vector3.Distance(enemyRoot.position, pausedEnemy) < .00001f && CameraMatches(camera, pausedCamera),
                "An intro pose moved while paused.");
            Check(playerProxy.localPosition == pausedPlayerProxy && enemyProxy.localPosition == pausedEnemyProxy &&
                cameraProxy.localPosition == pausedCameraProxy, "A Timeline proxy moved while paused.");
            samples.Add(new {
                phase = "paused", directorTime = director.time, timer = controller.ElapsedSeconds,
                playerRoot = V(playerRoot.position), enemyRoot = V(enemyRoot.position), camera = Pose(camera)
            });
            ScreenCapture.CaptureScreenshot(Path.Combine(folder, "paused.png"));
            screenshots++;

            Time.timeScale = 1f;
            await Until(Time.realtimeSinceStartup + .2f, globalDeadline);
            Check(director.time > pausedTime && intro.IsPlaying, "The intro did not resume after the pause.");
            controller.Retreat();
            Check(!intro.IsPlaying && !controller.IsActive && !controller.Motor.IsRunning, "Early retreat left intro state active.");
            Check(completedEvents == 1 && battleEvents == 1, "Cancel emitted completion or started a battle.");
            Check(controller.ElapsedSeconds == 0f, "Cancel left a running escape timer.");
            Check(CameraMatches(camera, expectedCamera), "Cancel did not restore the original camera pose.");
            intro.Cancel();
            Check(CameraMatches(camera, expectedCamera), "Repeated cancel changed the camera pose.");
            checks.Add(new { pause = true, resume = true, cancel = true, idempotentCancel = true,
                pausedDirectorTime = pausedTime, cameraRestoredBeforeFarming = true });
            samples.Add(new { phase = "cancelled-immediate", camera = Pose(camera),
                state = controller.State.ToString(), timer = controller.ElapsedSeconds });
            ScreenCapture.CaptureScreenshot(Path.Combine(folder, "cancelled.png"));
            screenshots++;
            await Until(Time.realtimeSinceStartup + .12f, globalDeadline);
            return new { folder, screenshots, normalFrames = frameCount, captureSeconds, sampleCount = samples.Count,
                checks, errors, elapsedRealtime = 14f - (globalDeadline - Time.realtimeSinceStartup) };
        }
        finally
        {
            // Remove observers before cleanup so farming events are never counted as pursuit starts.
            intro.Completed -= completed;
            Bus<BattleStartEvent>.OnEvent -= battleStarted;
            Application.logMessageReceived -= logger;
            Time.timeScale = originalTimeScale;
            if (controller != null && controller.IsActive) controller.Retreat();
            File.WriteAllText(Path.Combine(folder, "samples.json"),
                Newtonsoft.Json.JsonConvert.SerializeObject(new { samples, checks, errors }, Newtonsoft.Json.Formatting.Indented));
        }
    }

    private static void RecordHealth(Ship ship, Dictionary<Ship, float> health)
    {
        if (ship != null) health[ship] = ship.GetCompo<EntityHealth>().NormalizedHealth;
    }

    private static CameraPose StableCameraPose(Camera camera)
    {
        var shake = camera.GetComponent<CameraImpactShake>();
        bool wasEnabled = shake != null && shake.enabled;
        // Remove a pre-existing hit offset, then preserve the original enabled state without advancing a frame.
        if (wasEnabled) shake.enabled = false;
        CameraPose result = ReadCameraPose(camera);
        if (wasEnabled) shake.enabled = true;
        return result;
    }

    private static CameraPose ReadCameraPose(Camera camera) => new CameraPose {
        Position = camera.transform.position, Rotation = camera.transform.rotation, Size = camera.orthographicSize
    };

    private static CameraPose CapturedCameraPose(BountyPursuitIntro intro, Camera camera) => new CameraPose {
        Position = Get<Vector3>(intro, "cameraPosition"),
        Rotation = Get<Quaternion>(intro, "cameraRotation"),
        Size = camera.orthographicSize
    };

    private static bool CameraMatches(Camera camera, CameraPose pose) =>
        Vector3.Distance(camera.transform.position, pose.Position) < .00001f &&
        Quaternion.Angle(camera.transform.rotation, pose.Rotation) < .001f &&
        Mathf.Abs(camera.orthographicSize - pose.Size) < .00001f;

    private static object Pose(Camera camera) => new {
        position = V(camera.transform.position), rotation = new {
            x = camera.transform.rotation.x, y = camera.transform.rotation.y,
            z = camera.transform.rotation.z, w = camera.transform.rotation.w
        }, size = camera.orthographicSize
    };

    private static object V(Vector3 value) => new { x = value.x, y = value.y, z = value.z };

    private static async Task Until(float target, float globalDeadline)
    {
        while (Time.realtimeSinceStartup < target)
        {
            Check(Time.realtimeSinceStartup < globalDeadline, "Intro review exceeded its 14-second realtime budget.");
            await Task.Delay(10);
        }
    }

    private static async Task Wait(Func<bool> predicate, float seconds, float globalDeadline, string message)
    {
        float deadline = Mathf.Min(globalDeadline, Time.realtimeSinceStartup + seconds);
        while (!predicate())
        {
            Check(Time.realtimeSinceStartup < deadline, message);
            await Task.Delay(10);
        }
    }
}

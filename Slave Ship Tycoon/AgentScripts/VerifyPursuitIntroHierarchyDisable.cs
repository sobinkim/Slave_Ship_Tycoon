using System;
using System.Reflection;
using System.Threading.Tasks;
using SB.Scripts;
using SB.Scripts.Bounty;
using SB.Scripts.Visual;
using UnityEditor;
using UnityEngine;

public static class VerifyPursuitIntroHierarchyDisable
{
    private const BindingFlags Flags = BindingFlags.Instance | BindingFlags.NonPublic;
    private static T Get<T>(object owner, string name) => (T)owner.GetType().GetField(name, Flags).GetValue(owner);
    private static void Check(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }

    public static async Task<object> Run()
    {
        Check(EditorApplication.isPlaying && !EditorApplication.isPaused, "Run in an unpaused Play mode session.");
        var controller = UnityEngine.Object.FindFirstObjectByType<BountyPursuitController>();
        Check(controller != null, "BountyPursuitController is missing.");
        var parent = controller.gameObject;
        Check(parent.activeInHierarchy, "The BountyPursuit hierarchy must begin active.");
        var intro = Get<BountyPursuitIntro>(controller, "introduction");
        var gameFlow = Get<GameFlowManager>(controller, "gameFlow");
        Check(intro != null && gameFlow != null && intro.transform.IsChildOf(parent.transform),
            "The introduction must belong to the BountyPursuit hierarchy.");
        var camera = Get<Camera>(intro, "gameplayCamera");
        var playerRoot = Get<Transform>(intro, "playerFleetRoot");
        var enemyRoot = Get<Transform>(intro, "enemyFleetRoot");
        Check(camera != null && playerRoot != null && enemyRoot != null, "Intro references are incomplete.");
        var shake = camera.GetComponent<CameraImpactShake>();
        float originalTimeScale = Time.timeScale;
        bool entered = false;
        int completions = 0;
        Action completed = () => completions++;
        intro.Completed += completed;
        try
        {
            Time.timeScale = 1f;
            if (controller.IsActive) controller.Retreat();
            float deadline = Time.realtimeSinceStartup + 1.5f;
            while (!controller.CanEnter)
            {
                Check(Time.realtimeSinceStartup < deadline, "Farming did not allow pursuit entry.");
                await Task.Delay(10);
            }
            bool shakeWasEnabled = shake != null && shake.enabled;
            Check(controller.Enter(0), "Unable to begin pursuit.");
            entered = true;
            Vector3 expectedPlayer = Get<Vector3>(intro, "playerOrigin");
            Vector3 expectedEnemy = Get<Vector3>(intro, "enemyOriginalPosition");
            Vector3 expectedCamera = Get<Vector3>(intro, "cameraPosition");
            Quaternion expectedRotation = Get<Quaternion>(intro, "cameraRotation");
            float expectedSize = camera.orthographicSize;
            await Task.Delay(320);
            Check(intro.IsPlaying && controller.State == PursuitState.Entering,
                "The hierarchy-disable test missed the active intro.");
            Check(Vector3.Distance(enemyRoot.position, expectedEnemy) > .01f,
                "The intro did not move the enemy root before cancellation.");
            parent.SetActive(false);
            Check(!intro.IsPlaying && !controller.Motor.IsRunning && controller.State == PursuitState.Inactive,
                "Disabling the parent hierarchy left intro or motor state active.");
            Check(completions == 0, "Hierarchy disable emitted introduction completion.");
            Check(controller.ElapsedSeconds == 0f, "Hierarchy disable advanced the combat timer.");
            Check(Vector3.Distance(playerRoot.position, expectedPlayer) < .00001f,
                "Hierarchy disable failed to restore the original player root.");
            Check(Vector3.Distance(enemyRoot.position, expectedEnemy) < .00001f,
                "Hierarchy disable failed to restore the original enemy root.");
            Check(Vector3.Distance(camera.transform.position, expectedCamera) < .00001f &&
                Quaternion.Angle(camera.transform.rotation, expectedRotation) < .001f &&
                Mathf.Abs(camera.orthographicSize - expectedSize) < .00001f,
                "Hierarchy disable failed to restore the exact camera pose and size.");
            Check(shake == null || shake.enabled == shakeWasEnabled, "Hierarchy disable changed the previous shake enabled state.");
            // Check synchronously before reactivation can queue farming movement.
            return new {
                hierarchy = parent.name, parentDisabled = !parent.activeSelf,
                completionEvents = completions, restoredPlayer = playerRoot.position.ToString("F5"),
                restoredEnemy = enemyRoot.position.ToString("F5"),
                restoredCamera = camera.transform.position.ToString("F5"), cameraSize = camera.orthographicSize,
                rootsAndCameraRestored = true, shakeRestored = true
            };
        }
        finally
        {
            intro.Completed -= completed;
            Time.timeScale = originalTimeScale;
            if (!parent.activeSelf) parent.SetActive(true);
            if (entered)
            {
                // Controller.OnDisable intentionally leaves farming suspended. Reuse its normal return
                // path so pooled participants and the pre-entry HP snapshot are both restored.
                if (!controller.IsActive && !gameFlow.IsPursuitActive) gameFlow.TryEnterPursuit();
                if (controller.IsActive || gameFlow.IsPursuitActive) controller.ReturnToFarming();
            }
        }
    }
}

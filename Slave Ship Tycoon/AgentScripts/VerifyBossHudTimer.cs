using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using SB.Core;
using SB.Core.EventBus;
using SB.Scripts;
using SB.Scripts.Boss.Kraken;
using SB.Scripts.Visual;
using SB.UI.InGame;
using UnityEngine;
using UnityEngine.UIElements;

// Invoke through Unity run_script, in Play Mode only. No scene or data assets are saved.
public static class VerifyBossHudTimer
{
    private static readonly Dictionary<string, object> checks = new Dictionary<string, object>();
    private static readonly List<StageBattleEndedEvent> results = new List<StageBattleEndedEvent>();
    private static readonly List<StageFailedEvent> failures = new List<StageFailedEvent>();

    public static async Task<object> Main()
    {
        if (!Application.isPlaying) throw new InvalidOperationException("Play Mode required");
        checks.Clear(); results.Clear(); failures.Clear();
        var manager = UnityEngine.Object.FindFirstObjectByType<BattleManager>();
        var flow = UnityEngine.Object.FindFirstObjectByType<GameFlowManager>();
        var presentation = UnityEngine.Object.FindFirstObjectByType<BossBattlePresentation>();
        var root = UnityEngine.Object.FindFirstObjectByType<BossHealthToolkit>().GetComponent<UIDocument>().rootVisualElement;
        var hud = root.Q("bossHealthHud");
        Bus<StageBattleEndedEvent>.OnEvent += Record;
        Bus<StageFailedEvent>.OnEvent += RecordFail;
        System.IO.Directory.CreateDirectory("Temp/BossHudQA");
        try
        {
            Time.timeScale = 1f;
            flow.StartStage();
            await Task.Delay(150);
            flow.StartBossBattle();
            KeepAlive();
            await Task.Delay(400);
            Check("introDoesNotConsumeTime", presentation.IsIntroductionPlaying && !manager.IsBossCountdownRunning && manager.BossTimeRemaining == 60f);
            await WaitFor(() => manager.IsBossCountdownRunning, 6000);
            float beforePause = manager.BossTimeRemaining;
            Time.timeScale = 0f;
            await Task.Delay(400);
            Check("pauseFreezesCountdown", Mathf.Abs(manager.BossTimeRemaining - beforePause) < .001f);
            Time.timeScale = 1f;
            await Task.Delay(350);
            Check("countdownResumes", manager.BossTimeRemaining < beforePause - .15f);
            Check("hudAvoidsExperience", !hud.worldBound.Overlaps(root.Q("playerLevelBar").worldBound));
            Check("hudAvoidsBossButton", !hud.worldBound.Overlaps(root.Q("bossButton").worldBound));
            Check("compactHudHeight", hud.layout.height <= 100f);
            Check("compactHudHasNoPanel", hud.resolvedStyle.backgroundColor.a == 0f);
            var head = presentation.CurrentBoss.GetCompo<EntityHealth>();
            head.ApplyDamage(head.MaxHealth * .2f, presentation.CurrentBoss.transform.position);
            await Task.Delay(100);
            float fillRatio = root.Q("bossHealthFill").resolvedStyle.width / root.Q("bossHealthFill").parent.resolvedStyle.width;
            Check("healthTracksActualDamage", Mathf.Abs(fillRatio - head.NormalizedHealth) < .01f);
            Time.timeScale = 0f;
            ScreenCapture.CaptureScreenshot("Temp/BossHudQA/Normal.png");
            await Task.Delay(150);
            SetRemaining(manager, 14.2f);
            await Task.Delay(100);
            Check("urgentWarningVisible", hud.ClassListContains("is-time-urgent") && root.Q<Label>("bossTimeRemaining").text == "00:15");
            ScreenCapture.CaptureScreenshot("Temp/BossHudQA/Warning.png");
            await Task.Delay(150);
            int eventIndex = results.Count;
            int failureIndex = failures.Count;
            SetRemaining(manager, .05f);
            Time.timeScale = 1f;
            await Task.Delay(250);
            Check("timeoutEndsBattleOnce", results.Count == eventIndex + 1 && !results[eventIndex].IsClear && results[eventIndex].BossTimeExpired);
            Check("timeoutReasonReachesFailure", failures.Count == failureIndex + 1 && failures[failureIndex].IsBossBattle && failures[failureIndex].BossTimeExpired);
            var feedback = UnityEngine.Object.FindFirstObjectByType<InGameFeedbackToolkit>().GetComponent<UIDocument>();
            Check("timeoutMessageVisible", feedback.rootVisualElement.Q<Label>("stageResult").text.Contains("제한 시간 초과"));
            ScreenCapture.CaptureScreenshot("Temp/BossHudQA/Timeout.png");
            await Task.Delay(200);
            Check("timeoutHidesHud", hud.resolvedStyle.display == DisplayStyle.None);
            Check("normalBattleHasNoTimer", !manager.IsBossBattle && !manager.IsBossCountdownRunning);
            Check("timeoutRemovesKraken", !UnityEngine.Object.FindObjectsByType<KrakenPartEnemy>(FindObjectsSortMode.None).Any(p => !p.IsDead));

            flow.StartBossBattle(); KeepAlive();
            await Task.Delay(150);
            Check("retryResetsFullTimeAndWarning", manager.BossTimeRemaining == 60f && !hud.ClassListContains("is-time-urgent"));
            await WaitFor(() => manager.IsBossCountdownRunning, 6000);
            eventIndex = results.Count;
            Bus<MainShipDeadEvent>.Raise(new MainShipDeadEvent());
            await Task.Delay(150);
            Check("ordinaryDefeatNotTimeout", results.Count == eventIndex + 1 && !results[eventIndex].IsClear && !results[eventIndex].BossTimeExpired);

            flow.StartBossBattle(); KeepAlive();
            await WaitFor(() => manager.IsBossCountdownRunning, 6000);
            eventIndex = results.Count;
            SetRemaining(manager, .2f);
            var boss = presentation.CurrentBoss;
            boss.GetCompo<EntityHealth>().ApplyDamage(10000000f, boss.transform.position);
            await Task.Delay(100);
            Check("deathStopsClockBeforeSinkingEnds", !manager.IsBossCountdownRunning && manager.BossTimeRemaining > 0f);
            await WaitFor(() => results.Count > eventIndex, 3000);
            Check("killBeforeDeadlineWinsOnce", results.Count == eventIndex + 1 && results[eventIndex].IsClear && !results[eventIndex].BossTimeExpired);
            Check("victoryStopsCountdown", !manager.IsBossCountdownRunning && hud.resolvedStyle.display == DisplayStyle.None);
            await WaitFor(() => flow.CanReturnToFarming, 6000);
            Check("victoryEntersTransport", flow.CanReturnToFarming);
            flow.ReturnToFarming();
            await Task.Delay(150);
        }
        finally
        {
            Time.timeScale = 1f;
            Bus<StageBattleEndedEvent>.OnEvent -= Record;
            Bus<StageFailedEvent>.OnEvent -= RecordFail;
            System.IO.File.WriteAllText("Temp/BossHudQA/Result.json", Newtonsoft.Json.JsonConvert.SerializeObject(checks, Newtonsoft.Json.Formatting.Indented));
        }
        return checks;
    }

    private static void Record(StageBattleEndedEvent evt) => results.Add(evt);
    private static void RecordFail(StageFailedEvent evt) => failures.Add(evt);
    private static void Check(string name, bool passed)
    {
        checks[name] = passed;
        if (!passed) throw new InvalidOperationException("Boss HUD QA failed: " + name);
    }
    private static void SetRemaining(BattleManager manager, float seconds) => typeof(BattleManager)
        .GetField("<BossTimeRemaining>k__BackingField", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(manager, seconds);
    private static async Task WaitFor(Func<bool> condition, int milliseconds)
    {
        var deadline = DateTime.UtcNow.AddMilliseconds(milliseconds);
        while (!condition())
        {
            if (DateTime.UtcNow > deadline) throw new TimeoutException("Boss lifecycle did not progress");
            await Task.Delay(40);
        }
    }
    private static void KeepAlive()
    {
        // Runtime stat instances only; restored by leaving Play Mode.
        foreach (var ship in UnityEngine.Object.FindObjectsByType<Ship>(FindObjectsSortMode.None))
        {
            var stats = ship.GetCompo<ShipStatCompo>();
            stats.SetBaseValue(stats.GetCommonStatSO(ShipCommonStatType.Health), 100000f);
            ship.GetCompo<EntityHealth>().ResetHealth();
        }
    }
}

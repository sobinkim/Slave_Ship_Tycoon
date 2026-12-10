using System;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.UIElements;
using SB.Scripts;
using SB.Scripts.Bounty;
using SB.UI.InGame;

public static class VerifyEncounterEntryButtons
{
    public static async Task<object> Main()
    {
        if (!Application.isPlaying) throw new Exception("Play Mode required");
        var flow = UnityEngine.Object.FindFirstObjectByType<GameFlowManager>();
        var manager = UnityEngine.Object.FindFirstObjectByType<BattleManager>();
        var pursuit = UnityEngine.Object.FindFirstObjectByType<BountyPursuitController>();
        var root = UnityEngine.Object.FindFirstObjectByType<InGameToolkitScreen>().GetComponent<UIDocument>().rootVisualElement;
        Func<bool> hidden = () => root.Q("bossEntry").resolvedStyle.display == DisplayStyle.None && root.Q("bountyEntry").resolvedStyle.display == DisplayStyle.None;
        flow.StartBossBattle();
        await Task.Delay(2800);
        bool bossHidden = hidden();
        float middle = root.worldBound.center.x;
        float hp = root.Q(className: "boss-health-track").worldBound.center.x;
        float timer = root.Q(className: "boss-time-track").worldBound.center.x;
        bool centered = Mathf.Abs(hp - middle) < 1f && Mathf.Abs(timer - middle) < 1f;
        ScreenCapture.CaptureScreenshot("Temp/CenteredBossHud.png");
        await Task.Delay(100);
        manager.EndPursuit(false);
        await Task.Delay(300);
        bool restoredAfterBoss = !hidden();
        pursuit.EnterDefault();
        await Task.Delay(350);
        bool pursuitActive = flow.IsPursuitActive;
        bool pursuitHidden = hidden();
        pursuit.Retreat();
        await Task.Delay(400);
        bool restoredAfterPursuit = !flow.IsPursuitActive && !hidden();
        var result = new { bossHidden, centered, middle, hp, timer, restoredAfterBoss, pursuitActive, pursuitHidden, restoredAfterPursuit };
        System.IO.File.WriteAllText("Temp/EncounterEntryButtonsQA.json", Newtonsoft.Json.JsonConvert.SerializeObject(result));
        if (!bossHidden || !centered || !restoredAfterBoss || !pursuitActive || !pursuitHidden || !restoredAfterPursuit)
            throw new Exception(Newtonsoft.Json.JsonConvert.SerializeObject(result));
        return result;
    }
}

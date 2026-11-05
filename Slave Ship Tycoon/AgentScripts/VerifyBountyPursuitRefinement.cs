using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using SB.Core;
using SB.Scripts;
using SB.Scripts.Bounty;
using SB.Scripts.Currency;
using SB.UI.Bounty;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

public static class VerifyBountyPursuitRefinement
{
    static readonly BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
    static BountyPursuitController Pursuit => UnityEngine.Object.FindFirstObjectByType<BountyPursuitController>();
    static BountyNightEnvironment Env => UnityEngine.Object.FindFirstObjectByType<BountyNightEnvironment>();
    static void Check(bool ok, string text) { if (!ok) throw new InvalidOperationException(text); }
    static async Task WaitFor(PursuitState state, int seconds = 12)
    {
        double until = EditorApplication.timeSinceStartup + seconds;
        while (Pursuit.State != state && EditorApplication.timeSinceStartup < until) await Task.Delay(30);
        Check(Pursuit.State == state, "Expected state " + state + ", actual " + Pursuit.State);
    }
    static UIDocument UI => UnityEngine.Object.FindFirstObjectByType<BountyPursuitToolkitScreen>().GetComponent<UIDocument>();
    static void Submit(UIDocument document, string name)
    {
        var button = document.rootVisualElement.Q<Button>(name);
        Check(button != null && button.enabledInHierarchy, "Unavailable button: " + name);
        button.Focus();
        using (var evt = NavigationSubmitEvent.GetPooled()) button.SendEvent(evt);
    }
    public static async Task<string> Preview()
    {
        Check(Application.isPlaying, "Play Mode required");
        Application.runInBackground = true;
        Time.timeScale = 1;
        await Task.Delay(600);
        if (Pursuit.IsActive) Pursuit.ReturnToFarming();
        await Task.Delay(200);
        var entry = UnityEngine.Object.FindFirstObjectByType<SB.UI.InGame.InGameToolkitScreen>().GetComponent<UIDocument>();
        Submit(entry, "bountyButton");
        await WaitFor(PursuitState.Chasing);
        var hud = UI.rootVisualElement.Q("pursuitRoot");
        Check(hud.Query<Button>().ToList().Count == 1 && hud.Q<Button>("pursuitRetreat") != null, "Extra pursuit buttons remain");
        Check(UI.rootVisualElement.Q("pursuitResult") == null, "Result modal remains");
        await Task.Delay(650);
        float flow = (float)typeof(BountyNightEnvironment).GetField("currentFlowSpeed", Private).GetValue(Env);
        Check(Mathf.Approximately(flow, 8), "Sea did not accelerate to pursuit speed");
        var enemies = UnityEngine.Object.FindObjectsByType<Enemy>(FindObjectsSortMode.None);
        Check(enemies.Length == 4, "Wrong convoy size");
        foreach (var enemy in enemies)
        {
            var visual = enemy.GetComponentInChildren<Animator>().GetComponent<SpriteRenderer>();
            Check(AssetDatabase.GetAssetPath(visual.sprite).Contains("/Pursuit/"), "Old sprite: " + enemy.name);
            Check(visual.transform.lossyScale.x >= 1.54f, "Small ship: " + enemy.name);
        }
        var wakes = UnityEngine.Object.FindObjectsByType<ShipWakeEffect>(FindObjectsSortMode.None);
        Check(wakes.All(w=>AssetDatabase.GetAssetPath(w.GetComponent<SpriteRenderer>().sharedMaterial)=="Assets/SB/Content/Bounty/Materials/NightWake.mat"), "Night wake material missing");
        float maxViewportX = enemies.Max(e=>Camera.main.WorldToViewportPoint(e.GetComponentInChildren<Animator>().GetComponent<SpriteRenderer>().bounds.max).x);
        Time.timeScale = 0;
        await Task.Delay(100);
        float before = (float)typeof(BountyNightEnvironment).GetField("seaDistance", Private).GetValue(Env);
        await Task.Delay(150);
        Check(Mathf.Approximately(before,(float)typeof(BountyNightEnvironment).GetField("seaDistance",Private).GetValue(Env)), "Sea moved while paused");
        return $"PASS: actual entry button; one retreat button; no result modal; sea speed=8; enlarged new ship sprites; all friendly/enemy wakes use night material; water stops on pause. Camera size={Camera.main.orthographicSize}, max enemy viewport X={maxViewportX:F3}. Paused for screenshot.";
    }
    public static async Task<string> Finish()
    {
        Time.timeScale = 1;
        Submit(UI,"pursuitRetreat");
        Check(!Pursuit.IsActive && !Env.IsActive, "Retreat did not immediately restore original sea");
        await Task.Delay(250);
        var dayWakes = UnityEngine.Object.FindObjectsByType<ShipWakeEffect>(FindObjectsSortMode.None);
        Check(dayWakes.All(w=>AssetDatabase.GetAssetPath(w.GetComponent<SpriteRenderer>().sharedMaterial)=="Assets/SB/Art/Materials/Sea/ShipSailingWake.mat"), "Day sea-style wake was not restored");
        Check(Pursuit.Enter(0), "Timeout entry failed");
        await WaitFor(PursuitState.Chasing);
        typeof(BountyPursuitController).GetProperty("ElapsedSeconds").SetValue(Pursuit,59.99f);
        await WaitFor(PursuitState.Result);
        Check(Pursuit.Result == PursuitResult.Escaped, "Timeout result wrong");
        await WaitFor(PursuitState.Inactive,4);
        Check(!Env.IsActive,"Timeout did not restore environment");
        await Task.Delay(250);
        Check(Pursuit.Enter(1), "Success entry failed");
        await WaitFor(PursuitState.Chasing);
        Check(UnityEngine.Object.FindObjectsByType<Enemy>(FindObjectsSortMode.None).Length==5,"Smoke convoy missing");
        var bank = UnityEngine.Object.FindFirstObjectByType<CurrencyManager>();
        long diamonds = bank.GetCurrency(CurrencyType.Diamond);
        var target = (Enemy)typeof(BountyPursuitController).GetField("target",Private).GetValue(Pursuit);
        target.GetCompo<EntityHealth>().ApplyDamage(1000000,target.transform.position);
        Check(Pursuit.State==PursuitState.Result && Pursuit.Result==PursuitResult.Success,"Target kill did not succeed");
        long paid=bank.GetCurrency(CurrencyType.Diamond)-diamonds;
        Check(paid==Pursuit.Definition.DiamondReward,"Success reward wrong");
        bank.TrySpendCurrency(CurrencyType.Diamond,paid);
        await WaitFor(PursuitState.Inactive,4);
        await Task.Delay(250);
        Check(Pursuit.Enter(0),"Entering retreat setup failed");
        Pursuit.Retreat();
        Check(!Pursuit.IsActive && !Env.IsActive,"Retreat during approach did not return");
        Application.runInBackground=false;
        return "PASS: retreat immediately returns; day wake restored; timeout automatically returns; 5-ship convoy; target kill pays once and automatically returns; QA bounty removed; retreat during approach works.";
    }
}

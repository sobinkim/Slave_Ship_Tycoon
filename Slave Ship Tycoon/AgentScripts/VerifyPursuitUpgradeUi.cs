using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using SB.Core.EventBus;
using SB.Scripts.Currency;
using SB.Scripts.Progression;
using SB.Scripts.Upgrade;
using SB.Scripts.Visual;
using SB.UI.InGame;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

public static class VerifyPursuitUpgradeUi
{
    private const BindingFlags InstanceMembers = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
    private static readonly List<string> checks = new List<string>();

    private sealed class GrowthSnapshot
    {
        public readonly UpgradeGrowthData Data;
        public readonly int Level;
        public readonly long Cost;
        public readonly float Increase;

        public GrowthSnapshot(UpgradeGrowthData data)
        {
            Data = data;
            Level = data.level;
            Cost = data.CurrentCost;
            Increase = data.IncreaseValue;
        }

        public void Restore()
        {
            Data.level = Level;
            Data.CurrentCost = Cost;
            Data.IncreaseValue = Increase;
        }
    }

    public static object ProbeInput()
    {
        return new
        {
            simulateSingleClick = typeof(Clickable).GetMethods(InstanceMembers)
                .Where(x => x.Name == "SimulateSingleClick").Select(x => x.ToString()).ToArray(),
            pointerDownPooled = typeof(PointerDownEvent).GetMethods(BindingFlags.Public | BindingFlags.Static | BindingFlags.FlattenHierarchy)
                .Where(x => x.Name == "GetPooled").Select(x => x.ToString()).ToArray()
        };
    }

    public static Task<object> Main() => Run();

    public static async Task<object> Run()
    {
        if (!Application.isPlaying)
            throw new InvalidOperationException("Enter Play Mode and wait for the base HUD before running this QA.");

        checks.Clear();
        UpgradeToolkitPanel panel = UnityEngine.Object.FindObjectsByType<UpgradeToolkitPanel>(FindObjectsInactive.Include, FindObjectsSortMode.None)
            .Single(x => x.gameObject.name == "InGameScreen");
        Check(panel.isActiveAndEnabled, "UpgradeToolkitPanel is active");
        UIDocument document = (UIDocument)Field(panel, "document");
        ShipUpgradeManager manager = (ShipUpgradeManager)Field(panel, "upgradeManager");
        CurrencyManager bank = (CurrencyManager)Field(panel, "currencyManager");
        PlayerProgressionManager progression = (PlayerProgressionManager)Field(panel, "playerProgression");
        string originalProgression = JsonUtility.ToJson(progression);
        PannelManager panels = UnityEngine.Object.FindFirstObjectByType<PannelManager>();
        VisualElement root = document.rootVisualElement;
        var rows = (Dictionary<MainShipUpgradeType, VisualElement>)Field(panel, "rows");
        Check(root.panel != null && rows.Count == 10, "HUD has the expected ten registered upgrade rows");
        Check(panels.CurrentPanel == PanelType.Upgrade || panels.CurrentPanel == PanelType.CommanderSkills,
            "QA begins from the base upgrade/skill HUD without opening another screen");

        Button commonTab = root.Q<Button>("commonUpgradeTab");
        Button contentTab = root.Q<Button>("contentUpgradeTab");
        Button speedButton = rows[MainShipUpgradeType.PursuitMaxSpeed].Q<Button>("upgradeAction");
        Button accelerationButton = rows[MainShipUpgradeType.PursuitAcceleration].Q<Button>("upgradeAction");
        MainShipUpgradeData stats = manager.MainShipUpgradeData;
        var speed = new GrowthSnapshot(manager.GetTargetUpdateData(MainShipUpgradeType.PursuitMaxSpeed));
        var acceleration = new GrowthSnapshot(manager.GetTargetUpdateData(MainShipUpgradeType.PursuitAcceleration));
        float originalSpeed = stats.pursuitMaxSpeed;
        float originalAcceleration = stats.pursuitAcceleration;
        long originalGold = bank.GetCurrency(CurrencyType.Gold);
        float originalTimeScale = Time.timeScale;
        bool originalBackground = Application.runInBackground;
        bool originalContentSelected = contentTab.ClassListContains("is-selected");
        PanelType originalPanel = panels.CurrentPanel;
        string folder = Path.GetFullPath("Temp/PursuitDistanceQA");
        string screenshot = Path.Combine(folder, "upgrade-content.png");
        string paidSpeedEffect = null;
        string paidAccelerationEffect = null;
        string paidAccelerationTime = null;
        float repeatDelay = (float)Field(panel, "repeatStartDelaySeconds");
        float repeatInterval = (float)Field(panel, "repeatIntervalSeconds");
        int cancellationWaitMs = Mathf.CeilToInt((repeatDelay + repeatInterval * 2f + .15f) * 1000f);

        try
        {
            Application.runInBackground = true;
            progression.GetType().GetField("persistProgression", InstanceMembers).SetValue(progression, false);
            Time.timeScale = 0f;
            Click(root.Q<Button>("upgradeNav"));
            await Task.Delay(100);
            Check(!root.Q("upgradePanel").ClassListContains("hidden") && Visible(root.Q("upgradePanel")),
                "Actual bottom upgrade button opens the upgrade screen");

            Click(commonTab);
            await Task.Delay(60);
            Check(VisibleRows(rows).Length == 8 && VisibleRows(rows).All(x => !IsContent(x)),
                "Common tab displays the original eight upgrade rows");
            Check(commonTab.ClassListContains("is-selected") && !contentTab.ClassListContains("is-selected"),
                "Common tab alone has the selected underline class");

            Click(contentTab);
            await Task.Delay(60);
            Check(VisibleRows(rows).Length == 2 && VisibleRows(rows).All(IsContent),
                "Content tab displays only the two pursuit rows");
            Check(contentTab.ClassListContains("is-selected") && !commonTab.ClassListContains("is-selected"),
                "Content tab alone has the selected underline class");
            Check(Visible(root.Q("contentUpgradeSection")) && root.Q<Label>(className: "content-section-title").text == "현상금 추적",
                "Content section is labelled 현상금 추적");
            Check(rows[MainShipUpgradeType.PursuitMaxSpeed].Q<Label>(className: "upgrade-name").text == "최대 추격 속도" &&
                  rows[MainShipUpgradeType.PursuitAcceleration].Q<Label>(className: "upgrade-name").text == "가속력",
                "Pursuit rows use the configured player-facing names");
            VerifyLabels(rows, stats, speed.Data, acceleration.Data);

            SetPoints(progression, 2);
            await Task.Delay(30);
            SendDown(speedButton);
            Check(ActiveHoldCount(panel) == 1, "Pointer down arms the speed hold through its real UI callback");
            Click(commonTab);
            Check(ActiveHoldCount(panel) == 0, "Switching category cancels all held upgrade input");
            await Task.Delay(cancellationWaitMs);
            Check(speed.Data.level == speed.Level && Mathf.Approximately(stats.pursuitMaxSpeed, originalSpeed) &&
                  bank.GetCurrency(CurrencyType.Gold) == originalGold,
                "Cancelled hidden speed hold cannot purchase after the repeat delay");

            Click(contentTab);
            await Task.Delay(40);
            SendDown(accelerationButton);
            Check(ActiveHoldCount(panel) == 1, "Pointer down arms the acceleration hold");
            Click(root.Q<Button>("skillsNav"));
            Check(root.Q("upgradePanel").ClassListContains("hidden") && ActiveHoldCount(panel) == 0,
                "Switching the bottom screen hides upgrades and cancels held input");
            await Task.Delay(cancellationWaitMs);
            Check(acceleration.Data.level == acceleration.Level && Mathf.Approximately(stats.pursuitAcceleration, originalAcceleration) &&
                  bank.GetCurrency(CurrencyType.Gold) == originalGold,
                "Inactive upgrade screen cannot continue its cancelled acceleration hold");

            Click(root.Q<Button>("upgradeNav"));
            await Task.Delay(60);
            Click(contentTab);
            SetPoints(progression, 0);
            await Task.Delay(40);
            Check(!speedButton.enabledInHierarchy && !accelerationButton.enabledInHierarchy &&
                  rows[MainShipUpgradeType.PursuitMaxSpeed].Q<Label>("actionLabel").text == "포인트 부족" &&
                  rows[MainShipUpgradeType.PursuitAcceleration].Q<Label>("actionLabel").text == "포인트 부족",
                "Both pursuit buttons disable and explain insufficient stat points");
            SendDown(speedButton);
            SendUp(speedButton);
            await Task.Delay(30);
            Check(speed.Data.level == speed.Level && Mathf.Approximately(stats.pursuitMaxSpeed, originalSpeed) &&
                  bank.GetCurrency(CurrencyType.Gold) == originalGold,
                "Pointer input on an unaffordable upgrade spends nothing and changes no stat");

            SetPoints(progression, 2);
            await Task.Delay(30);
            Check(speedButton.enabledInHierarchy && accelerationButton.enabledInHierarchy,
                "ProgressionChangedEvent enables upgrades with available points");
            long beforeSpeedGold = bank.GetCurrency(CurrencyType.Gold);
            await PointerClick(speedButton);
            Check(speed.Data.level == speed.Level + 1 && Mathf.Approximately(stats.pursuitMaxSpeed, originalSpeed + speed.Increase) &&
                  bank.GetCurrency(CurrencyType.Gold) == beforeSpeedGold && progression.AvailablePoints == 1,
                "Paused but active speed button consumes one stat point without gold");
            VerifyGrowth(speed, "Speed");
            VerifyLabels(rows, stats, speed.Data, acceleration.Data);
            paidSpeedEffect = EffectText(rows[MainShipUpgradeType.PursuitMaxSpeed]);

            long beforeAccelerationGold = bank.GetCurrency(CurrencyType.Gold);
            await PointerClick(accelerationButton);
            Check(acceleration.Data.level == acceleration.Level + 1 && Mathf.Approximately(stats.pursuitAcceleration, originalAcceleration + acceleration.Increase) &&
                  bank.GetCurrency(CurrencyType.Gold) == beforeAccelerationGold && progression.AvailablePoints == 0,
                "Paused but active acceleration button consumes one stat point without gold");
            VerifyGrowth(acceleration, "Acceleration");
            VerifyLabels(rows, stats, speed.Data, acceleration.Data);
            paidAccelerationEffect = EffectText(rows[MainShipUpgradeType.PursuitAcceleration]);
            paidAccelerationTime = rows[MainShipUpgradeType.PursuitAcceleration].Q<Label>("detail").text;
            Check(Time.timeScale == 0f, "Upgrade input uses unscaled UI time without unpausing gameplay");

            JsonUtility.FromJsonOverwrite(originalProgression, progression);
            SetPoints(progression, progression.AvailablePoints);
            RestoreData(bank, manager, speed, acceleration, originalSpeed, originalAcceleration, originalGold);
            Click(contentTab);
            await Task.Delay(150);
            VerifyLabels(rows, stats, speed.Data, acceleration.Data);
            Check(VisibleRows(rows).Length == 2, "Restored screenshot state still displays only the pursuit rows");
            Directory.CreateDirectory(folder);
            DateTime captureRequested = DateTime.UtcNow;
            ScreenCapture.CaptureScreenshot(screenshot);
            double captureDeadline = EditorApplication.timeSinceStartup + 4d;
            while ((!File.Exists(screenshot) || File.GetLastWriteTimeUtc(screenshot) < captureRequested) &&
                   EditorApplication.timeSinceStartup < captureDeadline)
                await Task.Delay(50);
            Check(File.Exists(screenshot) && File.GetLastWriteTimeUtc(screenshot) >= captureRequested,
                "Native ScreenCapture wrote the content-tab screenshot");
            string report = string.Join("\n", checks) + "\nPaid speed effect: " + paidSpeedEffect +
                "\nPaid acceleration effect: " + paidAccelerationEffect + "\nPaid acceleration detail: " + paidAccelerationTime;
            File.WriteAllText(Path.Combine(folder, "upgrade-ui-report.txt"), report);
            return new { checks = checks.ToArray(), screenshot, paidSpeedEffect, paidAccelerationEffect, paidAccelerationTime,
                restoredSpeed = stats.pursuitMaxSpeed, restoredAcceleration = stats.pursuitAcceleration, restoredGold = bank.GetCurrency(CurrencyType.Gold) };
        }
        finally
        {
            try
            {
                CancelAllHolds(panel);
                JsonUtility.FromJsonOverwrite(originalProgression, progression);
                SetPoints(progression, progression.AvailablePoints);
                RestoreData(bank, manager, speed, acceleration, originalSpeed, originalAcceleration, originalGold);
                panels.ClickPanelButton(PanelType.Upgrade);
                await Task.Delay(40);
                Click(originalContentSelected ? contentTab : commonTab);
                panels.ClickPanelButton(originalPanel);
            }
            finally
            {
                Time.timeScale = originalTimeScale;
                Application.runInBackground = originalBackground;
            }
        }
    }

    private static void Click(Button button)
    {
        if (button == null || !button.enabledInHierarchy || !Visible(button) || button.clickable == null)
            throw new InvalidOperationException("Unavailable clickable button: " + button?.name);

        MethodInfo method = typeof(Clickable).GetMethods(InstanceMembers).FirstOrDefault(x =>
            x.Name == "SimulateSingleClick" && x.GetParameters().All(p => typeof(EventBase).IsAssignableFrom(p.ParameterType) || p.ParameterType == typeof(int)));
        if (method == null)
            throw new MissingMethodException("Clickable.SimulateSingleClick was not found. Inspect ProbeInput().");
        using (NavigationSubmitEvent evt = NavigationSubmitEvent.GetPooled())
        {
            evt.target = button;
            object[] args = method.GetParameters().Select(p => p.ParameterType == typeof(int) ? (object)0 : evt).ToArray();
            method.Invoke(button.clickable, args);
        }
    }

    private static void SendDown(Button button)
    {
        var systemEvent = new Event { type = EventType.MouseDown, button = 0, mousePosition = button.worldBound.center };
        using (PointerDownEvent evt = PointerDownEvent.GetPooled(systemEvent)) button.SendEvent(evt);
    }

    private static void SendUp(Button button)
    {
        var systemEvent = new Event { type = EventType.MouseUp, button = 0, mousePosition = button.worldBound.center };
        using (PointerUpEvent evt = PointerUpEvent.GetPooled(systemEvent)) button.SendEvent(evt);
    }

    private static async Task PointerClick(Button button)
    {
        Check(button.enabledInHierarchy && Visible(button), "Paid upgrade button is visible and enabled");
        SendDown(button);
        await Task.Delay(20);
        SendUp(button);
        await Task.Delay(30);
    }

    private static int ActiveHoldCount(UpgradeToolkitPanel panel)
    {
        int active = 0;
        foreach (object hold in (IEnumerable)Field(panel, "holds"))
            if ((int)Field(hold, "pointerId") >= 0 || Field(hold, "repeat") != null) active++;
        return active;
    }

    private static void CancelAllHolds(UpgradeToolkitPanel panel)
    {
        foreach (object hold in (IEnumerable)Field(panel, "holds"))
            hold.GetType().GetMethod("Cancel", InstanceMembers).Invoke(hold, null);
    }

    private static void SetPoints(PlayerProgressionManager progression, int amount)
    {
        progression.GetType().GetField("availablePoints", InstanceMembers).SetValue(progression, amount);
        Bus<PlayerProgressionChangedEvent>.Raise(new PlayerProgressionChangedEvent(progression.Level,
            progression.Experience, progression.RequiredExperience, amount, 0));
    }

    private static void SetGold(CurrencyManager bank, long amount)
    {
        long previous = bank.GetCurrency(CurrencyType.Gold);
        ((long[])Field(bank, "currencyAmounts"))[(int)CurrencyType.Gold] = amount;
        Bus<CurrencyChangedEvent>.Raise(new CurrencyChangedEvent(CurrencyType.Gold, amount, previous));
    }

    private static void RestoreData(CurrencyManager bank, ShipUpgradeManager manager, GrowthSnapshot speed,
        GrowthSnapshot acceleration, float speedValue, float accelerationValue, long gold)
    {
        speed.Restore();
        acceleration.Restore();
        manager.MainShipUpgradeData.pursuitMaxSpeed = speedValue;
        manager.MainShipUpgradeData.pursuitAcceleration = accelerationValue;
        SetGold(bank, gold);
        Bus<UpgradeEvent>.Raise(new UpgradeEvent(manager.MainShipUpgradeData));
    }

    private static void VerifyGrowth(GrowthSnapshot snapshot, string label)
    {
        long expectedCost = snapshot.Cost;
        Check(snapshot.Data.CurrentCost == expectedCost &&
              Mathf.Approximately(snapshot.Data.IncreaseValue, snapshot.Increase * snapshot.Data.increaseGrowthRate),
            label + " upgrade keeps unused currency cost and applies the configured stat increment growth");
    }

    private static void VerifyLabels(Dictionary<MainShipUpgradeType, VisualElement> rows, MainShipUpgradeData data,
        UpgradeGrowthData speed, UpgradeGrowthData acceleration)
    {
        VisualElement speedRow = rows[MainShipUpgradeType.PursuitMaxSpeed];
        VisualElement accelerationRow = rows[MainShipUpgradeType.PursuitAcceleration];
        Check(EffectText(speedRow) == $"{data.pursuitMaxSpeed:0.##} → {data.pursuitMaxSpeed + speed.IncreaseValue:0.##} 거리/초" &&
              EffectText(accelerationRow) == $"{data.pursuitAcceleration:0.##} → {data.pursuitAcceleration + acceleration.IncreaseValue:0.##} 거리/초²",
            "Current/next pursuit effect labels match the live upgrade data");
        string currentSeconds = Seconds(data.pursuitMaxSpeed, data.pursuitAcceleration);
        string nextSeconds = Seconds(data.pursuitMaxSpeed, data.pursuitAcceleration + acceleration.IncreaseValue);
        Check(accelerationRow.Q<Label>("detail").text == $"최고 속도 도달 {currentSeconds} → {nextSeconds}",
            "Acceleration detail recomputes seconds to the current maximum speed");
        Check(speedRow.Q<Label>("cost").text == "1 포인트" &&
              accelerationRow.Q<Label>("cost").text == "1 포인트",
            "Pursuit cost labels show one stat point");
    }

    private static string Seconds(float speed, float acceleration) => acceleration > 0f ? $"{Mathf.Max(0f, speed) / acceleration:0.##}초" : "도달 불가";
    private static string EffectText(VisualElement row) => row.Q<Label>("currentValue").text + " → " + row.Q<Label>("nextValue").text;
    private static bool IsContent(MainShipUpgradeType type) => type == MainShipUpgradeType.PursuitMaxSpeed || type == MainShipUpgradeType.PursuitAcceleration;
    private static MainShipUpgradeType[] VisibleRows(Dictionary<MainShipUpgradeType, VisualElement> rows) =>
        rows.Where(x => !x.Value.ClassListContains("hidden") && Visible(x.Value)).Select(x => x.Key).ToArray();

    private static bool Visible(VisualElement element)
    {
        if (element == null || element.panel == null) return false;
        for (VisualElement current = element; current != null; current = current.parent)
            if (current.resolvedStyle.display == DisplayStyle.None || current.resolvedStyle.visibility == Visibility.Hidden) return false;
        return true;
    }

    private static object Field(object value, string name) => value.GetType().GetField(name, InstanceMembers).GetValue(value);
    private static void Check(bool success, string message)
    {
        if (!success) throw new InvalidOperationException("FAILED: " + message + "\n" + string.Join("\n", checks));
        checks.Add("PASS: " + message);
    }
}

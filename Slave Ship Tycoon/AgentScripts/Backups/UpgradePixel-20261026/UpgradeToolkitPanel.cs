using System;
using System.Collections.Generic;
using SB.Core.EventBus;
using SB.Scripts.Upgrade;
using SB.Scripts.Currency;
using UnityEngine;
using UnityEngine.UIElements;

namespace SB.UI.InGame
{
    [DisallowMultipleComponent]
    public sealed class UpgradeToolkitPanel : MonoBehaviour
    {
        [Serializable] public sealed class UpgradeRow
        {
            public MainShipUpgradeType upgradeType;
            public string displayName;
        }
        [Header("References")]
        [SerializeField] private UIDocument document;
        [SerializeField] private ShipUpgradeManager upgradeManager;
        [SerializeField, Tooltip("강화 비용 충족 여부를 표시하는 재화 매니저")] private CurrencyManager currencyManager;
        [SerializeField] private UpgradeRow[] upgradeRows;
        [Header("Input (unscaled seconds)")]
        [SerializeField, Min(0)] private float repeatStartDelaySeconds = 0.35f;
        [SerializeField, Min(0.01f)] private float repeatIntervalSeconds = 0.1f;
        [SerializeField, Min(0)] private float dragCancelDistance = 12f;
        [SerializeField, Min(0.01f)] private float feedbackSeconds = 0.25f;

        private readonly Dictionary<MainShipUpgradeType, VisualElement> rows = new Dictionary<MainShipUpgradeType, VisualElement>();
        private readonly List<ToolkitHoldRepeatInput> holds = new List<ToolkitHoldRepeatInput>();
        private readonly Dictionary<MainShipUpgradeType, IVisualElementScheduledItem> flashes = new Dictionary<MainShipUpgradeType, IVisualElementScheduledItem>();
        private VisualElement root;
        private Button commonUpgradeTab;
        private Button contentUpgradeTab;
        private VisualElement contentUpgradeSection;
        private VisualElement upgradeHint;
        private ScrollView maintenanceScroll;
        private bool showContentUpgrades;

        private void OnEnable()
        {
            if (document == null || upgradeManager == null || currencyManager == null)
            { Debug.LogError("UpgradeToolkitPanel의 참조를 연결하세요.", this); return; }
            root = document.rootVisualElement;
            VisualElement container = root.Q("upgradeRows");
            commonUpgradeTab = root.Q<Button>("commonUpgradeTab");
            contentUpgradeTab = root.Q<Button>("contentUpgradeTab");
            contentUpgradeSection = root.Q("contentUpgradeSection");
            upgradeHint = root.Q("upgradeHint");
            maintenanceScroll = root.Q<ScrollView>("maintenanceScroll");
            if (container == null || commonUpgradeTab == null || contentUpgradeTab == null ||
                contentUpgradeSection == null || upgradeHint == null || maintenanceScroll == null)
            { Debug.LogError("UpgradeToolkitPanel의 강화 탭과 목록 요소를 확인하세요.", this); return; }
            container.Clear(); rows.Clear();
            foreach (UpgradeRow definition in upgradeRows)
            {
                var row = new VisualElement(); row.AddToClassList("upgrade-row");
                var copy = new VisualElement(); copy.AddToClassList("upgrade-copy");
                var heading = new VisualElement(); heading.AddToClassList("upgrade-heading");
                var nameLabel = new Label(definition.displayName); nameLabel.AddToClassList("upgrade-name"); heading.Add(nameLabel);
                var level = new Label { name = "level" }; level.AddToClassList("upgrade-level"); heading.Add(level);
                copy.Add(heading);
                var effect = new Label { name = "effect" }; effect.AddToClassList("upgrade-effect"); copy.Add(effect);
                if (definition.upgradeType == MainShipUpgradeType.PursuitAcceleration)
                {
                    var detail = new Label { name = "detail" }; detail.AddToClassList("upgrade-detail"); copy.Add(detail);
                }
                row.Add(copy);
                var action = new Button { name = "upgradeAction", tooltip = "짧게 누르면 1회, 길게 누르면 연속 강화" };
                action.AddToClassList("harbor-button"); action.AddToClassList("upgrade-action");
                var cost = new Label { name = "cost", pickingMode = PickingMode.Ignore }; cost.AddToClassList("upgrade-cost"); action.Add(cost);
                var caption = new Label { name = "actionLabel", pickingMode = PickingMode.Ignore }; caption.AddToClassList("upgrade-action-label"); action.Add(caption);
                row.Add(action); container.Add(row); rows.Add(definition.upgradeType, row);
                MainShipUpgradeType type = definition.upgradeType;
                holds.Add(new ToolkitHoldRepeatInput(action, () => TryUpgrade(type), false, repeatStartDelaySeconds, repeatIntervalSeconds, dragCancelDistance));
            }
            commonUpgradeTab.clicked += ShowCommonUpgrades;
            contentUpgradeTab.clicked += ShowContentUpgrades;
            Bus<UpgradeEvent>.OnEvent += OnUpgradeChanged;
            Bus<CurrencyChangedEvent>.OnEvent += OnCurrencyChanged;
            Refresh();
            SetUpgradeCategory(showContentUpgrades);
        }
        private void Start() => Refresh();
        private void OnDisable()
        {
            Bus<UpgradeEvent>.OnEvent -= OnUpgradeChanged;
            Bus<CurrencyChangedEvent>.OnEvent -= OnCurrencyChanged;
            if (commonUpgradeTab != null) commonUpgradeTab.clicked -= ShowCommonUpgrades;
            if (contentUpgradeTab != null) contentUpgradeTab.clicked -= ShowContentUpgrades;
            foreach (var hold in holds) hold.Dispose();
            holds.Clear();
            foreach (var flash in flashes.Values) flash.Pause();
            flashes.Clear();
            if (root == null) return;
        }
        public void SetVisible(bool visible)
        {
            if (document == null) return;
            document.rootVisualElement.Q("upgradePanel")?.EnableInClassList("hidden", !visible);
            if (!visible) foreach (var hold in holds) hold.Cancel();
        }
        private void ShowCommonUpgrades() => SetUpgradeCategory(false);
        private void ShowContentUpgrades() => SetUpgradeCategory(true);
        private void SetUpgradeCategory(bool content)
        {
            foreach (var hold in holds) hold.Cancel();
            showContentUpgrades = content;
            commonUpgradeTab.EnableInClassList("is-selected", !content);
            contentUpgradeTab.EnableInClassList("is-selected", content);
            contentUpgradeSection.EnableInClassList("hidden", !content);
            upgradeHint.EnableInClassList("hidden", !content);
            foreach (var row in rows)
                row.Value.EnableInClassList("hidden", IsContentUpgrade(row.Key) != content);
            maintenanceScroll.scrollOffset = Vector2.zero;
        }
        private static bool IsContentUpgrade(MainShipUpgradeType type) =>
            type == MainShipUpgradeType.PursuitMaxSpeed || type == MainShipUpgradeType.PursuitAcceleration;
        private bool TryUpgrade(MainShipUpgradeType type)
        {
            bool success = upgradeManager.TryUpgrade(type);
            VisualElement row = rows[type];
            row.EnableInClassList("is-success", success);
            row.EnableInClassList("is-failure", !success);
            if (!success) row.Q<Label>("actionLabel").text = "강화 불가";
            if (flashes.TryGetValue(type, out var previous)) previous.Pause();
            flashes[type] = row.schedule.Execute(() =>
            {
                row.RemoveFromClassList("is-success"); row.RemoveFromClassList("is-failure"); RefreshRow(type, row);
            }).StartingIn((long)(feedbackSeconds * 1000));
            return success;
        }
        private void OnUpgradeChanged(UpgradeEvent evt) => Refresh();
        private void OnCurrencyChanged(CurrencyChangedEvent evt) => Refresh();
        private void Refresh()
        {
            if (upgradeManager == null) return;
            foreach (var row in rows) RefreshRow(row.Key, row.Value);
        }
        private void RefreshRow(MainShipUpgradeType type, VisualElement row)
        {
            UpgradeGrowthData growth = upgradeManager.GetTargetUpdateData(type);
            Button action = row.Q<Button>("upgradeAction");
            if (growth == null)
            {
                action.SetEnabled(false); row.Q<Label>("actionLabel").text = "설정 없음";
                return;
            }
            bool canAfford = growth.CurrentCost > 0 && currencyManager.GetCurrency(growth.currencyType) >= growth.CurrentCost;
            action.SetEnabled(canAfford);
            row.Q<Label>("actionLabel").text = canAfford ? "강화 +" : "재화 부족";
            row.Q<Label>("level").text = $"Lv. {growth.level}";
            row.Q<Label>("cost").text = $"{CurrencyTextFormatter.Format(growth.CurrentCost)} {CurrencyTextFormatter.FormatName(growth.currencyType)}";
            MainShipUpgradeData data = upgradeManager.MainShipUpgradeData;
            float current = type switch
            {
                MainShipUpgradeType.Health => data.health,
                MainShipUpgradeType.AttackPowerPercent => data.attackPowerPercent,
                MainShipUpgradeType.AttackSpeedPercent => data.attackSpeedPercent,
                MainShipUpgradeType.CargoCapacity => data.cargoCapacity,
                MainShipUpgradeType.Luck => data.luck,
                MainShipUpgradeType.CommanderGaugeMax => data.commanderGaugeMax,
                MainShipUpgradeType.CommanderGaugeRecoveryPerSecond => data.commanderGaugeRecoveryPerSecond,
                MainShipUpgradeType.HealthRecoveryPerSecond => data.healthRecoveryPerSecond,
                MainShipUpgradeType.PursuitMaxSpeed => data.pursuitMaxSpeed,
                MainShipUpgradeType.PursuitAcceleration => data.pursuitAcceleration,
                _ => 0
            };
            if (type == MainShipUpgradeType.PursuitMaxSpeed || type == MainShipUpgradeType.PursuitAcceleration)
            {
                string pursuitUnit = type == MainShipUpgradeType.PursuitMaxSpeed ? "거리/초" : "거리/초²";
                row.Q<Label>("effect").text = $"{current:0.##} → {current + growth.IncreaseValue:0.##} {pursuitUnit}";
                if (type == MainShipUpgradeType.PursuitAcceleration)
                    row.Q<Label>("detail").text = $"최고 속도 도달 {FormatAccelerationTime(data.pursuitMaxSpeed, current)} → {FormatAccelerationTime(data.pursuitMaxSpeed, current + growth.IncreaseValue)}";
                return;
            }
            bool isPercent = type == MainShipUpgradeType.AttackPowerPercent || type == MainShipUpgradeType.AttackSpeedPercent || type == MainShipUpgradeType.Luck;
            bool isPerSecond = type == MainShipUpgradeType.CommanderGaugeRecoveryPerSecond || type == MainShipUpgradeType.HealthRecoveryPerSecond;
            bool isAdditional = type == MainShipUpgradeType.AttackPowerPercent || type == MainShipUpgradeType.AttackSpeedPercent || type == MainShipUpgradeType.HealthRecoveryPerSecond;
            string unit = isPercent ? "%" : isPerSecond ? "/초" : "";
            row.Q<Label>("effect").text = $"{(isAdditional ? "추가 " : "")}{current:0.##}{unit} → {current + growth.IncreaseValue:0.##}{unit}";
        }
        private static string FormatAccelerationTime(float maxSpeed, float acceleration) =>
            acceleration > 0f ? $"{Mathf.Max(0f, maxSpeed) / acceleration:0.##}초" : "도달 불가";
    }
}

using System.Collections.Generic;
using SB.Core.EventBus;
using SB.Scripts;
using SB.Scripts.Commander;
using SB.Scripts.Fleet;
using UnityEngine;
using UnityEngine.UIElements;

namespace SB.UI.Fleet
{
    public sealed partial class FleetToolkitScreen
    {
        private readonly Dictionary<CommanderSkillData, Button> fruitCards = new();
        private CommanderSkillManager skillManager;
        private CommanderSkillData selectedFruit;
        private int selectedCaptainIndex = -1;
        private bool showCaptainFruits;
        private bool openFruitTabOnEnable;

        public bool IsCaptainFruitTabOpen => showCaptainFruits;
        public event System.Action CaptainFruitTabChanged;

        public void OpenCaptainFruitTab() => RequestFleetTab(true);
        public void OpenShipTab() => RequestFleetTab(false);

        private void RequestFleetTab(bool fruits)
        {
            if (isActiveAndEnabled && screen?.Q("fruitGrid") != null)
                ShowFleetTab(fruits);
            else
                openFruitTabOnEnable = fruits;
        }

        private void BindCaptainFruitPanel()
        {
            skillManager = FindFirstObjectByType<CommanderSkillManager>();
            screen.Q<Button>("shipTab").clicked += ShowShipTab;
            screen.Q<Button>("fruitTab").clicked += ShowFruitTab;
            screen.Q<Button>("assignFruitButton").clicked += AssignSelectedFruit;
            screen.Q<Button>("removeFruitButton").clicked += RemoveSelectedFruit;
            Bus<CommanderSkillLoadoutChangedEvent>.OnEvent += OnCaptainLoadoutChanged;
            selectedCaptainIndex = -1;
            selectedFruit = null;
            showCaptainFruits = openFruitTabOnEnable;
            openFruitTabOnEnable = false;

            VisualElement grid = screen.Q("fruitGrid");
            grid.Clear();
            fruitCards.Clear();
            if (skillManager == null) return;
            foreach (CommanderSkillData fruit in skillManager.AvailableSkills)
            {
                if (fruit == null || fruitCards.ContainsKey(fruit)) continue;
                var card = new Button(() => SelectFruit(fruit));
                card.AddToClassList("fruit-card");
                card.AddToClassList("fleet-inventory-card");
                var frame = new VisualElement { pickingMode = PickingMode.Ignore };
                frame.AddToClassList("fleet-card-frame");
                frame.RegisterCallback<GeometryChangedEvent>(SetSquareHeight);
                var equippedSurface = new VisualElement { pickingMode = PickingMode.Ignore };
                equippedSurface.AddToClassList("fruit-equipped-surface");
                frame.Add(equippedSurface);
                var icon = new VisualElement { name = "fruitIcon", pickingMode = PickingMode.Ignore };
                icon.AddToClassList("fruit-card-icon");
                ShipCardPresentation.SetIcon(icon, fruit.FruitIcon);
                frame.Add(icon);
                card.Add(frame);
                var title = new Label(fruit.FruitName) { pickingMode = PickingMode.Ignore };
                title.AddToClassList("fruit-card-title");
                card.Add(title);
                var owner = new Label { name = "fruitOwner", pickingMode = PickingMode.Ignore };
                owner.AddToClassList("fruit-card-owner");
                card.Add(owner);
                grid.Add(card);
                fruitCards.Add(fruit, card);
            }
        }

        private void UnbindCaptainFruitPanel()
        {
            Bus<CommanderSkillLoadoutChangedEvent>.OnEvent -= OnCaptainLoadoutChanged;
            if (screen?.Q<Button>("shipTab") is not Button shipTab) return;
            shipTab.clicked -= ShowShipTab;
            screen.Q<Button>("fruitTab").clicked -= ShowFruitTab;
            screen.Q<Button>("assignFruitButton").clicked -= AssignSelectedFruit;
            screen.Q<Button>("removeFruitButton").clicked -= RemoveSelectedFruit;
        }

        private void OnCaptainLoadoutChanged(CommanderSkillLoadoutChangedEvent evt) => RefreshCaptainFruits();

        private void ShowShipTab() => ShowFleetTab(false);
        private void ShowFruitTab() => ShowFleetTab(true);

        private void ShowFleetTab(bool fruits)
        {
            if (showCaptainFruits == fruits) return;
            ClearShipDrag();
            removableClickSlot = -1;
            showCaptainFruits = fruits;
            if (fruits && IsSelectableCaptain(selectedSlotIndex))
                selectedCaptainIndex = selectedSlotIndex;
            else if (!fruits && IsSelectableCaptain(selectedCaptainIndex) &&
                selectedCaptainIndex != selectedSlotIndex)
            {
                selectedSlotIndex = selectedCaptainIndex;
                selectedEscort = null;
                statusLabel.text = "함선을 선택하면 이 칸에 배치됩니다.";
            }
            screen.Q<ScrollView>("inventoryScroll").scrollOffset = Vector2.zero;
            Refresh();
            CaptainFruitTabChanged?.Invoke();
        }

        private static void AddCaptainFruitBadge(Button slot)
        {
            slot.Insert(0, new CaptainFruitBackdrop());
            var badge = new VisualElement { name = "captainFruitBadge", pickingMode = PickingMode.Ignore };
            badge.AddToClassList("captain-fruit-badge");
            badge.generateVisualContent += context => DrawFruitTab(badge, context.painter2D);
            var icon = new VisualElement { name = "fruitIcon", pickingMode = PickingMode.Ignore };
            icon.AddToClassList("captain-fruit-tab-icon");
            badge.Add(icon);
            slot.Add(badge);
        }

        private static void DrawFruitTab(VisualElement tab, Painter2D painter)
        {
            float width = tab.layout.width;
            float height = tab.layout.height;
            if (width < 12f || height < 12f) return;

            painter.fillColor = new Color32(31, 36, 32, 255);
            painter.strokeColor = tab.parent.ClassListContains("is-selected")
                ? new Color32(196, 161, 94, 255) : new Color32(115, 106, 78, 255);
            painter.lineWidth = 2f;
            painter.BeginPath();
            painter.MoveTo(new Vector2(1f, height - 1f));
            painter.LineTo(new Vector2(1f, 9f));
            painter.LineTo(new Vector2(4f, 9f));
            painter.LineTo(new Vector2(4f, 5f));
            painter.LineTo(new Vector2(8f, 5f));
            painter.LineTo(new Vector2(8f, 1f));
            painter.LineTo(new Vector2(width - 1f, 1f));
            painter.LineTo(new Vector2(width - 1f, height - 1f));
            painter.ClosePath();
            painter.Fill();
            painter.Stroke();

            if (!tab.ClassListContains("is-empty")) return;
            float unit = Mathf.Max(1f, Mathf.Floor(height / 12f));
            Vector2 center = new Vector2(Mathf.Floor(width * 0.55f), Mathf.Floor(height * 0.58f));
            painter.fillColor = new Color32(77, 81, 67, 255);
            painter.BeginPath();
            painter.MoveTo(center + new Vector2(-3, 0) * unit);
            painter.LineTo(center + new Vector2(-2, -2) * unit);
            painter.LineTo(center + new Vector2(0, -2) * unit);
            painter.LineTo(center + new Vector2(0, -4) * unit);
            painter.LineTo(center + new Vector2(3, -4) * unit);
            painter.LineTo(center + new Vector2(3, -3) * unit);
            painter.LineTo(center + new Vector2(1, -2) * unit);
            painter.LineTo(center + new Vector2(2, -2) * unit);
            painter.LineTo(center + new Vector2(3, 0) * unit);
            painter.LineTo(center + new Vector2(3, 2) * unit);
            painter.LineTo(center + new Vector2(2, 3) * unit);
            painter.LineTo(center + new Vector2(-2, 3) * unit);
            painter.LineTo(center + new Vector2(-3, 2) * unit);
            painter.ClosePath();
            painter.Fill();
        }

        private bool IsSelectableCaptain(int index) => index >= 0 && fleetManager.GetFormationAt(index) != null;

        private void SelectCaptain(int index)
        {
            if (!showCaptainFruits || !IsSelectableCaptain(index)) return;
            selectedCaptainIndex = index;
            Refresh();
        }

        private void SelectFruit(CommanderSkillData fruit)
        {
            selectedFruit = fruit;
            RefreshCaptainFruits();
        }

        private void AssignSelectedFruit()
        {
            if (selectedFruit == null || skillManager == null || !IsSelectableCaptain(selectedCaptainIndex)) return;
            skillManager.TryAssignCaptainFruit(selectedCaptainIndex, selectedFruit.SkillType);
            RefreshCaptainFruits();
        }

        private void RemoveSelectedFruit()
        {
            skillManager?.TryRemoveCaptainFruit(selectedCaptainIndex);
            RefreshCaptainFruits();
        }

        private void RefreshCaptainFruits()
        {
            if (screen?.Q<Button>("fruitTab") is not Button fruitTab) return;
            bool hasCaptain = IsSelectableCaptain(selectedCaptainIndex);
            screen.Q<Button>("shipTab").EnableInClassList("is-selected", !showCaptainFruits);
            fruitTab.EnableInClassList("is-selected", showCaptainFruits);
            screen.Q<Label>("inventoryHeading").text = showCaptainFruits ? "보유 열매" : "미편성 함선";
            inventoryGrid.EnableInClassList("hidden", showCaptainFruits);
            screen.Q("fruitGrid").EnableInClassList("hidden", !showCaptainFruits);
            screen.Q("shipActions").EnableInClassList("hidden", showCaptainFruits);
            screen.Q("fruitActions").EnableInClassList("hidden", !showCaptainFruits);
            statusLabel.EnableInClassList("hidden", showCaptainFruits);
            screen.Q("attackDetails").EnableInClassList("shows-fruit-details", showCaptainFruits && selectedFruit != null);
            Label fruitStatus = screen.Q<Label>("captainFruitStatus");
            fruitStatus.EnableInClassList("hidden", !showCaptainFruits);
            for (int i = 0; i < slots.Count; i++)
            {
                bool occupied = fleetManager.GetFormationAt(i) != null;
                BindFruitBadge(slots[i], occupied, occupied ? skillManager?.GetCaptainFruit(i) : null);
            }

            Label hint = screen.Q<Label>("fleetHint");
            if (!showCaptainFruits)
            {
                hint.text = "끌어서 위치 변경 · 두 번 눌러 편성 해제";
                return;
            }

            CommanderSkillData current = hasCaptain ? skillManager?.GetCaptainFruit(selectedCaptainIndex) : null;
            fruitStatus.text = hasCaptain
                ? current != null ? $"현재 열매 · {current.FruitName}" : "현재 열매 없음"
                : "열매를 먹일 함선을 선택하세요.";

            if (selectedFruit != null)
            {
                var passive = CaptainFruitPassive.Get(selectedFruit);
                screen.Q("selectedShipFrame").RemoveFromClassList("hidden");
                ShipCardPresentation.SetIcon(screen.Q("selectedShipIcon"), selectedFruit.FruitIcon);
                screen.Q<Label>("attackName").text = selectedFruit.DisplayName;
                screen.Q<Label>("attackRole").style.display = DisplayStyle.None;
                screen.Q<Label>("affectedSummary").style.display = DisplayStyle.None;
                screen.Q<Label>("attackDescription").text = selectedFruit.Description;
                string recommendedShip = CaptainFruitPassive.RecommendedShip(selectedFruit.SkillType);
                fruitStatus.text = $"패시브 · {passive.Name}\n{passive.Description}\n추천 · {recommendedShip}";
            }

            foreach (var entry in fruitCards)
            {
                int owner = skillManager.GetFruitCaptainIndex(entry.Key);
                bool owned = skillManager.OwnsFruit(entry.Key.SkillType);
                entry.Value.EnableInClassList("is-selected", entry.Key == selectedFruit);
                entry.Value.EnableInClassList("is-equipped", owner >= 0);
                entry.Value.Q("fruitIcon").style.opacity = owned ? 1f : 0.45f;
                entry.Value.Q<Label>("fruitOwner").text = !owned ? "미획득" : owner >= 0 ? "장착 중" : "미장착";
                entry.Value.tooltip = owner >= 0 ? GetCaptainName(owner) : entry.Key.DisplayName;
            }

            Button assign = screen.Q<Button>("assignFruitButton");
            int selectedOwner = skillManager?.GetFruitCaptainIndex(selectedFruit) ?? -1;
            assign.text = hasCaptain && selectedOwner >= 0 && selectedOwner != selectedCaptainIndex
                ? "선택한 함장으로 옮기기" : "함장에게 먹이기";
            bool ownsSelectedFruit = selectedFruit != null && skillManager != null &&
                skillManager.OwnsFruit(selectedFruit.SkillType);
            assign.SetEnabled(hasCaptain && ownsSelectedFruit && selectedFruit != current);
            screen.Q<Button>("removeFruitButton").SetEnabled(current != null);
            hint.text = selectedFruit == null
                ? "열매를 선택하세요."
                : !ownsSelectedFruit ? $"{selectedFruit.FruitName} 열매 · 적이 떨어뜨린 열쇠로 잡화점에서 획득"
                : $"{selectedFruit.FruitName} 열매 · 재사용 {selectedFruit.Cooldown:0.#}초";
        }

        private static void BindFruitBadge(Button slot, bool occupied, CommanderSkillData fruit)
        {
            VisualElement badge = slot.Q("captainFruitBadge");
            Sprite sprite = fruit != null ? fruit.FruitIcon : null;
            ShipCardPresentation.SetIcon(badge.Q("fruitIcon"), sprite);
            badge.EnableInClassList("hidden", !occupied);
            badge.EnableInClassList("is-empty", sprite == null);
            badge.MarkDirtyRepaint();
            slot.Q<CaptainFruitBackdrop>().SetFruit(fruit != null ? fruit.SkillType : CommanderSkillType.None);
        }

        private string GetCaptainName(int index) => $"{fleetManager.GetFormationAt(index)?.DisplayName} 함장";

    }
}

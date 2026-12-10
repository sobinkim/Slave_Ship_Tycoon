using System;
using System.Collections.Generic;
using SB.Scripts.Currency;
using SB.Scripts.Fleet;
using SB.Scripts.Visual;
using SB.UI.Fleet;
using UnityEngine.UIElements;

namespace SB.UI.Recruitment
{
    public sealed partial class RecruitmentToolkitScreen
    {
        private const float StarDoubleClickSeconds = 0.32f;
        private ConstellationCollection constellationCollection;
        private ConstellationChart observationChart;
        private ConstellationChart atlasChart;
        private UnityEngine.Coroutine atlasEntrance;
        private UnityEngine.Coroutine atlasExit;
        private VisualElement atlasPanel;
        private float atlasOffsetPercent;
        private bool returnToShopAfterAtlasExit;
        private UnityEngine.AudioClip starPlacementSound;
        private Constellation? displayedFocus;
        private IVisualElementScheduledItem observationClock;
        private Constellation atlasKind;
        private int selectedStar = -1;
        private readonly List<Button> workshopMaterials = new(ConstellationCollection.SynthesisCost);
        private float lastStarClick = float.NegativeInfinity;
        private bool drawingStars;
        private readonly List<(Button Button, Action Action)> constellationBindings = new();
        private readonly List<Constellation> observationRewards = new();

        public bool IsAtlasOpen { get; private set; }
        internal ConstellationCollection Constellations => constellationCollection ??= new ConstellationCollection();

        public void OpenAtlas()
        {
            if (!gameObject.activeInHierarchy) Open();
            if (root == null || IsFruitOfferOpen) return;
            if (atlasExit != null) ResetAtlasPanelMotion();
            SetAtlasOpen(true);
        }

        private void BindConstellations()
        {
            atlasPanel = root.Q("constellationPanel");
            observationChart = new ConstellationChart(showBackgroundStars: true);
            observationChart.AddToClassList("constellation-canvas");
            root.Q("observationChart").Add(observationChart);
            atlasChart = new ConstellationChart(PlaceSelectedStar, showBackgroundStars: true);
            atlasChart.AddToClassList("constellation-canvas");
            root.Q("atlasChart").Add(atlasChart);
            BindWorkshopStage();
            BindObservationStage();
            starPlacementSound ??= UnityEngine.Resources.Load<UnityEngine.AudioClip>("Constellation/StarPlacement");
            atlasKind = Constellations.Equipped ?? Constellations.Focus;

            BindConstellationButton("observationSingle", () => ObserveStars(1));
            BindConstellationButton("observationMulti", () => ObserveStars(ConstellationCollection.MultiDrawCount));
            BindConstellationButton("observationOdds", () => root.Q("observationOddsText").ToggleInClassList("hidden"));
            BindConstellationButton("observationResultClose", CloseObservationResult);
            BindConstellationButton("observationResultRepeat", () => ObserveStars(observationRewards.Count, repeating: true));
            BindConstellationButton("observationResultAtlas", OpenAtlas);
            BindConstellationButton("constellationClose", Close);
            BindConstellationButton("constellationPrevious", () => ChangeChart(-1));
            BindConstellationButton("constellationNext", () => ChangeChart(1));
            BindConstellationButton("constellationClearSelection", () => { ClearStarSelection(); RefreshAtlas(); });
            BindConstellationButton("constellationWorkshopOpen", () => SetWorkshopOpen(true));
            BindConstellationButton("constellationWorkshopBack", () => SetWorkshopOpen(false));
            BindConstellationButton("workshopAutoFill", AutoFillWorkshop);
            BindConstellationButton("workshopClear", () =>
            {
                if (workshopEffectRoutine != null) return;
                workshopMaterials.Clear();
                RefreshWorkshopSelection();
            });
            BindConstellationButton("workshopConfirm", ConfirmWorkshop);
            BindConstellationButton("constellationEquip", EquipConstellation);
            root.Q("observationResult").AddToClassList("hidden");
            SetAtlasOpen(false);
            observationClock = root.schedule.Execute(UpdateObservationClock).Every(100);
        }

        private void BindConstellationButton(string name, Action action)
        {
            Button button = root.Q<Button>(name);
            button.clicked += action;
            constellationBindings.Add((button, action));
        }

        private void UnbindConstellations()
        {
            StopObservationReveal();
            observationStage?.RemoveFromHierarchy();
            observationStage = null;
            UnbindWorkshopStage();
            ResetAtlasPanelMotion();
            atlasPanel = null;
            observationClock?.Pause();
            observationClock = null;
            foreach (var binding in constellationBindings) binding.Button.clicked -= binding.Action;
            constellationBindings.Clear();
            observationChart?.RemoveFromHierarchy();
            atlasChart?.RemoveFromHierarchy();
            observationChart = atlasChart = null;
            displayedFocus = null;
            IsAtlasOpen = false;
            ClearStarSelection();
        }

        private void SetAtlasOpen(bool open)
        {
            if (atlasChart == null) return;
            bool entering = open && !IsAtlasOpen;
            if (open && !root.Q("observationResult").ClassListContains("hidden")) CloseObservationResult();
            IsAtlasOpen = open;
            root.Q("constellationViewport").EnableInClassList("hidden", !open);
            root.Q("shopPanel").EnableInClassList("hidden", open);
            SetWorkshopOpen(false);
            if (open)
            {
                if (entering) PlayAtlasEntrance();
            }
            else
            {
                ResetAtlasPanelMotion();
                atlasChart.ResetMotion();
                RefreshObservation();
            }
            OpenStateChanged?.Invoke(true);
        }

        private void PlayAtlasEntrance()
        {
            var fleet = panelManager.GetPanelRoot(PanelType.Fleet)?.GetComponent<FleetToolkitScreen>();
            float duration = fleet != null ? fleet.EntranceDurationSeconds : FleetToolkitScreen.DefaultEntranceDuration;
            if (!UnityEngine.Application.isPlaying || duration <= 0f) return;
            SetAtlasOffset(100f);
            atlasEntrance = StartCoroutine(AnimateAtlasEntrance(duration));
        }

        private System.Collections.IEnumerator AnimateAtlasEntrance(float duration)
        {
            yield return FleetToolkitScreen.SlidePanelUp(duration, SetAtlasOffset);
            atlasPanel.style.translate = StyleKeyword.Null;
            atlasEntrance = null;
        }

        private bool TryExitAtlas(bool returnToShop)
        {
            if (!IsAtlasOpen || !UnityEngine.Application.isPlaying) return false;
            returnToShopAfterAtlasExit = returnToShop;
            if (atlasExit != null) return true;

            var fleet = panelManager.GetPanelRoot(PanelType.Fleet)?.GetComponent<FleetToolkitScreen>();
            float duration = fleet != null ? fleet.ExitDurationSeconds : FleetToolkitScreen.DefaultExitDuration;
            if (duration <= 0f) return false;
            if (atlasEntrance != null) StopCoroutine(atlasEntrance);
            atlasEntrance = null;
            atlasPanel.SetEnabled(false);
            atlasExit = StartCoroutine(AnimateAtlasExit(duration));
            return true;
        }

        private System.Collections.IEnumerator AnimateAtlasExit(float duration)
        {
            yield return FleetToolkitScreen.SlidePanelDown(duration, atlasOffsetPercent, SetAtlasOffset);
            atlasExit = null;
            if (returnToShopAfterAtlasExit) SetAtlasOpen(false);
            else gameObject.SetActive(false);
        }

        private void SetAtlasOffset(float offset)
        {
            atlasOffsetPercent = offset;
            atlasPanel.style.translate = new Translate(0, Length.Percent(offset), 0);
        }

        private void ResetAtlasPanelMotion()
        {
            if (atlasEntrance != null) StopCoroutine(atlasEntrance);
            if (atlasExit != null) StopCoroutine(atlasExit);
            atlasEntrance = null;
            atlasExit = null;
            atlasOffsetPercent = 0f;
            if (atlasPanel == null) return;
            atlasPanel.style.translate = StyleKeyword.Null;
            atlasPanel.SetEnabled(true);
        }

        private void RefreshObservation()
        {
            if (observationChart == null) return;
            var collection = Constellations;
            long balance = currencyManager.GetCurrency(CurrencyType.Diamond);
            int singleCost = ConstellationCollection.DiamondCost;
            int multiCost = singleCost * ConstellationCollection.MultiDrawCount;
            root.Q<Label>("observationSingleCost").text = $"{singleCost:N0} 다이아";
            root.Q<Label>("observationMultiCost").text = $"{multiCost:N0} 다이아";
            root.Q<Button>("observationSingle").SetEnabled(!drawingStars && balance >= singleCost);
            root.Q<Button>("observationMulti").SetEnabled(!drawingStars && balance >= multiCost);
            UpdateObservationClock();
            if (displayedFocus is Constellation focus) observationChart.Show(focus, collection.Chart(focus));
            root.Q<Label>("observationStatus").text = balance < singleCost
                ? $"1회 관측까지 다이아 {singleCost - balance:N0}개가 필요해요." : string.Empty;
            root.Q<Label>("observationResultDiamond").text = balance.ToString("N0");
            RefreshObservationRepeat(balance);
        }

        private void RefreshObservationRepeat(long balance)
        {
            int count = observationRewards.Count;
            int cost = count * ConstellationCollection.DiamondCost;
            var repeat = root.Q<Button>("observationResultRepeat");
            repeat.SetEnabled(count > 0 && !drawingStars && observationRevealRoutine == null && balance >= cost);
            repeat.tooltip = balance < cost ? $"다이아 {cost - balance:N0}개가 더 필요해요." : string.Empty;
        }

        private void UpdateObservationClock()
        {
            if (observationChart == null || IsAtlasOpen) return;
            long now = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
            long seconds = now / 1000;
            int remaining = ConstellationCollection.SecondsUntilObservationChanges(seconds);
            root.Q<Label>("observationCountdown").text = $"{remaining / 60:00}:{remaining % 60:00}";

            Constellation focus = ConstellationCollection.ObservationAt(seconds);
            if (displayedFocus != focus)
            {
                displayedFocus = focus;
                var focusName = root.Q<Label>("observationFocusName");
                focusName.text = $"{ConstellationArt.Name(focus)} · {ConstellationCollection.FocusChance}%";
                focusName.style.color = ConstellationArt.Tint(focus);
                var icon = root.Q("observationFocusIcon");
                icon.Clear();
                icon.Add(new ConstellationStar(focus));
                root.Q<Label>("observationNext").text = $"다음 · {ConstellationArt.Name(ConstellationCollection.Offset(focus, 1))}";
                root.Q<Label>("observationOddsText").text = $"{ConstellationArt.Name(focus)} {ConstellationCollection.FocusChance}% · 다른 두 별자리 각각 {(100 - ConstellationCollection.FocusChance) / 2}%";
                observationChart.Show(focus, Constellations.Chart(focus));
            }

            float timeLeft = remaining - now % 1000 / 1000f;
            float distanceFromChange = UnityEngine.Mathf.Min(timeLeft, ConstellationCollection.ObservationIntervalSeconds - timeLeft);
            observationChart.style.opacity = UnityEngine.Mathf.Lerp(0.28f, 1f, UnityEngine.Mathf.Clamp01(distanceFromChange / 0.65f));
        }

        private void ObserveStars(int count, bool repeating = false)
        {
            if (drawingStars || observationRevealRoutine != null || IsResultOpen != repeating) return;
            if (repeating && root.Q("observationResult").ClassListContains("hidden")) return;
            Constellation focus = Constellations.Focus;
            if (!repeating && displayedFocus != focus)
            {
                RefreshObservation();
                root.Q<Label>("observationStatus").text = "관측 대상이 바뀌었어요. 확인하고 다시 눌러주세요.";
                return;
            }
            drawingStars = true;
            bool succeeded;
            try { succeeded = Constellations.TryDraw(currencyManager, count, focus, observationRewards); }
            finally { drawingStars = false; }
            RefreshObservation();
            if (!succeeded) return;
            ShowObservationResult();
        }

        private void ShowObservationResult()
        {
            int count = observationRewards.Count;
            var cards = root.Q("observationResultCards");
            cards.Clear();
            foreach (Constellation reward in observationRewards)
            {
                var card = new VisualElement();
                card.AddToClassList("constellation-result-card");
                card.AddToClassList("is-pending");
                var tint = ConstellationArt.Tint(reward);
                card.Add(new ConstellationStar(reward, withHalo: true));
                var name = new Label(ConstellationArt.Name(reward));
                name.AddToClassList("constellation-name");
                name.style.color = tint;
                card.Add(name);
                var detail = new Label(Constellations.IsComplete(reward) ? "합성 재료" : string.Empty);
                detail.AddToClassList("constellation-muted");
                detail.AddToClassList("constellation-result-note");
                card.Add(detail);
                cards.Add(card);
            }
            root.Q<Label>("observationResultTitle").text = $"{count}회 관측 결과";
            root.Q<Label>("observationResultSummary").text = $"보관함에 별 {count}개를 넣었어요.";
            root.Q("observationResultSummary").style.opacity = 0f;
            root.Q<Label>("observationRepeatTitle").text = $"{count}회 다시 관측";
            root.Q<Label>("observationRepeatCost").text = $"{count * ConstellationCollection.DiamondCost:N0} 다이아";
            root.Q<ScrollView>("observationResultScroll").scrollOffset = UnityEngine.Vector2.zero;
            root.Q("observationResult").RemoveFromClassList("hidden");
            SetResultOpen(true);
            BeginObservationReveal(cards);
        }

        private void CloseObservationResult()
        {
            StopObservationReveal();
            root.Q("observationResult").AddToClassList("hidden");
            SetResultOpen(false);
        }

        private void ChangeChart(int direction)
        {
            atlasKind = ConstellationCollection.Offset(atlasKind, direction);
            ClearStarSelection();
            RefreshAtlas(direction);
        }

        private void ClearStarSelection()
        {
            selectedStar = -1;
            lastStarClick = float.NegativeInfinity;
        }

        private void SetWorkshopOpen(bool open)
        {
            StopWorkshopEffect();
            workshopMaterials.Clear();
            ClearStarSelection();
            workshopStage?.SetAmbientActive(open);
            root.Q("constellationAtlas").EnableInClassList("hidden", open);
            root.Q("constellationWorkshop").EnableInClassList("hidden", !open);
            if (open)
            {
                atlasChart.ResetMotion();
                RefreshWorkshop();
            }
            else if (IsAtlasOpen)
            {
                RebuildInventory();
                RefreshAtlas();
            }
        }

        private void ConfirmWorkshop()
        {
            if (workshopEffectRoutine != null) return;
            var materials = GetWorkshopMaterialKinds();
            if (!Constellations.TrySynthesize(materials, out Constellation? kind))
            {
                workshopMaterials.Clear();
                RefreshWorkshop();
                return;
            }
            BeginWorkshopEffect(kind, materials);
        }

        private void AutoFillWorkshop()
        {
            if (workshopEffectRoutine != null) return;
            var cards = root.Q("workshopCards");
            // Use material-only stars first and keep stars for unfinished charts when possible.
            for (int priority = 0; priority < 3 && workshopMaterials.Count < ConstellationCollection.SynthesisCost; priority++)
            {
                for (int i = 0; i < cards.childCount && workshopMaterials.Count < ConstellationCollection.SynthesisCost; i++)
                {
                    var card = (Button)cards[i];
                    var kind = (Constellation?)card.userData;
                    int materialPriority = !kind.HasValue ? 0 : Constellations.IsComplete(kind.Value) ? 1 : 2;
                    if (materialPriority == priority && !workshopMaterials.Contains(card)) workshopMaterials.Add(card);
                }
            }
            RefreshWorkshopSelection();
        }

        private void RefreshWorkshop()
        {
            var cards = root.Q("workshopCards");
            cards.Clear();
            foreach (Constellation kind in Constellations.Inventory)
                AddMaterialCard(cards, kind);
            for (int i = 0; i < Constellations.FusionStars; i++)
                AddMaterialCard(cards, null);
            root.Q<Label>("workshopInventoryCount").text = $"{cards.childCount:N0}개";
            RefreshWorkshopSelection();
        }

        private void AddMaterialCard(VisualElement cards, Constellation? kind)
        {
            var token = CreateStarToken(kind, null);
            token.userData = kind;
            token.clicked += () =>
            {
                if (workshopEffectRoutine != null) return;
                if (!workshopMaterials.Remove(token))
                {
                    if (workshopMaterials.Count >= ConstellationCollection.SynthesisCost) return;
                    workshopMaterials.Add(token);
                }
                RefreshWorkshopSelection();
            };
            cards.Add(token);
        }

        private Constellation?[] GetWorkshopMaterialKinds()
        {
            var kinds = new Constellation?[workshopMaterials.Count];
            for (int i = 0; i < kinds.Length; i++) kinds[i] = (Constellation?)workshopMaterials[i].userData;
            return kinds;
        }

        private void RefreshWorkshopSelection()
        {
            var cards = root.Q("workshopCards");
            int countNeeded = ConstellationCollection.SynthesisCost - workshopMaterials.Count;
            bool full = countNeeded == 0;
            for (int i = 0; i < cards.childCount; i++)
            {
                var card = (Button)cards[i];
                bool selected = workshopMaterials.Contains(card);
                card.EnableInClassList("is-selected", selected);
                card.SetEnabled(selected || !full);
            }

            var kinds = GetWorkshopMaterialKinds();
            var slots = root.Q("workshopSlots");
            for (int i = 0; i < slots.childCount; i++)
            {
                var slot = (Button)slots[i];
                bool filled = i < workshopMaterials.Count;
                if (slot.childCount > 1) slot.RemoveAt(1);
                slot.EnableInClassList("is-filled", filled);
                slot.SetEnabled(filled);
                if (filled) slot.Add(new ConstellationStar(kinds[i]));
            }

            root.Q("workshopAutoFill").SetEnabled(!full && workshopMaterials.Count < cards.childCount);
            root.Q("workshopClear").SetEnabled(workshopMaterials.Count > 0);
            var outcome = root.Q<Label>("workshopTarget");
            outcome.text = Constellations.IncompleteChartCount > 0 ? "미완성 별자리의 별 1개" : "무작위 별자리의 별 1개";
            outcome.style.color = WorkshopStage.Neutral;
            workshopStage.ResetOutcome();
            workshopStage.SetMaterials(kinds);
            ShowWorkshopFocus(null, full ? 0.62f : 0.24f);
            var confirm = root.Q<Button>("workshopConfirm");
            confirm.text = full ? "별빛 합성" : "별 합성";
            confirm.EnableInClassList("is-ready", full);
            confirm.SetEnabled(full);
            var status = root.Q<Label>("workshopStatus");
            status.RemoveFromClassList("is-success");
            status.RemoveFromClassList("is-failure");
            root.Q<Label>("workshopOdds").text =
                $"성공 {100 - ConstellationCollection.SynthesisFailureChance}% · 실패 {ConstellationCollection.SynthesisFailureChance}%";
            status.text = cards.childCount == 0 ? "보관함에 재료로 쓸 별이 없어요."
                : full ? "실패해도 재료 별 5개가 소모돼요."
                : workshopMaterials.Count == 0 ? "별 카드를 눌러 재료를 넣으세요."
                : $"별 {countNeeded}개를 더 넣으세요. 선택한 별이나 슬롯을 누르면 뺄 수 있어요.";
        }

        private void ShowWorkshopFocus(Constellation? kind, float opacity)
        {
            var icon = root.Q("workshopFocusIcon");
            icon.Clear();
            icon.Add(new ConstellationStar(kind));
            icon.style.opacity = opacity;
        }

        private void SelectStar(int index)
        {
            float now = UnityEngine.Time.unscaledTime;
            int direction = 0;
            if (selectedStar == index && now - lastStarClick <= StarDoubleClickSeconds)
            {
                Constellation target = Constellations.Inventory[index];
                if (target != atlasKind)
                {
                    direction = ConstellationCollection.Offset(atlasKind, 1) == target ? 1 : -1;
                    atlasKind = target;
                }
                lastStarClick = float.NegativeInfinity;
            }
            else lastStarClick = now;
            selectedStar = index;
            RefreshAtlas(direction);
        }

        private void PlaceSelectedStar(int slot)
        {
            if (!Constellations.TryPlace(atlasKind, slot, selectedStar)) return;
            ClearStarSelection();
            RebuildInventory();
            RefreshAtlas();
            atlasChart.PulsePlacement(slot, Constellations.IsComplete(atlasKind));
            PlayRevealSound(starPlacementSound, 1f, 0.86f);
        }

        private void EquipConstellation()
        {
            if (Constellations.TryEquip(atlasKind)) RefreshAtlas();
        }

        private void RefreshAtlas(int direction = 0)
        {
            var collection = Constellations;
            string name = ConstellationArt.Name(atlasKind);
            bool complete = collection.IsComplete(atlasKind);
            bool equipped = collection.Equipped == atlasKind;
            Constellation? selectedKind = selectedStar >= 0 ? collection.Inventory[selectedStar] : null;
            bool differentChart = selectedKind.HasValue && selectedKind.Value != atlasKind;
            bool placing = selectedKind == atlasKind && !complete;
            var title = root.Q<Label>("constellationTitle");
            title.text = name;
            title.style.color = ConstellationArt.Tint(atlasKind);
            root.Q<Label>("constellationProgress").text = complete
                ? "완성" : $"배치한 별 {collection.PlacedCount(atlasKind)} / {ConstellationCollection.StarCount}";
            atlasChart.Show(atlasKind, collection.Chart(atlasKind), placing, direction);
            root.Q<Label>("constellationInstruction").text = differentChart ? "선택한 별을 더블클릭하면 해당 성도로 이동해요."
                : placing ? "빛나는 빈칸을 눌러 별을 놓으세요."
                : complete ? (equipped ? "함대에 장착 중" : "별자리를 장착할 수 있어요.")
                : "보관함에서 별을 하나 선택하세요.";
            root.Q<Label>("constellationSelection").text = selectedKind.HasValue
                ? $"{ConstellationArt.Name(selectedKind.Value)}의 별" : string.Empty;
            root.Q<Button>("constellationClearSelection").EnableInClassList("hidden", selectedStar < 0);
            string effect = ConstellationArt.Effect(atlasKind);
            root.Q<Label>("constellationEffect").text = complete ? $"{effect}\n장착 변경은 다음 전투부터 반영돼요." : effect;
            var equip = root.Q<Button>("constellationEquip");
            equip.EnableInClassList("hidden", !complete);
            equip.SetEnabled(!equipped);
            equip.text = equipped ? "장착 중" : $"{name} 장착";

            var inventory = root.Q("constellationInventory");
            for (int i = 0; i < inventory.childCount; i++)
                inventory[i].EnableInClassList("is-selected", (int)inventory[i].userData == selectedStar);
        }

        private void RebuildInventory()
        {
            var collection = Constellations;
            var inventory = root.Q("constellationInventory");
            inventory.Clear();
            for (int i = 0; i < collection.Inventory.Count; i++)
            {
                int index = i;
                Constellation kind = collection.Inventory[i];
                var token = CreateStarToken(kind, () => SelectStar(index));
                token.userData = index;
                inventory.Add(token);
            }
            root.Q<Label>("constellationInventoryCount").text = $"{inventory.childCount}개";
        }

        private static Button CreateStarToken(Constellation? kind, Action action)
        {
            string title = kind.HasValue ? ConstellationArt.Name(kind.Value) : "재료별";
            var token = new Button(action) { tooltip = $"{title}의 별" };
            token.AddToClassList("fleet-inventory-card");
            token.AddToClassList("constellation-token");
            var frame = new VisualElement { pickingMode = PickingMode.Ignore };
            frame.AddToClassList("fleet-card-frame");
            frame.generateVisualContent += context => ConstellationArt.DrawTokenLight(context, kind);
            frame.Add(new ConstellationStar(kind));
            token.Add(frame);
            var name = new Label(title) { pickingMode = PickingMode.Ignore };
            name.AddToClassList("constellation-token-name");
            token.Add(name);
            return token;
        }
    }
}

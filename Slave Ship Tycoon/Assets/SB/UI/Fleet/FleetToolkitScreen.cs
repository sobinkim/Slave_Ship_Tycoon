using System.Collections;
using System.Collections.Generic;
using System.Text;
using SB.Core.EventBus;
using SB.Scripts;
using SB.Scripts.AttackCompo;
using SB.Scripts.Fleet;
using SB.Scripts.Fleet.Effects;
using SB.Scripts.Visual;
using SB.UI.Recruitment;
using UnityEngine;
using UnityEngine.UIElements;

namespace SB.UI.Fleet
{
    [DisallowMultipleComponent, RequireComponent(typeof(UIDocument))]
    public sealed class FleetToolkitScreen : MonoBehaviour
    {
        private static readonly string[] GradeClasses =
        {
            "grade-common", "grade-uncommon", "grade-rare", "grade-epic", "grade-legendary"
        };

        [Header("References")]
        [SerializeField] private UIDocument document;
        [SerializeField] private PlayerFleetManager fleetManager;
        [SerializeField] private PannelManager panelManager;
        [SerializeField] private RecruitmentToolkitScreen recruitmentScreen;
        [SerializeField] private FleetMergeToolkitScreen mergeScreen;
        [SerializeField] private VisualTreeAsset cardTemplate;
        [SerializeField] private Sprite mainShipIcon;
        [Header("Enemy attack preview")]
        [SerializeField, Min(1), Tooltip("공격 대상 미리보기의 열당 표시 수. 실제 적 배치 규칙은 변경하지 않습니다.")]
        private int enemyPreviewRows = 4;
        [Header("Opening presentation")]
        [SerializeField, Min(0f), Tooltip("하단 메뉴 위로 올라오는 시간. 전투 일시정지 중에도 재생합니다.")]
        private float entranceDurationSeconds = 0.28f;
        [SerializeField, Min(0f), Tooltip("닫기를 누른 뒤 패널이 아래로 내려가는 시간. 전투 일시정지 중에도 재생합니다.")]
        private float exitDurationSeconds = 0.32f;

        private readonly List<Button> slots = new List<Button>();
        private readonly List<VisualElement> enemyColumns = new List<VisualElement>();
        private readonly Dictionary<EscortShipData, Button> inventoryCards = new Dictionary<EscortShipData, Button>();
        private VisualElement screen;
        private VisualElement fleetPanel;
        private Coroutine entranceRoutine;
        private Coroutine exitRoutine;
        private float panelOffsetPercent;
        private bool isClosing;
        private VisualElement inventoryGrid;
        private Label statusLabel;
        private Button mainSlot;
        private EscortShipData selectedEscort;
        private int selectedSlotIndex = -1;
        private float previousTimeScale;
        private bool hasPaused;

        private void OnEnable()
        {
            if (document == null || fleetManager == null || cardTemplate == null || panelManager == null)
            {
                Debug.LogError("FleetToolkitScreen의 Document, Fleet Manager, Panel Manager, Card Template을 연결하세요.", this);
                return;
            }
            screen = document.rootVisualElement;
            screen.AddToClassList("harbor-document");
            screen.pickingMode = PickingMode.Ignore;
            fleetPanel = screen.Q("fleetPanel");
            if (fleetPanel == null)
            {
                Debug.LogError("FleetScreen의 fleetPanel 요소를 확인하세요.", this);
                return;
            }
            inventoryGrid = screen.Q("inventoryGrid");
            statusLabel = screen.Q<Label>("statusLabel");
            inventoryCards.Clear();
            slots.Clear();
            mainSlot = null;
            enemyColumns.Clear();
            BuildFormation();
            isClosing = false;
            screen.Q<Button>("closeButton").SetEnabled(true);
            screen.Q<Button>("closeButton").clicked += CloseToUpgrade;
            screen.Q<Button>("removeAllButton").clicked += RemoveAllEscorts;
            screen.Q<Button>("mergeButton").clicked += OpenMerge;
            screen.Q<Button>("recruitButton").clicked += OpenRecruitment;
            Bus<EscortOwnershipChangedEvent>.OnEvent += OnOwnershipChanged;
            Bus<PlayerFleetFormationChangedEvent>.OnEvent += OnFormationChanged;
            selectedEscort = null;
            selectedSlotIndex = -1;
            statusLabel.text = string.Empty;
            if (Application.isPlaying)
            {
                previousTimeScale = Time.timeScale;
                hasPaused = true;
                Time.timeScale = 0f;
            }
            Refresh();
            BeginEntrance();
        }

        private void OnDisable()
        {
            if (entranceRoutine != null) StopCoroutine(entranceRoutine);
            entranceRoutine = null;
            if (exitRoutine != null) StopCoroutine(exitRoutine);
            exitRoutine = null;
            if (isClosing && panelManager != null) panelManager.SetFleetClosingToUpgrade(false);
            isClosing = false;
            panelOffsetPercent = 0f;
            if (fleetPanel != null) fleetPanel.style.translate = StyleKeyword.Null;
            Bus<EscortOwnershipChangedEvent>.OnEvent -= OnOwnershipChanged;
            Bus<PlayerFleetFormationChangedEvent>.OnEvent -= OnFormationChanged;
            mergeScreen?.Close();
            if (screen != null)
            {
                if (screen.Q<Button>("closeButton") is Button closeButtonBinding) closeButtonBinding.clicked -= CloseToUpgrade;
                if (screen.Q<Button>("removeAllButton") is Button removeAllButtonBinding) removeAllButtonBinding.clicked -= RemoveAllEscorts;
                if (screen.Q<Button>("mergeButton") is Button mergeButtonBinding) mergeButtonBinding.clicked -= OpenMerge;
                if (screen.Q<Button>("recruitButton") is Button recruitButtonBinding) recruitButtonBinding.clicked -= OpenRecruitment;
            }
            if (hasPaused)
            {
                Time.timeScale = previousTimeScale;
                hasPaused = false;
            }
        }

        private void BeginEntrance()
        {
            panelOffsetPercent = 0f;
            if (!Application.isPlaying || entranceDurationSeconds <= 0f)
            {
                panelManager.CompleteFleetEntrance();
                return;
            }
            panelOffsetPercent = 100f;
            fleetPanel.style.translate = new Translate(0, Length.Percent(100f), 0);
            entranceRoutine = StartCoroutine(AnimateEntrance());
        }

        private IEnumerator AnimateEntrance()
        {
            yield return null;
            float elapsed = 0f;
            while (elapsed < entranceDurationSeconds)
            {
                elapsed += Time.unscaledDeltaTime;
                float progress = Mathf.Clamp01(elapsed / entranceDurationSeconds);
                panelOffsetPercent = Mathf.Pow(1f - progress, 3f) * 100f;
                fleetPanel.style.translate = new Translate(0, Length.Percent(panelOffsetPercent), 0);
                yield return null;
            }
            fleetPanel.style.translate = StyleKeyword.Null;
            panelOffsetPercent = 0f;
            entranceRoutine = null;
            panelManager.CompleteFleetEntrance();
        }

        private IEnumerator AnimateExitToUpgrade()
        {
            float startOffset = panelOffsetPercent;
            float elapsed = 0f;
            while (elapsed < exitDurationSeconds)
            {
                elapsed += Time.unscaledDeltaTime;
                float progress = Mathf.Clamp01(elapsed / exitDurationSeconds);
                panelOffsetPercent = Mathf.Lerp(startOffset, 100f, Mathf.SmoothStep(0f, 1f, progress));
                fleetPanel.style.translate = new Translate(0, Length.Percent(panelOffsetPercent), 0);
                yield return null;
            }
            exitRoutine = null;
            panelManager.ClickPanelButton(PanelType.Upgrade);
        }

        private void BuildFormation()
        {
            VisualElement playerRoot = screen.Q("playerColumns");
            VisualElement enemyRoot = screen.Q("enemyColumns");
            playerRoot.Clear();
            enemyRoot.Clear();
            for (int i = 0; i < fleetManager.FormationSlotCount; i++) slots.Add(null);

            for (int columnIndex = 0; columnIndex < PlayerFleetLoadout.ColumnCount; columnIndex++)
            {
                var column = new VisualElement();
                column.AddToClassList("formation-column");
                var title = new Label(PlayerFleetLoadout.GetColumnLabel(columnIndex));
                title.AddToClassList("column-title");
                column.Add(title);
                var cells = new VisualElement();
                cells.AddToClassList("formation-cells");
                column.Add(cells);
                playerRoot.Add(column);
                for (int rowIndex = 0; rowIndex < PlayerFleetLoadout.RowCount; rowIndex++)
                {
                    int slotIndex = PlayerFleetLoadout.GetEscortSlotIndex(columnIndex, rowIndex);
                    var slot = new Button();
                    slot.AddToClassList("formation-slot");
                    slot.RegisterCallback<GeometryChangedEvent>(SetSquareHeight);
                    var icon = new VisualElement { name = "shipIcon", pickingMode = PickingMode.Ignore };
                    icon.AddToClassList("ship-icon");
                    slot.Add(icon);
                    var nameLabel = new Label { name = "shipName", pickingMode = PickingMode.Ignore };
                    nameLabel.AddToClassList("ship-name");
                    slot.Add(nameLabel);
                    var numberLabel = new Label { name = "shipCount", pickingMode = PickingMode.Ignore };
                    numberLabel.AddToClassList("ship-count");
                    slot.Add(numberLabel);
                    var affectedBadge = new Label { name = "affectedBadge", pickingMode = PickingMode.Ignore };
                    affectedBadge.AddToClassList("affected-badge");
                    slot.Add(affectedBadge);
                    cells.Add(slot);
                    if (slotIndex < 0)
                    {
                        slot.AddToClassList("main-ship-slot");
                        mainSlot = slot;
                        ShipCardPresentation.SetIcon(icon, mainShipIcon);
                        nameLabel.AddToClassList("hidden");
                        numberLabel.text = "본선 고정";
                        slot.focusable = false;
                        slot.pickingMode = PickingMode.Ignore;
                    }
                    else
                    {
                        slots[slotIndex] = slot;
                        int capturedIndex = slotIndex;
                        slot.clicked += () => SelectSlot(capturedIndex);
                        slot.RegisterCallback<ClickEvent>(evt =>
                        {
                            if (evt.button == 0 && evt.clickCount == 2)
                                RemoveEscort(capturedIndex);
                        });
                    }
                }

                var enemy = new VisualElement();
                enemy.AddToClassList("formation-column");
                var enemyTitle = new Label(PlayerFleetLoadout.GetColumnLabel(PlayerFleetLoadout.ColumnCount - 1 - columnIndex));
                enemyTitle.AddToClassList("column-title");
                enemy.Add(enemyTitle);
                var enemyCells = new VisualElement();
                enemyCells.AddToClassList("formation-cells");
                enemyCells.AddToClassList("enemy-column");
                enemy.Add(enemyCells);
                for (int rowIndex = 0; rowIndex < enemyPreviewRows; rowIndex++)
                {
                    var markerCell = new VisualElement { pickingMode = PickingMode.Ignore };
                    markerCell.AddToClassList("enemy-marker-cell");
                    var marker = new VisualElement { pickingMode = PickingMode.Ignore };
                    marker.AddToClassList("enemy-marker");
                    markerCell.Add(marker);
                    enemyCells.Add(markerCell);
                }
                enemyRoot.Add(enemy);
                enemyColumns.Add(enemyCells);
            }
        }

        private static void SetSquareHeight(GeometryChangedEvent evt)
        {
            if (evt.target is VisualElement element && evt.newRect.width > 0f &&
                Mathf.Abs(evt.newRect.width - evt.newRect.height) > .1f)
                element.style.height = evt.newRect.width;
        }

        private void OnOwnershipChanged(EscortOwnershipChangedEvent evt) => Refresh();
        private void OnFormationChanged(PlayerFleetFormationChangedEvent evt) => Refresh();

        private void SelectEscort(EscortShipData ship)
        {
            selectedEscort = selectedEscort == ship ? null : ship;
            if (selectedEscort != null && selectedSlotIndex >= 0)
            {
                PlaceSelected(selectedSlotIndex);
                return;
            }
            statusLabel.text = selectedEscort != null ? "배치할 아군 슬롯을 선택하세요." : string.Empty;
            Refresh();
        }

        private void SelectSlot(int slotIndex)
        {
            if (selectedEscort != null) { PlaceSelected(slotIndex); return; }
            selectedSlotIndex = selectedSlotIndex == slotIndex ? -1 : slotIndex;
            statusLabel.text = selectedSlotIndex >= 0 ? "함선을 선택하면 이 칸에 배치됩니다." : string.Empty;
            Refresh();
        }

        private void PlaceSelected(int slotIndex)
        {
            EscortShipData ship = selectedEscort;
            if (!fleetManager.TryPlaceEscort(slotIndex, ship, out EscortFormationFailureReason failure))
            {
                statusLabel.text = failure == EscortFormationFailureReason.NotEnoughCopies
                    ? "미편성 함선이 부족합니다." : "이 함선을 배치할 수 없습니다.";
                Refresh();
                return;
            }
            selectedEscort = null;
            selectedSlotIndex = -1;
            statusLabel.text = $"{ship.DisplayName} 배치 · 다음 전투부터 적용됩니다.";
            Refresh();
        }

        private void RemoveEscort(int slotIndex)
        {
            EscortShipData ship = fleetManager.GetFormationAt(slotIndex);
            if (ship == null || !fleetManager.TryRemoveEscort(slotIndex)) return;
            selectedSlotIndex = -1;
            selectedEscort = null;
            statusLabel.text = $"{ship.DisplayName} 편성 해제 · 다음 전투부터 적용됩니다.";
            Refresh();
        }

        private void RemoveAllEscorts()
        {
            for (int slotIndex = 0; slotIndex < fleetManager.FormationSlotCount; slotIndex++)
                fleetManager.TryRemoveEscort(slotIndex);
            selectedSlotIndex = -1;
            selectedEscort = null;
            statusLabel.text = "호위선 전체 편성 해제 · 다음 전투부터 적용됩니다.";
            Refresh();
        }

        private void Refresh()
        {
            if (screen == null || fleetManager == null) return;
            if (selectedEscort != null && fleetManager.GetUnequippedCount(selectedEscort) <= 0) selectedEscort = null;
            for (int i = 0; i < slots.Count; i++)
            {
                EscortShipData ship = fleetManager.GetFormationAt(i);
                ShipCardPresentation.SetIcon(slots[i].Q("shipIcon"), ship != null ? ship.Icon : null);
                slots[i].Q<Label>("shipName").text = ship != null ? string.Empty : "비어 있음";
                slots[i].Q<Label>("shipName").EnableInClassList("hidden", ship != null);
                slots[i].Q<Label>("shipCount").text = string.Empty;
                for (int gradeIndex = 0; gradeIndex < GradeClasses.Length; gradeIndex++)
                    slots[i].EnableInClassList(GradeClasses[gradeIndex], ship != null && (int)ship.Grade == gradeIndex);
                slots[i].EnableInClassList("is-selected", selectedSlotIndex == i);
            }
            var snapshots = fleetManager.GetOwnershipSnapshot();
            foreach (var card in inventoryCards.Values) card.AddToClassList("hidden");
            foreach (var snapshot in snapshots)
            {
                if (snapshot.UnequippedCount <= 0) continue;
                EscortShipData ship = snapshot.ShipData;
                if (!inventoryCards.TryGetValue(ship, out Button card))
                {
                    card = ShipCardPresentation.Create(cardTemplate, inventoryGrid);
                    card.AddToClassList("fleet-inventory-card");
                    var frame = new VisualElement { pickingMode = PickingMode.Ignore };
                    frame.AddToClassList("fleet-card-frame");
                    frame.RegisterCallback<GeometryChangedEvent>(SetSquareHeight);
                    frame.Add(card.Q("shipIcon"));
                    frame.Add(card.Q<Label>("shipCount"));
                    card.Insert(0, frame);
                    card.clicked += () => SelectEscort(ship);
                    inventoryCards.Add(ship, card);
                }
                card.RemoveFromClassList("hidden");
                ShipCardPresentation.Bind(card, ship, "×" + snapshot.UnequippedCount.ToString("N0"), selectedEscort == ship);
            }
            int equippedEscorts = 0;
            for (int i = 0; i < fleetManager.FormationSlotCount; i++)
                if (fleetManager.GetFormationAt(i) != null) equippedEscorts++;
            screen.Q<Button>("removeAllButton").SetEnabled(equippedEscorts > 0);
            statusLabel.style.display = string.IsNullOrEmpty(statusLabel.text) ? DisplayStyle.None : DisplayStyle.Flex;
            RefreshAttackPreview(selectedSlotIndex >= 0 ? fleetManager.GetFormationAt(selectedSlotIndex) : selectedEscort);
        }

        private void RefreshAttackPreview(EscortShipData ship)
        {
            foreach (VisualElement column in enemyColumns) column.RemoveFromClassList("is-target");
            foreach (Button slot in slots) SetAffected(slot, false, string.Empty);
            SetAffected(mainSlot, false, string.Empty);
            Label nameLabel = screen.Q<Label>("attackName");
            Label descriptionLabel = screen.Q<Label>("attackDescription");
            Label roleLabel = screen.Q<Label>("attackRole");
            Label summaryLabel = screen.Q<Label>("affectedSummary");
            roleLabel.text = string.Empty;
            roleLabel.style.display = DisplayStyle.None;
            summaryLabel.text = string.Empty;
            summaryLabel.style.display = DisplayStyle.None;
            screen.Q("selectedShipFrame").EnableInClassList("hidden", ship == null);
            ShipCardPresentation.SetIcon(screen.Q("selectedShipIcon"), ship != null ? ship.Icon : null);
            if (ship == null || ship.ShipPrefab == null)
            {
                nameLabel.text = selectedSlotIndex >= 0 ? "빈 슬롯" : "함선을 선택하세요";
                descriptionLabel.text = selectedSlotIndex >= 0
                    ? "아래 미편성 함선을 선택하면 이 칸에 배치됩니다."
                    : "함선을 누르면 공격 우선순위와 아군 지원 범위를 확인합니다.";
                return;
            }
            nameLabel.text = ship.DisplayName;
            Vector2Int sourceSlot = selectedSlotIndex >= 0
                ? PlayerFleetLoadout.GetEscortSlotCoordinates(selectedSlotIndex) : new Vector2Int(-1, -1);
            var provider = ship.ShipPrefab.GetComponentInChildren<FleetEffectProvider>(true);
            if (provider != null && provider.TargetingMode == FleetEffectTargetingMode.Formation &&
                provider.Effects != null && provider.Effects.Count > 0)
            {
                int affected = 0;
                var description = new StringBuilder();
                foreach (FleetEffectDefinition effect in provider.Effects)
                {
                    if (effect == null) continue;
                    if (!string.IsNullOrEmpty(effect.FormationDescription))
                    {
                        if (description.Length > 0) description.Append("\n");
                        description.Append(effect.FormationDescription);
                    }
                }
                if (selectedSlotIndex >= 0)
                {
                    for (int i = 0; i < slots.Count; i++)
                    {
                        if (i == selectedSlotIndex || fleetManager.GetFormationAt(i) == null) continue;
                        if (!IsAffectedByProvider(provider, sourceSlot, PlayerFleetLoadout.GetEscortSlotCoordinates(i))) continue;
                        SetAffected(slots[i], true, "보호");
                        affected++;
                    }
                    if (IsAffectedByProvider(provider, sourceSlot, PlayerFleetLoadout.MainShipSlot))
                    {
                        SetAffected(mainSlot, true, "보호");
                        affected++;
                    }
                }
                descriptionLabel.text = description.Length > 0 ? description.ToString() : "선택한 함선의 능력 범위를 표시합니다.";
                SetSupportSummary("보호", affected, selectedSlotIndex >= 0);
                return;
            }
            var interceptor = ship.ShipPrefab.GetComponentInChildren<InterceptorAttackCompo>(true);
            if (interceptor != null)
            {
                int affected = 0;
                for (int i = 0; i < slots.Count; i++)
                {
                    if (fleetManager.GetFormationAt(i) == null ||
                        !interceptor.CoversFormationSlot(sourceSlot, PlayerFleetLoadout.GetEscortSlotCoordinates(i), false)) continue;
                    SetAffected(slots[i], true, "요격");
                    affected++;
                }
                if (interceptor.CoversFormationSlot(sourceSlot, PlayerFleetLoadout.MainShipSlot, true))
                {
                    SetAffected(mainSlot, true, "요격");
                    affected++;
                }
                descriptionLabel.text = "같은 가로 라인의 아군과 본선 보호 · 먼저 도착할 적 포탄 우선\n빠른 직선탄으로 한 발씩 요격 · 연막탄·회복탄 제외";
                SetSupportSummary("요격", affected, selectedSlotIndex >= 0);
                return;
            }
            var healing = ship.ShipPrefab.GetComponentInChildren<HealingProjectileAttackCompo>(true);
            if (healing != null)
            {
                var supportSelector = ship.ShipPrefab.GetComponentInChildren<TargetSelector>(true);
                int affected = 0;
                if (supportSelector != null)
                {
                    for (int i = 0; i < slots.Count; i++)
                    {
                        EscortShipData candidate = fleetManager.GetFormationAt(i);
                        if (i == selectedSlotIndex || candidate == null ||
                            !supportSelector.CanSupportFormationSlot(candidate.ShipPrefab, PlayerFleetLoadout.GetEscortSlotCoordinates(i))) continue;
                        SetAffected(slots[i], true, "회복");
                        affected++;
                    }
                    if (supportSelector.CanSupportFormationSlot(null, PlayerFleetLoadout.MainShipSlot, true))
                    {
                        SetAffected(mainSlot, true, "회복");
                        affected++;
                    }
                }
                descriptionLabel.text = $"아군 전열 → 중열 → 후열 · 손상된 아군 무작위 회복 (회복선 제외)\nHP {healing.HealAmount:0.#} 회복 · 기본 발사 간격의 {healing.AttackIntervalMultiplier:0.#}배";
                SetSupportSummary("회복", affected, true);
                return;
            }
            var selector = ship.ShipPrefab.GetComponentInChildren<TargetSelector>(true);
            var rules = selector != null ? selector.TargetRules : null;
            TargetLine primary = rules != null && rules.Count > 0 ? rules[0].Line : TargetLine.Any;
            for (int i = 0; i < enemyColumns.Count; i++)
                enemyColumns[i].EnableInClassList("is-target", primary == TargetLine.Any || (int)primary == i);
            var text = new StringBuilder();
            if (ship.ShipPrefab.GetComponentInChildren<ArcProjectileAttackCompo>(true) != null) text.Append("단일 대상 · 포탄 공격\n");
            if (rules == null || rules.Count == 0) text.Append("전열 제한 없이 생존 적 선택");
            else
            {
                for (int i = 0; i < rules.Count; i++)
                {
                    if (i > 0) text.Append(" → ");
                    text.Append(LineName(rules[i].Line));
                    if (rules[i].Role != ShipRole.None) text.Append(" / " + RoleName(rules[i].Role));
                }
                text.Append("\n조건에 맞는 적이 없으면 다른 생존 적 공격");
            }
            if (selector != null && selector.SelectionMode == TargetSelectionMode.HighestCurrentHealth)
                text.Append("\n현재 체력이 높은 함선 우선 · 동률이면 가까운 함선");
            descriptionLabel.text = text.ToString();
        }

        private static bool IsAffectedByProvider(FleetEffectProvider provider, Vector2Int sourceSlot, Vector2Int targetSlot)
        {
            foreach (FleetEffectDefinition effect in provider.Effects)
                if (effect != null && effect.AffectsFormationSlot(sourceSlot, targetSlot, false)) return true;
            return false;
        }

        private static void SetAffected(Button slot, bool affected, string label)
        {
            if (slot == null) return;
            slot.EnableInClassList("is-affected", affected);
            slot.Q<Label>("affectedBadge").text = affected ? label : string.Empty;
        }

        private void SetSupportSummary(string role, int affected, bool hasPosition)
        {
            Label roleLabel = screen.Q<Label>("attackRole");
            roleLabel.text = role;
            roleLabel.style.display = DisplayStyle.Flex;
            Label summary = screen.Q<Label>("affectedSummary");
            summary.text = hasPosition ? $"{role} 가능 · {affected}척" : "배치 후 영향 범위 확인";
            summary.style.display = DisplayStyle.Flex;
        }

        private static string LineName(TargetLine line) => line switch
        {
            TargetLine.Front => "전열", TargetLine.Middle => "중열", TargetLine.Back => "후열", _ => "전체 전열"
        };
        private static string RoleName(ShipRole role) => role.ToString()
            .Replace("Tanker", "방어형").Replace("Dealer", "공격형").Replace("Support", "지원형")
            .Replace("Speedster", "속공형").Replace("AoE", "범위형").Replace("Piercer", "관통형");

        public void Close() => panelManager.CloseFleet();
        private void CloseToUpgrade()
        {
            if (isClosing) return;
            if (!Application.isPlaying || exitDurationSeconds <= 0f)
            {
                panelManager.ClickPanelButton(PanelType.Upgrade);
                return;
            }
            isClosing = true;
            panelManager.SetFleetClosingToUpgrade(true);
            screen.Q<Button>("closeButton").SetEnabled(false);
            if (entranceRoutine != null) StopCoroutine(entranceRoutine);
            entranceRoutine = null;
            exitRoutine = StartCoroutine(AnimateExitToUpgrade());
        }
        private void OpenRecruitment()
        {
            if (isClosing) return;
            Close();
            recruitmentScreen.Open();
        }
        private void OpenMerge()
        {
            if (isClosing) return;
            screen.Q(className: "screen").AddToClassList("hidden");
            mergeScreen.Open();
        }
        public void ReturnFromMerge()
        {
            if (!isActiveAndEnabled || screen == null) return;
            screen.Q(className: "screen").RemoveFromClassList("hidden");
            Refresh();
        }
    }
}



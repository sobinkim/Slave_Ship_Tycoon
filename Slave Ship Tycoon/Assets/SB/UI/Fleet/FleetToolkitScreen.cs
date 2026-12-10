using System.Collections;
using System.Collections.Generic;
using System.Text;
using SB.Core.EventBus;
using SB.Scripts;
using SB.Scripts.AttackCompo;
using SB.Scripts.Commander;
using SB.Scripts.Fleet;
using SB.Scripts.Fleet.Effects;
using SB.Scripts.Visual;
using SB.UI.Recruitment;
using UnityEngine;
using UnityEngine.UIElements;

namespace SB.UI.Fleet
{
    [DisallowMultipleComponent, RequireComponent(typeof(UIDocument))]
    public sealed partial class FleetToolkitScreen : MonoBehaviour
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
        [Header("Enemy attack preview")]
        [SerializeField, Min(1), Tooltip("공격 대상 미리보기의 열당 표시 수. 실제 적 배치 규칙은 변경하지 않습니다.")]
        private int enemyPreviewRows = 4;
        [Header("Opening presentation")]
        [SerializeField, Min(0f), Tooltip("하단 메뉴 위로 올라오는 시간. 전투 일시정지 중에도 재생합니다.")]
        private float entranceDurationSeconds = DefaultEntranceDuration;
        internal const float DefaultEntranceDuration = 0.28f;
        internal float EntranceDurationSeconds => entranceDurationSeconds;
        [SerializeField, Min(0f), Tooltip("닫기를 누른 뒤 패널이 아래로 내려가는 시간. 전투 일시정지 중에도 재생합니다.")]
        private float exitDurationSeconds = DefaultExitDuration;
        internal const float DefaultExitDuration = 0.32f;
        internal float ExitDurationSeconds => exitDurationSeconds;

        private readonly List<Button> slots = new List<Button>();
        private readonly List<VisualElement> enemyColumns = new List<VisualElement>();
        private readonly Dictionary<EscortShipData, Button> inventoryCards = new Dictionary<EscortShipData, Button>();
        private VisualElement screen;
        private VisualElement fleetPanel;
        private VisualElement attackRangeBand;
        private VisualElement supportRangeBand;
        private Coroutine entranceRoutine;
        private Coroutine exitRoutine;
        private float panelOffsetPercent;
        private bool isClosing;
        private VisualElement inventoryGrid;
        private Label statusLabel;
        private EscortShipData selectedEscort;
        private int selectedSlotIndex = -1;
        private const float ShipDragThreshold = 16f;
        private int dragPointerId = -1;
        private int dragSourceSlot = -1;
        private int dragTargetSlot = -1;
        private int hoveredPlacementSlot = -1;
        private int removableClickSlot = -1;
        private Vector2 dragStartPosition;
        private bool isDraggingShip;
        private bool suppressFormationClick;
        private int lastPlacedPreviewSlot = -1;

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
            enemyColumns.Clear();
            BuildFormation();
            BindCaptainFruitPanel();
            isClosing = false;
            fleetPanel.RegisterCallback<ClickEvent>(OnFleetBackgroundClick);
            fleetPanel.RegisterCallback<PointerDownEvent>(OnShipPointerDown, TrickleDown.TrickleDown);
            fleetPanel.RegisterCallback<PointerMoveEvent>(OnShipPointerMove, TrickleDown.TrickleDown);
            fleetPanel.RegisterCallback<PointerUpEvent>(OnShipPointerUp, TrickleDown.TrickleDown);
            fleetPanel.RegisterCallback<PointerCancelEvent>(OnShipPointerCancel, TrickleDown.TrickleDown);
            fleetPanel.RegisterCallback<PointerCaptureOutEvent>(OnShipPointerCaptureOut);
            screen.Q<Button>("closeButton").SetEnabled(true);
            screen.Q<Button>("closeButton").clicked += CloseToUpgrade;
            screen.Q<Button>("removeAllButton").clicked += RemoveAllEscorts;
            screen.Q<Button>("mergeButton").clicked += OpenMerge;
            screen.Q<Button>("recruitButton").clicked += OpenRecruitment;
            Bus<EscortOwnershipChangedEvent>.OnEvent += OnOwnershipChanged;
            Bus<PlayerFleetFormationChangedEvent>.OnEvent += OnFormationChanged;
            selectedEscort = null;
            selectedSlotIndex = -1;
            removableClickSlot = -1;
            suppressFormationClick = false;
            lastPlacedPreviewSlot = -1;
            statusLabel.text = string.Empty;
            BattleTimePause.Pause(this);
            Refresh();
            BeginEntrance();
        }

        private void OnDisable()
        {
            UnbindCaptainFruitPanel();
            if (entranceRoutine != null) StopCoroutine(entranceRoutine);
            entranceRoutine = null;
            if (exitRoutine != null) StopCoroutine(exitRoutine);
            exitRoutine = null;
            if (isClosing && panelManager != null) panelManager.SetFleetClosingToUpgrade(false);
            isClosing = false;
            panelOffsetPercent = 0f;
            if (fleetPanel != null)
            {
                fleetPanel.UnregisterCallback<ClickEvent>(OnFleetBackgroundClick);
                fleetPanel.UnregisterCallback<PointerDownEvent>(OnShipPointerDown, TrickleDown.TrickleDown);
                fleetPanel.UnregisterCallback<PointerMoveEvent>(OnShipPointerMove, TrickleDown.TrickleDown);
                fleetPanel.UnregisterCallback<PointerUpEvent>(OnShipPointerUp, TrickleDown.TrickleDown);
                fleetPanel.UnregisterCallback<PointerCancelEvent>(OnShipPointerCancel, TrickleDown.TrickleDown);
                fleetPanel.UnregisterCallback<PointerCaptureOutEvent>(OnShipPointerCaptureOut);
                ClearShipDrag();
                fleetPanel.style.translate = StyleKeyword.Null;
            }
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
            BattleTimePause.Resume(this);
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
            yield return SlidePanelUp(entranceDurationSeconds, offset =>
            {
                panelOffsetPercent = offset;
                fleetPanel.style.translate = new Translate(0, Length.Percent(offset), 0);
            });
            fleetPanel.style.translate = StyleKeyword.Null;
            panelOffsetPercent = 0f;
            entranceRoutine = null;
            panelManager.CompleteFleetEntrance();
        }

        internal static IEnumerator SlidePanelUp(float duration, System.Action<float> setOffset)
        {
            yield return null;
            float elapsed = 0f;
            while (elapsed < duration)
            {
                elapsed += Time.unscaledDeltaTime;
                float progress = Mathf.Clamp01(elapsed / duration);
                setOffset(Mathf.Pow(1f - progress, 3f) * 100f);
                yield return null;
            }
        }

        private IEnumerator AnimateExitToUpgrade()
        {
            yield return SlidePanelDown(exitDurationSeconds, panelOffsetPercent, offset =>
            {
                panelOffsetPercent = offset;
                fleetPanel.style.translate = new Translate(0, Length.Percent(offset), 0);
            });
            exitRoutine = null;
            panelManager.ClickPanelButton(PanelType.Upgrade);
        }

        internal static IEnumerator SlidePanelDown(float duration, float startOffset, System.Action<float> setOffset)
        {
            float elapsed = 0f;
            while (elapsed < duration)
            {
                elapsed += Time.unscaledDeltaTime;
                float progress = Mathf.Clamp01(elapsed / duration);
                setOffset(Mathf.SmoothStep(startOffset, 100f, progress));
                yield return null;
            }
        }

        private void BuildFormation()
        {
            VisualElement playerRoot = screen.Q("playerColumns");
            VisualElement enemyRoot = screen.Q("enemyColumns");
            playerRoot.Clear();
            enemyRoot.Clear();
            supportRangeBand = new VisualElement { name = "supportRangeBand", pickingMode = PickingMode.Ignore };
            supportRangeBand.AddToClassList("attack-range-band");
            supportRangeBand.AddToClassList("support-range-band");
            attackRangeBand = new VisualElement { name = "attackRangeBand", pickingMode = PickingMode.Ignore };
            attackRangeBand.AddToClassList("attack-range-band");
            enemyRoot.Add(attackRangeBand);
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
                    var pressedBackground = new VisualElement { pickingMode = PickingMode.Ignore };
                    pressedBackground.AddToClassList("formation-slot-pressed-background");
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
                    AddCaptainFruitBadge(slot);
                    slot.Add(pressedBackground);
                    cells.Add(slot);
                    slots[slotIndex] = slot;
                    slot.RegisterCallback<PointerEnterEvent>(evt =>
                    {
                        if (evt.pointerType != UnityEngine.UIElements.PointerType.mouse) return;
                        hoveredPlacementSlot = slotIndex;
                        RefreshPlacementHover();
                    });
                    slot.RegisterCallback<PointerLeaveEvent>(evt =>
                    {
                        if (evt.pointerType != UnityEngine.UIElements.PointerType.mouse || hoveredPlacementSlot != slotIndex) return;
                        hoveredPlacementSlot = -1;
                        RefreshPlacementHover();
                    });
                    slot.RegisterCallback<ClickEvent>(evt => OnFormationSlotClick(evt, slotIndex));
                    slot.RegisterCallback<NavigationSubmitEvent>(_ => SelectSlot(slotIndex), TrickleDown.TrickleDown);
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

            // Keep the range behind the slot artwork and its contents.
            var supportOverlay = new VisualElement { pickingMode = PickingMode.Ignore };
            supportOverlay.AddToClassList("support-range-overlay");
            supportOverlay.Add(supportRangeBand);
            playerRoot.Insert(0, supportOverlay);
        }

        private static void SetSquareHeight(GeometryChangedEvent evt)
        {
            if (evt.target is VisualElement element && evt.newRect.width > 0f &&
                Mathf.Abs(evt.newRect.width - evt.newRect.height) > .1f)
                element.style.height = evt.newRect.width;
        }

        private void OnOwnershipChanged(EscortOwnershipChangedEvent evt) => Refresh();
        private void RefreshPlacementHover()
        {
            for (int i = 0; i < slots.Count; i++)
                slots[i].EnableInClassList("is-placement-hover",
                    !showCaptainFruits && selectedEscort != null && i == hoveredPlacementSlot);
        }
        private void OnFormationChanged(PlayerFleetFormationChangedEvent evt)
        {
            if (evt.CurrentEscort == null)
            {
                if (dragSourceSlot == evt.SlotIndex) ClearShipDrag();
                if (removableClickSlot == evt.SlotIndex) removableClickSlot = -1;
                if (selectedCaptainIndex == evt.SlotIndex) selectedCaptainIndex = -1;
                if (lastPlacedPreviewSlot == evt.SlotIndex) lastPlacedPreviewSlot = -1;
                if (selectedSlotIndex == evt.SlotIndex)
                {
                    selectedSlotIndex = -1;
                    statusLabel.text = string.Empty;
                }
            }
            Refresh();
        }

        private void OnFleetBackgroundClick(ClickEvent evt)
        {
            if (evt.button != 0 || showCaptainFruits || isClosing || suppressFormationClick) return;
            if (selectedEscort == null && selectedSlotIndex < 0 && lastPlacedPreviewSlot < 0) return;

            for (var element = evt.target as VisualElement; element != null && element != fleetPanel; element = element.parent)
            {
                if (element is Button || element is Scroller) return;
            }

            selectedEscort = null;
            selectedSlotIndex = -1;
            removableClickSlot = -1;
            lastPlacedPreviewSlot = -1;
            statusLabel.text = string.Empty;
            Refresh();
        }

        private void SelectEscort(EscortShipData ship)
        {
            removableClickSlot = -1;
            lastPlacedPreviewSlot = -1;
            selectedEscort = selectedEscort == ship ? null : ship;
            if (selectedEscort != null && selectedSlotIndex >= 0)
            {
                PlaceSelected(selectedSlotIndex);
                return;
            }
            statusLabel.text = selectedEscort != null ? "배치할 아군 슬롯을 선택하세요." : string.Empty;
            Refresh();
        }

        private void OnFormationSlotClick(ClickEvent evt, int slotIndex)
        {
            if (evt.button != 0 || suppressFormationClick || isClosing) return;
            if (evt.clickCount == 2 && removableClickSlot == slotIndex && !showCaptainFruits)
            {
                removableClickSlot = -1;
                RemoveEscort(slotIndex);
                return;
            }
            if (evt.clickCount != 1) return;

            removableClickSlot = !showCaptainFruits && selectedEscort == null &&
                fleetManager.GetFormationAt(slotIndex) != null ? slotIndex : -1;
            SelectSlot(slotIndex);
        }

        private int FindSlotAt(Vector2 position)
        {
            for (int i = 0; i < slots.Count; i++)
                if (slots[i].worldBound.Contains(position)) return i;
            return -1;
        }

        private void OnShipPointerDown(PointerDownEvent evt)
        {
            if (evt.button != 0 || !evt.isPrimary || dragPointerId >= 0) return;
            suppressFormationClick = false;
            if (showCaptainFruits || selectedEscort != null || isClosing) return;

            int slot = FindSlotAt(evt.position);
            if (slot < 0 || fleetManager.GetFormationAt(slot) == null) return;

            dragPointerId = evt.pointerId;
            dragSourceSlot = slot;
            dragStartPosition = evt.position;
        }

        private void OnShipPointerMove(PointerMoveEvent evt)
        {
            if (evt.pointerId != dragPointerId) return;
            if (!isDraggingShip)
            {
                if (((Vector2)evt.position - dragStartPosition).sqrMagnitude < ShipDragThreshold * ShipDragThreshold)
                    return;

                isDraggingShip = true;
                suppressFormationClick = true;
                removableClickSlot = -1;
                fleetPanel.CapturePointer(evt.pointerId);
            }

            SetShipDropTarget(FindSlotAt(evt.position));
        }

        private void OnShipPointerUp(PointerUpEvent evt)
        {
            if (evt.pointerId != dragPointerId || evt.button != 0) return;
            int source = dragSourceSlot;
            int destination = isDraggingShip ? FindSlotAt(evt.position) : -1;
            ClearShipDrag();
            if (destination < 0 || destination == source || isClosing ||
                !fleetManager.TrySwapEscorts(source, destination)) return;

            selectedSlotIndex = destination;
            lastPlacedPreviewSlot = -1;
            statusLabel.text = "함선 위치를 변경했습니다. 다음 전투부터 적용됩니다.";
            Refresh();
        }

        private void OnShipPointerCancel(PointerCancelEvent evt)
        {
            if (evt.pointerId == dragPointerId) ClearShipDrag();
        }

        private void OnShipPointerCaptureOut(PointerCaptureOutEvent evt)
        {
            if (evt.target == fleetPanel && evt.pointerId == dragPointerId) ClearShipDrag();
        }

        private void SetShipDropTarget(int slot)
        {
            if (slot == dragSourceSlot) slot = -1;
            if (slot == dragTargetSlot) return;
            if (dragTargetSlot >= 0) slots[dragTargetSlot].RemoveFromClassList("is-move-target");
            dragTargetSlot = slot;
            if (dragTargetSlot >= 0) slots[dragTargetSlot].AddToClassList("is-move-target");
        }

        private void ClearShipDrag()
        {
            int pointerId = dragPointerId;
            SetShipDropTarget(-1);
            dragPointerId = -1;
            dragSourceSlot = -1;
            isDraggingShip = false;
            if (pointerId >= 0 && fleetPanel.HasPointerCapture(pointerId))
                fleetPanel.ReleasePointer(pointerId);
        }

        private void SelectSlot(int slotIndex)
        {
            if (isClosing) return;
            if (showCaptainFruits)
            {
                SelectCaptain(slotIndex);
                return;
            }
            if (selectedEscort != null) { PlaceSelected(slotIndex); return; }

            lastPlacedPreviewSlot = -1;
            selectedSlotIndex = selectedSlotIndex == slotIndex ? -1 : slotIndex;
            statusLabel.text = selectedSlotIndex >= 0 && fleetManager.GetFormationAt(selectedSlotIndex) == null
                ? "함선을 선택하면 이 칸에 배치됩니다." : string.Empty;
            Refresh();
        }

        private void PlaceSelected(int slotIndex)
        {
            EscortShipData ship = selectedEscort;
            EscortShipData previousShip = fleetManager.GetFormationAt(slotIndex);
            if (!fleetManager.TryPlaceEscort(slotIndex, ship, out EscortFormationFailureReason failure))
            {
                statusLabel.text = failure == EscortFormationFailureReason.NotEnoughCopies
                    ? "미편성 함선이 부족합니다." : "이 함선을 배치할 수 없습니다.";
                Refresh();
                return;
            }
            selectedEscort = fleetManager.GetUnequippedCount(ship) > 0 ? ship : null;
            selectedSlotIndex = -1;
            lastPlacedPreviewSlot = slotIndex;
            statusLabel.text = $"{ship.DisplayName} 배치 · 다음 전투부터 적용됩니다.";
            Refresh();
            if (previousShip != ship)
                PlayPlacementFeedback(slotIndex, ship);
        }

        private void PlayPlacementFeedback(int slotIndex, EscortShipData ship)
        {
            const float duration = .23f;
            const float riseTime = .055f;
            Button slot = slots[slotIndex];
            VisualElement icon = slot.Q("shipIcon");
            slot.Q("placementFlash")?.RemoveFromHierarchy();
            var flash = new VisualElement { name = "placementFlash", pickingMode = PickingMode.Ignore };
            flash.AddToClassList("placement-flash");
            flash.style.opacity = 0f;
            slot.Add(flash);
            float startedAt = Time.unscaledTime;
            IVisualElementScheduledItem animation = null;
            animation = flash.schedule.Execute(() =>
            {
                float elapsed = Time.unscaledTime - startedAt;
                if (elapsed >= duration || showCaptainFruits || fleetManager.GetFormationAt(slotIndex) != ship)
                {
                    animation.Pause();
                    icon.style.scale = StyleKeyword.Null;
                    flash.RemoveFromHierarchy();
                    return;
                }

                float progress = elapsed < riseTime
                    ? elapsed / riseTime
                    : 1f - (elapsed - riseTime) / (duration - riseTime);
                float amount = Mathf.SmoothStep(0f, 1f, progress);
                float scale = 1f + amount * .07f;
                icon.style.scale = new Scale(new Vector3(scale, scale, 1f));
                flash.style.opacity = amount;
            }).Every(16);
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
            screen.Q<Button>("closeButton").SetEnabled(!isClosing && CanClose);
            int highlightedSlot = showCaptainFruits ? selectedCaptainIndex :
                selectedSlotIndex >= 0 ? selectedSlotIndex : lastPlacedPreviewSlot;
            for (int i = 0; i < slots.Count; i++)
            {
                EscortShipData ship = fleetManager.GetFormationAt(i);
                ShipCardPresentation.SetIcon(slots[i].Q("shipIcon"), ship != null ? ship.Icon : null);
                slots[i].Q<Label>("shipName").text = ship != null ? string.Empty : "비어 있음";
                slots[i].Q<Label>("shipName").EnableInClassList("hidden", ship != null);
                slots[i].Q<Label>("shipCount").text = string.Empty;
                for (int gradeIndex = 0; gradeIndex < GradeClasses.Length; gradeIndex++)
                    slots[i].EnableInClassList(GradeClasses[gradeIndex], ship != null && (int)ship.Grade == gradeIndex);
                slots[i].EnableInClassList("is-selected", highlightedSlot == i);
            }
            RefreshPlacementHover();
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
            screen.Q<Button>("removeAllButton").SetEnabled(!showCaptainFruits && equippedEscorts > 0);
            int previewSlotIndex = showCaptainFruits ? selectedCaptainIndex :
                selectedSlotIndex >= 0 ? selectedSlotIndex : lastPlacedPreviewSlot;
            RefreshAttackPreview(previewSlotIndex >= 0 ? fleetManager.GetFormationAt(previewSlotIndex) : selectedEscort,
                previewSlotIndex);
            RefreshCaptainFruits();
        }

        private void RefreshAttackPreview(EscortShipData ship, int previewSlotIndex)
        {
            attackRangeBand.RemoveFromClassList("is-visible");
            supportRangeBand.RemoveFromClassList("is-visible");
            foreach (Button slot in slots) slot.RemoveFromClassList("shows-support-range");
            foreach (VisualElement column in enemyColumns)
            {
                column.RemoveFromClassList("is-target");
                column.RemoveFromClassList("is-out-of-attack-range");
            }
            Label nameLabel = screen.Q<Label>("attackName");
            Label descriptionLabel = screen.Q<Label>("attackDescription");
            Label roleLabel = screen.Q<Label>("attackRole");
            Label summaryLabel = screen.Q<Label>("affectedSummary");
            roleLabel.text = string.Empty;
            roleLabel.style.display = DisplayStyle.None;
            summaryLabel.text = string.Empty;
            summaryLabel.style.display = DisplayStyle.None;
            screen.Q("selectedShipFrame").EnableInClassList("hidden", ship == null);
            ShipCardPresentation.SetIcon(screen.Q("selectedShipIcon"), ship?.Icon);
            if (ship == null || ship.ShipPrefab == null)
            {
                nameLabel.text = previewSlotIndex >= 0 ? "빈 슬롯" : "함선을 선택하세요";
                descriptionLabel.text = previewSlotIndex >= 0
                    ? "아래 미편성 함선을 선택하면 이 칸에 배치됩니다."
                    : "함선을 누르면 공격 사거리와 아군 지원 범위를 확인합니다.";
                return;
            }
            nameLabel.text = ship.DisplayName;
            Vector2Int sourceSlot = previewSlotIndex >= 0
                ? PlayerFleetLoadout.GetEscortSlotCoordinates(previewSlotIndex) : new Vector2Int(-1, -1);
            var selector = ship.ShipPrefab.GetComponentInChildren<TargetSelector>(true);
            var provider = ship.ShipPrefab.GetComponentInChildren<FleetEffectProvider>(true);
            string rangeDescription = ShowFormationAttackRange(selector, sourceSlot, roleLabel);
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
                if (previewSlotIndex >= 0)
                {
                    for (int i = 0; i < slots.Count; i++)
                    {
                        Vector2Int targetSlot = PlayerFleetLoadout.GetEscortSlotCoordinates(i);
                        if (i == previewSlotIndex || !IsAffectedByProvider(provider, sourceSlot, targetSlot)) continue;

                        ShowSupportRange(targetSlot.x, 1, row: targetSlot.y);
                        if (fleetManager.GetFormationAt(i) != null) affected++;
                    }
                }
                if (rangeDescription != null)
                {
                    if (description.Length > 0) description.Append('\n');
                    description.Append(rangeDescription);
                }
                descriptionLabel.text = description.Length > 0 ? description.ToString() : "선택한 함선의 능력 범위를 표시합니다.";
                SetSupportSummary("보호", affected, previewSlotIndex >= 0);
                return;
            }
            var interceptor = ship.ShipPrefab.GetComponentInChildren<InterceptorAttackCompo>(true);
            if (interceptor != null)
            {
                if (interceptor.ProtectsMainShip)
                    ShowSupportRange(0, PlayerFleetLoadout.ColumnCount);

                int affected = 0;
                for (int i = 0; i < slots.Count; i++)
                {
                    if (fleetManager.GetFormationAt(i) != null) affected++;
                }
                descriptionLabel.text = "배치 위치와 관계없이 사거리 내 위협 요격\n날치류 우선 · 적 투사체 후순위 · 표적당 요격탄 한 발";
                SetSupportSummary("요격", affected, true);
                return;
            }
            var healing = ship.ShipPrefab.GetComponentInChildren<HealingProjectileAttackCompo>(true);
            var violin = ship.ShipPrefab.GetComponentInChildren<ViolinShipAttackCompo>(true);
            if (violin != null)
            {
                int targetColumn = selector != null ? selector.GetForwardAllySupportColumn(sourceSlot.x) : -1;
                int affected = 0;
                if (targetColumn >= 0)
                {
                    ShowSupportRange(targetColumn, 1);
                    for (int i = 0; i < slots.Count; i++)
                    {
                        var candidate = fleetManager.GetFormationAt(i);
                        if (candidate != null && selector.CanSupportFormationSlot(candidate.ShipPrefab, sourceSlot,
                            PlayerFleetLoadout.GetEscortSlotCoordinates(i)))
                            affected++;
                    }
                }
                string coverage = previewSlotIndex >= 0 && targetColumn < 0
                    ? "이 위치에는 지원할 앞 열이 없습니다."
                    : "바로 앞 열의 모든 아군에게 음표를 보냅니다.";
                descriptionLabel.text = $"{coverage}\n음표 도착 시 {violin.BuffDuration:0.#}초간 공격 속도 +{(violin.AttackSpeedMultiplier - 1f) * 100f:0.#}%";
                SetSupportSummary("공격 속도", affected, previewSlotIndex >= 0);
                return;
            }
            if (healing != null)
            {
                int targetColumn = selector != null ? selector.GetForwardAllySupportColumn(sourceSlot.x) : -1;
                int affected = 0;
                if (targetColumn >= 0)
                {
                    ShowSupportRange(targetColumn, 1, isHealing: true);
                    for (int i = 0; i < slots.Count; i++)
                    {
                        Vector2Int slot = PlayerFleetLoadout.GetEscortSlotCoordinates(i);
                        if (slot.x != targetColumn) continue;

                        EscortShipData candidate = fleetManager.GetFormationAt(i);
                        if (candidate != null && selector.CanSupportFormationSlot(candidate.ShipPrefab, sourceSlot, slot))
                            affected++;
                    }
                }

                string coverage = previewSlotIndex < 0 ? "배치하면 바로 앞 아군 열을 회복합니다." :
                    targetColumn < 0 ? "전열에 배치하면 앞에 회복할 아군 열이 없습니다." :
                    $"아군 {PlayerFleetLoadout.GetColumnLabel(targetColumn)}의 피해 입은 함선 하나를 회복합니다. (회복선 제외)";
                string healDescription = healing.HealByMaxHealth
                    ? $"최대 체력의 {healing.MaxHealthHealRatio * 100f:0.#}%"
                    : $"HP {healing.HealAmount:0.#}";
                descriptionLabel.text = $"{coverage}\n{healDescription} 회복 · 기본 발사 간격의 {healing.AttackIntervalMultiplier:0.#}배";
                SetSupportSummary("회복", affected, previewSlotIndex >= 0);
                return;
            }
            if (ship.ShipPrefab.GetComponentInChildren<SmokeProjectileAttackCompo>(true) != null)
            {
                attackRangeBand.style.width = Length.Percent(100f / enemyColumns.Count);
                attackRangeBand.AddToClassList("is-visible");
                roleLabel.text = "연막";
                roleLabel.style.display = DisplayStyle.Flex;
                descriptionLabel.text = "배치 열과 관계없이 살아 있는 적의 가장 앞 열에 연막을 쏩니다.";
                return;
            }
            if (rangeDescription != null)
            {
                descriptionLabel.text = rangeDescription;
                return;
            }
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

        private string ShowFormationAttackRange(TargetSelector selector, Vector2Int sourceSlot, Label roleLabel)
        {
            if (selector == null || selector.FormationAttackRange <= 0) return null;

            ShipRole preferred = selector.PreferredFormationTargetRole;
            bool hasPriority = preferred != ShipRole.None;
            string preferredLabel = preferred == ShipRole.Support ? "지원함" : RoleName(preferred);
            if (hasPriority)
            {
                roleLabel.text = $"{preferredLabel} 우선";
                roleLabel.style.display = DisplayStyle.Flex;
            }

            string rule = hasPriority ? $"{preferredLabel} 우선 · 없으면 가까운 열부터 공격" : "가까운 열부터 공격";
            if (sourceSlot.x < 0)
                return $"사거리 {selector.FormationAttackRange}칸 · {rule}\n배치 위치를 선택하면 공격 가능한 적 열이 표시됩니다.";

            int lastReachable = -1;
            for (int i = 0; i < enemyColumns.Count; i++)
            {
                bool reachable = selector.IsEnemyColumnInRange(sourceSlot.x, i);
                enemyColumns[i].EnableInClassList("is-out-of-attack-range", !reachable);
                if (reachable) lastReachable = i;
            }

            if (lastReachable >= 0)
            {
                attackRangeBand.style.width = Length.Percent(100f * (lastReachable + 1) / enemyColumns.Count);
                attackRangeBand.AddToClassList("is-visible");
            }

            string reach = lastReachable < 0 ? "공격 가능한 적 열 없음" :
                $"적 {LineName((TargetLine)lastReachable)}까지";
            return $"사거리 {selector.FormationAttackRange}칸 · {reach}\n{rule}";
        }

        private void ShowSupportRange(int firstColumn, int columns, bool isHealing = false, int row = -1)
        {
            float columnWidth = 100f / PlayerFleetLoadout.ColumnCount;
            float rowHeight = 100f / PlayerFleetLoadout.RowCount;
            supportRangeBand.style.left = Length.Percent(firstColumn * columnWidth);
            supportRangeBand.style.width = Length.Percent(columns * columnWidth);
            supportRangeBand.style.top = Length.Percent(row < 0 ? 0f : row * rowHeight);
            supportRangeBand.style.height = Length.Percent(row < 0 ? 100f : rowHeight);
            supportRangeBand.EnableInClassList("range-healing", isHealing);
            for (int i = 0; i < slots.Count; i++)
            {
                Vector2Int position = PlayerFleetLoadout.GetEscortSlotCoordinates(i);
                slots[i].EnableInClassList("shows-support-range", InRange(position));
            }
            supportRangeBand.AddToClassList("is-visible");

            bool InRange(Vector2Int position) => position.x >= firstColumn &&
                position.x < firstColumn + columns && (row < 0 || row == position.y);
        }

        private static bool IsAffectedByProvider(FleetEffectProvider provider, Vector2Int sourceSlot, Vector2Int targetSlot)
        {
            foreach (FleetEffectDefinition effect in provider.Effects)
                if (effect != null && effect.AffectsFormationSlot(sourceSlot, targetSlot, false)) return true;
            return false;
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

        internal bool CanClose
        {
            get
            {
                if (fleetManager == null) return true;
                for (int i = 0; i < fleetManager.FormationSlotCount; i++)
                    if (fleetManager.GetFormationAt(i) != null) return true;
                return false;
            }
        }

        public void Close() => panelManager.CloseFleet();
        private void CloseToUpgrade()
        {
            if (isClosing || !CanClose) return;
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



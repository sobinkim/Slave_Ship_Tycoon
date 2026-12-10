using System.Collections.Generic;
using SB.Core.EventBus;
using SB.Scripts.Commander;
using SB.UI.Fleet;
using UnityEngine;
using UnityEngine.UIElements;

namespace SB.UI.Recruitment
{
    public sealed partial class RecruitmentToolkitScreen
    {
        private enum FruitOfferPhase { Closed, Opening, Choosing, Turning, Confirming }

        private static readonly string[] ActiveEffectIcon =
        {
            "......x..", "......xx.", "xxxxxxxxx", "......xx.", "......x.."
        };

        private static readonly string[] PassiveEffectIcon =
        {
            "..xxx..", ".x...x.", "x...xxx", "x....x.", ".x....x", "xxx...x", ".x...x.", "..xxx.."
        };

        private sealed class FruitOfferCard
        {
            public CommanderSkillData Fruit;
            public VisualElement Root;
            public VisualElement Face;
            public VisualElement Back;
            public Button Pick;
            public FruitOfferEdge Edge;
            public VisualElement Art;
            public VisualElement Effect;
            public VisualElement Backdrop;
            public VisualElement LaunchFlash;
            public VisualElement ConfirmShade;
            public VisualElement SoldStamp;
        }

        private readonly List<FruitOfferCard> fruitCards = new(3);
        private CommanderSkillManager fruitShop;
        private Button openFruitOffer;
        private VisualElement fruitOffer;
        private VisualElement fruitOfferCards;
        private VisualElement fruitOfferHalo;
        private VisualElement fruitShopPanel;
        private VisualElement fruitChest;
        private VisualElement fruitOfferStage;
        private VisualElement fruitChestProgress;
        private Button tapFruitChest;
        private VisualElement fruitChestLid;
        private VisualElement fruitChestLight;
        private VisualElement fruitOfferSparks;
        private VisualElement fruitOfferRays;
        private VisualElement fruitOfferPanel;
        private Label fruitOfferTitle;
        private Label fruitOfferCaption;
        private Label fruitKeyBalance;
        private Coroutine fruitOfferRoutine;
        private FruitOfferPhase fruitOfferPhase;
        private bool showingTestFruitOffer;
        private int frontFruitCard;
        private Vector2 fruitTapStart;
        private FruitCardHalo fruitHalo;
        private FruitCardHalo arrivingFruitHalo;
        private IVisualElementScheduledItem fruitCardMotion;

        public bool IsFruitOfferOpen => fruitOfferPhase != FruitOfferPhase.Closed;

        private void BindFruitShop()
        {
            fruitShop = FindFirstObjectByType<CommanderSkillManager>();
            openFruitOffer = root.Q<Button>("openFruitOffer");
            fruitOffer = root.Q("fruitOffer");
            fruitOfferCards = root.Q("fruitOfferCards");
            fruitOfferHalo = root.Q("fruitOfferHalo");
            fruitShopPanel = root.Q("shopPanel");
            fruitChest = root.Q("fruitChest");
            fruitOfferStage = root.Q("fruitOfferStage");
            fruitChestProgress = root.Q("fruitChestProgress");
            BindFruitCabin();
            tapFruitChest = root.Q<Button>("tapFruitChest");
            fruitChestLid = root.Q("fruitChestLid");
            fruitChestLight = root.Q("fruitChestLight");
            fruitOfferSparks = root.Q("fruitOfferSparks");
            fruitOfferRays = root.Q("fruitOfferRays");
            fruitOfferPanel = root.Q("fruitOfferPanel");
            fruitOfferTitle = root.Q<Label>("fruitOfferTitle");
            fruitOfferCaption = root.Q<Label>("fruitOfferCaption");
            fruitKeyBalance = root.Q<Label>("fruitKeyBalance");

            Sprite keyIcon = CommanderSkillManager.FruitKeyIcon;
            ShipCardPresentation.SetIcon(root.Q("fruitKeyIcon"), keyIcon);

            openFruitOffer.clicked += ShowFruitOffer;
            tapFruitChest.clicked += TapFruitChest;
            fruitOfferStage.RegisterCallback<GeometryChangedEvent>(OnFruitOfferStageGeometryChanged);
            fruitChestLight.generateVisualContent += DrawFruitChestLight;
            fruitOfferRays.generateVisualContent += DrawFruitRevealRays;
            fruitOfferHalo.generateVisualContent += DrawFruitOfferHalo;
            fruitCardMotion = fruitOffer.schedule.Execute(AnimateFruitCardArt).Every(32);
            fruitCardMotion.Pause();
            fruitOfferCards.parent.RegisterCallback<GeometryChangedEvent>(FitFruitDeck);
            fruitOfferCards.RegisterCallback<GeometryChangedEvent>(OnFruitOfferGeometryChanged);
            fruitOffer.RegisterCallback<PointerDownEvent>(OnFruitOfferPointerDown, TrickleDown.TrickleDown);
            fruitOffer.RegisterCallback<ClickEvent>(OnFruitOfferClick);
            fruitOffer.RegisterCallback<KeyDownEvent>(OnFruitOfferKeyDown);
            Bus<FruitKeyDroppedEvent>.OnEvent += OnShopFruitKeyDropped;
            Bus<CaptainFruitAcquiredEvent>.OnEvent += OnShopFruitAcquired;

            ResetFruitOffer();
            RefreshFruitShop();
            if (fruitShop != null && fruitShop.TryResumeFruitOffer(out var cards))
                PresentFruitOffer(cards, false);
        }

        private void UnbindFruitShop()
        {
            Bus<FruitKeyDroppedEvent>.OnEvent -= OnShopFruitKeyDropped;
            Bus<CaptainFruitAcquiredEvent>.OnEvent -= OnShopFruitAcquired;
            if (openFruitOffer == null) return;
            openFruitOffer.clicked -= ShowFruitOffer;
            tapFruitChest.clicked -= TapFruitChest;
            fruitOfferStage.UnregisterCallback<GeometryChangedEvent>(OnFruitOfferStageGeometryChanged);
            fruitChestLight.generateVisualContent -= DrawFruitChestLight;
            fruitOfferRays.generateVisualContent -= DrawFruitRevealRays;
            fruitOfferHalo.generateVisualContent -= DrawFruitOfferHalo;
            fruitOfferCards.parent.UnregisterCallback<GeometryChangedEvent>(FitFruitDeck);
            fruitOfferCards.UnregisterCallback<GeometryChangedEvent>(OnFruitOfferGeometryChanged);
            fruitOffer.UnregisterCallback<PointerDownEvent>(OnFruitOfferPointerDown, TrickleDown.TrickleDown);
            fruitOffer.UnregisterCallback<ClickEvent>(OnFruitOfferClick);
            fruitOffer.UnregisterCallback<KeyDownEvent>(OnFruitOfferKeyDown);
            if (fruitOfferRoutine != null) StopCoroutine(fruitOfferRoutine);
            fruitOfferRoutine = null;
            ResetFruitOffer();
            UnbindFruitCabin();
            fruitCardMotion = null;
            openFruitOffer = null;
        }

        private void OnShopFruitKeyDropped(FruitKeyDroppedEvent evt) => RefreshFruitShop();
        private void OnShopFruitAcquired(CaptainFruitAcquiredEvent evt)
        {
            RefreshFruitShop();
            if (fruitOfferPhase == FruitOfferPhase.Choosing)
                ShowFruitCards();
        }

        private void RefreshFruitShop()
        {
            int count = fruitShop != null ? fruitShop.FruitKeyCount : 0;
            bool hasCandidates = fruitShop != null && fruitShop.HasUnownedFruit;
            bool canTest = fruitShop != null && fruitShop.IsTestFruitOffer;
            fruitKeyBalance.text = canTest ? $"테스트 열쇠 {count:N0}개"
                : hasCandidates ? $"보유 열쇠 {count:N0}개" : "모든 열매 수집 완료";
            openFruitOffer.SetEnabled((hasCandidates || canTest) && count > 0);
        }

        private void ShowFruitOffer()
        {
            if (IsResultOpen || IsAtlasOpen) return;
            if (fruitShop != null && fruitShop.TryOpenFruitOffer(out var cards))
                PresentFruitOffer(cards, true);
            else
                RefreshFruitShop();
        }

        private void PresentFruitOffer(IReadOnlyList<CommanderSkillData> cards, bool playReveal)
        {
            frontFruitCard = 0;
            showingTestFruitOffer = fruitShop != null && fruitShop.IsTestFruitOffer;
            fruitOfferPhase = FruitOfferPhase.Opening;
            foreach (CommanderSkillData fruit in cards)
            {
                FruitOfferCard offerCard = BuildFruitOfferCard(fruit);
                fruitCards.Add(offerCard);
                fruitOfferCards.Add(offerCard.Root);
            }
            while (frontFruitCard < fruitCards.Count - 1 && !CanPickFruit(fruitCards[frontFruitCard]))
                frontFruitCard++;

            fruitOfferTitle.text = "열매 뽑기";
            fruitOfferTitle.parent.style.visibility = Visibility.Visible;
            fruitOfferCaption.text = string.Empty;
            fruitShopPanel.AddToClassList("hidden");
            fruitOffer.RemoveFromClassList("hidden");
            fruitOfferCards.EnableInClassList("hidden", playReveal);
            fruitOfferCards.style.opacity = playReveal ? 0f : 1f;
            fruitCardMotion.Resume();
            SetResultOpen(true);

            StartFruitCabinView();
            fruitChest.RemoveFromClassList("hidden");
            if (playReveal)
            {
                fruitOfferRoutine = StartCoroutine(RevealFruitOffer());
            }
            else
            {
                ShowFruitCards();
            }
        }

        private FruitOfferCard BuildFruitOfferCard(CommanderSkillData fruit)
        {
            var card = new VisualElement { pickingMode = PickingMode.Ignore };
            card.AddToClassList("fruit-offer-card");
            var edge = new FruitOfferEdge(fruit.SkillType);
            var frame = new VisualElement { pickingMode = PickingMode.Ignore };
            frame.AddToClassList("fruit-card-frame-art");
            frame.generateVisualContent += edge.DrawFrame;

            var back = new VisualElement { pickingMode = PickingMode.Ignore };
            back.AddToClassList("fruit-card-back");
            back.Add(frame);
            var compass = new VisualElement { pickingMode = PickingMode.Ignore };
            compass.AddToClassList("fruit-card-compass");
            compass.generateVisualContent += FruitOfferEdge.DrawCompass;
            back.Add(compass);
            card.Add(back);

            var face = new VisualElement();
            face.AddToClassList("fruit-card-face");
            var header = new VisualElement { pickingMode = PickingMode.Ignore };
            header.AddToClassList("fruit-card-header");
            var roleMount = new VisualElement { pickingMode = PickingMode.Ignore };
            roleMount.AddToClassList("fruit-card-icon-socket");
            roleMount.AddToClassList("fruit-card-icon-socket-left");
            roleMount.generateVisualContent += edge.DrawRoleSocket;
            var nameplate = new VisualElement { pickingMode = PickingMode.Ignore };
            nameplate.AddToClassList("fruit-card-nameplate");
            if (showingTestFruitOffer)
                AddFruitLabel(nameplate, "테스트", "fruit-card-test");
            AddFruitLabel(nameplate, $"{fruit.FruitName} 열매", "fruit-card-name");
            header.Add(nameplate);
            var portrait = new VisualElement { pickingMode = PickingMode.Ignore };
            portrait.AddToClassList("fruit-card-portrait");
            var backdrop = new VisualElement { pickingMode = PickingMode.Ignore };
            backdrop.AddToClassList("fruit-card-art-layer");
            ShipCardPresentation.SetIcon(backdrop, fruit.OfferCardBackdrop);
            portrait.Add(backdrop);
            VisualElement effect;
            if (fruit.OfferCardEffect == null)
            {
                var fleetBackdrop = new CaptainFruitBackdrop();
                fleetBackdrop.SetFruit(fruit.SkillType);
                effect = fleetBackdrop;
            }
            else
            {
                effect = new VisualElement { pickingMode = PickingMode.Ignore };
                ShipCardPresentation.SetIcon(effect, fruit.OfferCardEffect);
            }
            effect.AddToClassList("fruit-card-art-layer");
            portrait.Add(effect);
            var icon = new VisualElement { pickingMode = PickingMode.Ignore };
            icon.AddToClassList("fruit-offer-icon");
            ShipCardPresentation.SetIcon(icon, fruit.OfferFruitArt);
            portrait.Add(icon);
            face.Add(portrait);

            var shell = new VisualElement { pickingMode = PickingMode.Ignore };
            shell.AddToClassList("fruit-card-shell");
            face.Add(shell);
            face.Add(roleMount);
            face.Add(header);

            face.Add(BuildFruitCardEffects(card, fruit));

            var pick = new Button(() => SelectFruitOffer(fruit.SkillType)) { text = "이 열매 선택" };
            pick.AddToClassList("harbor-button");
            pick.AddToClassList("primary-button");
            pick.AddToClassList("fruit-shop-button");
            pick.AddToClassList("fruit-card-pick");
            pick.SetEnabled(false);
            face.Add(pick);
            var soldStamp = new VisualElement { pickingMode = PickingMode.Ignore };
            soldStamp.AddToClassList("fruit-card-sold-stamp");
            soldStamp.AddToClassList("hidden");
            soldStamp.generateVisualContent += DrawFruitSoldSeal;
            face.Add(soldStamp);
            face.AddToClassList("hidden");
            card.Add(face);

            edge.AddToClassList("fruit-card-edge");
            card.Add(edge);
            var launchFlash = new VisualElement { pickingMode = PickingMode.Ignore };
            launchFlash.AddToClassList("fruit-card-launch-flash");
            launchFlash.generateVisualContent += DrawFruitCardLaunchFlash;
            card.Add(launchFlash);
            var confirmShade = new VisualElement { pickingMode = PickingMode.Ignore };
            confirmShade.AddToClassList("fruit-card-confirm-shade");
            card.Add(confirmShade);
            return new FruitOfferCard
            {
                Fruit = fruit, Root = card, Back = back, Face = face, Pick = pick, Edge = edge,
                Art = icon, Effect = effect, Backdrop = backdrop, LaunchFlash = launchFlash,
                ConfirmShade = confirmShade, SoldStamp = soldStamp
            };
        }

        private static void AddFruitLabel(VisualElement card, string text, string style)
        {
            var label = new Label(text) { pickingMode = PickingMode.Ignore };
            label.AddToClassList(style);
            card.Add(label);
        }

        private VisualElement BuildFruitCardEffects(VisualElement card, CommanderSkillData fruit)
        {
            var effects = new VisualElement { pickingMode = PickingMode.Ignore };
            effects.AddToClassList("fruit-card-effects");
            var passive = CaptainFruitPassive.Get(fruit);
            string activeDescription = GetFruitCardActiveDescription(fruit);
            string passiveDescription = GetFruitCardPassiveDescription(fruit.SkillType, passive.Description);
            bool showPassive = false;
            var heading = new Label { pickingMode = PickingMode.Ignore };
            heading.AddToClassList("fruit-card-effect-heading");
            effects.Add(heading);

            var scroll = new ScrollView(ScrollViewMode.Vertical)
            {
                horizontalScrollerVisibility = ScrollerVisibility.Hidden,
                verticalScrollerVisibility = ScrollerVisibility.Auto
            };
            scroll.AddToClassList("fruit-card-effect-copy");
            var description = new Label { pickingMode = PickingMode.Ignore };
            description.AddToClassList("fruit-card-description");
            scroll.Add(description);
            effects.Add(scroll);

            var toggle = new Button();
            toggle.AddToClassList("fruit-card-effect-toggle");
            var plate = new VisualElement { pickingMode = PickingMode.Ignore };
            plate.AddToClassList("fruit-card-effect-plate");
            plate.generateVisualContent += FruitOfferEdge.DrawEffectSwitchPlate;
            toggle.Add(plate);
            var icon = new VisualElement { pickingMode = PickingMode.Ignore };
            icon.AddToClassList("fruit-card-effect-icon");
            icon.generateVisualContent += context =>
            {
                string[] glyph = showPassive ? ActiveEffectIcon : PassiveEffectIcon;
                const float pixelSize = 3f;
                Vector2 center = context.visualElement.contentRect.center;
                var origin = new Vector2(
                    Mathf.Round(center.x - glyph[0].Length * pixelSize * 0.5f),
                    Mathf.Round(center.y - glyph.Length * pixelSize * 0.5f));
                PaintFruitPixelGlyph(context.painter2D, glyph, origin, pixelSize, new Color32(246, 223, 168, 255));
            };
            toggle.Add(icon);
            var toggleLabel = new Label { pickingMode = PickingMode.Ignore };
            toggleLabel.AddToClassList("fruit-card-effect-toggle-label");
            toggle.Add(toggleLabel);
            effects.Add(toggle);

            void ShowEffect()
            {
                heading.text = showPassive
                    ? string.IsNullOrEmpty(passive.Name) ? "패시브" : $"패시브 · {passive.Name}"
                    : $"액티브 · 재사용 {fruit.Cooldown:0.#}초";
                toggleLabel.text = showPassive ? "액티브 보기" : "패시브 보기";
                icon.MarkDirtyRepaint();
                description.text = showPassive ? passiveDescription : activeDescription;
                scroll.scrollOffset = Vector2.zero;
            }

            toggle.clicked += () =>
            {
                if (!IsFrontFruitCard(card)) return;
                showPassive = !showPassive;
                ShowEffect();
            };
            ShowEffect();
            return effects;
        }

        private static string GetFruitCardActiveDescription(CommanderSkillData fruit) => fruit switch
        {
            LightningStrikeSkillData lightning =>
                $"적 함선과 수면 위 크리쳐에\n낙뢰. 대상당 피해 {lightning.Damage:0.#}.",
            FleetQuickfireSkillData quickfire =>
                $"생존 아군 함선 공속\n{quickfire.Duration:0.##}초간 {quickfire.AttackSpeedMultiplier:0.##}배.",
            FleetIroncladSkillData ironclad =>
                $"생존 아군 함선이 {ironclad.Duration:0.##}초간\n받는 피해 {(1f - ironclad.IncomingDamageMultiplier) * 100f:0.#}% 감소.",
            PetrifyingCharmSkillData charm =>
                $"적 함선과 해양 크리쳐를\n서서히 석화. {charm.Duration:0.##}초 정지.",
            FrostSkillData frost =>
                $"일반 적 {frost.Duration:0.##}초 빙결. 해빙 후\n{frost.SlowSeconds:0.##}초간 공속과 크리쳐\n이동 속도가 서서히 회복.",
            _ => fruit.Description
        };

        private static string GetFruitCardPassiveDescription(CommanderSkillType type, string description) => type switch
        {
            CommanderSkillType.LightningStrike =>
                $"기본 공격 후 생존한 적에\n{CaptainFruitPassive.LightningChance:0%} 확률로 낙뢰.\n공격력의 {CaptainFruitPassive.LightningDamageRatio:0%} 추가 피해.",
            CommanderSkillType.FleetQuickfire =>
                $"장착 함선 발사마다\n공속 {CaptainFruitPassive.QuickfireSpeedPerShot:0%} 증가. 지원탄 포함.\n전투 종료 시 초기화.",
            CommanderSkillType.FleetIronclad =>
                $"피격 {CaptainFruitPassive.ShieldHits}회 시 최대 체력의\n{CaptainFruitPassive.ShieldRatio:0%} 보호막 {CaptainFruitPassive.ShieldDuration:0.#}초.\n재사용 {CaptainFruitPassive.ShieldCooldown:0.#}초.",
            CommanderSkillType.FireArrowRain =>
                $"기본 공격 명중 후 {CaptainFruitPassive.BurnDuration:0.#}초간\n준 피해의 {CaptainFruitPassive.BurnRatio:0%} 추가 피해.\n재사용 {CaptainFruitPassive.BurnCooldown:0.#}초.",
            CommanderSkillType.PetrifyingCharm =>
                $"일반 적 기본 공격 시 {CaptainFruitPassive.MarkDuration:0.#}초 표식.\n아군 기본 공격에 {CaptainFruitPassive.FreezeDuration:0.#}초 석화.\n적마다 재사용 {CaptainFruitPassive.FreezeCooldown:0.#}초.",
            _ => string.IsNullOrEmpty(description) ? "패시브 효과 없음" : description
        };

        private bool IsFrontFruitCard(VisualElement card) =>
            fruitOfferPhase == FruitOfferPhase.Choosing && fruitCards[frontFruitCard].Root == card;

        private void OnFruitOfferPointerDown(PointerDownEvent evt) => fruitTapStart = evt.position;

        private void FitFruitDeck(GeometryChangedEvent evt)
        {
            // The card shell is 263 x 375 and all face regions are relative to it.
            const float shellAspect = 263f / 375f;
            Rect area = evt.newRect;
            if (area.width <= 0f || area.height <= 0f) return;

            float width = Mathf.Min(area.width * 0.58f, area.height * shellAspect);
            float height = width / shellAspect;
            fruitOfferCards.style.width = width;
            fruitOfferCards.style.height = height;
            fruitOfferCards.style.left = Mathf.Round((area.width - width) * 0.5f);
            fruitOfferCards.style.top = Mathf.Round((area.height - height) * 0.5f);
        }

        private void OnFruitOfferGeometryChanged(GeometryChangedEvent evt)
        {
            if (fruitOfferPhase == FruitOfferPhase.Choosing)
                LayoutFruitCards();
        }

        private void OnFruitOfferClick(ClickEvent evt)
        {
            if (fruitOfferPhase != FruitOfferPhase.Choosing || evt.button != 0 ||
                (fruitTapStart - (Vector2)evt.position).sqrMagnitude > 18f * 18f) return;
            var pick = fruitCards[frontFruitCard].Pick;
            if (pick.enabledSelf && evt.target is VisualElement buttonTarget && (pick == buttonTarget || pick.Contains(buttonTarget)))
                return;
            if (evt.target is VisualElement target && (
                target is Scroller || target.GetFirstAncestorOfType<Scroller>() != null)) return;
            if (evt.target is Button toggle && toggle.ClassListContains("fruit-card-effect-toggle") &&
                fruitCards[frontFruitCard].Root.Contains(toggle)) return;
            TurnFruitOffer();
        }

        private void OnFruitOfferKeyDown(KeyDownEvent evt)
        {
            if (evt.keyCode != KeyCode.RightArrow) return;
            if (TurnFruitOffer()) evt.StopPropagation();
        }

        private bool TurnFruitOffer()
        {
            if (fruitOfferPhase != FruitOfferPhase.Choosing || fruitCards.Count < 2) return false;
            fruitOfferPhase = FruitOfferPhase.Turning;
            fruitCards[frontFruitCard].Pick.SetEnabled(false);
            fruitOfferRoutine = StartCoroutine(AnimateFruitCardTurn());
            return true;
        }

        private void SelectFruitOffer(CommanderSkillType type)
        {
            if (fruitOfferPhase != FruitOfferPhase.Choosing || fruitCards[frontFruitCard].Fruit.SkillType != type ||
                !CanPickFruit(fruitCards[frontFruitCard]))
                return;

            fruitOfferPhase = FruitOfferPhase.Confirming;
            fruitCards[frontFruitCard].Pick.SetEnabled(false);
            if (fruitShop != null && fruitShop.TrySelectFruit(type))
            {
                if (showingTestFruitOffer) RefreshFruitShop();
                fruitOfferRoutine = StartCoroutine(ConfirmFruitCard());
                return;
            }

            RefreshFruitOffer();
        }

        private void RefreshFruitOffer()
        {
            ResetFruitOffer();
            if (fruitShop != null && fruitShop.TryOpenFruitOffer(out var cards))
            {
                PresentFruitOffer(cards, false);
                return;
            }
            SetResultOpen(false);
            RefreshFruitShop();
        }

        private void ShowFruitCards()
        {
            if (!fruitCards.Exists(CanPickFruit))
            {
                RefreshFruitOffer();
                return;
            }
            SetFruitPose(fruitChest, Vector2.zero, Vector2.one, 0f, 1f);
            SetFruitChestLidFlight(FruitChestArtRect(fruitChest.contentRect.size), 1f);
            fruitLidOpen = 1f;
            fruitChestGlow = 0f;
            fruitChestLight.MarkDirtyRepaint();
            fruitChestProgress.AddToClassList("hidden");
            tapFruitChest.AddToClassList("hidden");
            SetFruitCardFocus(fruitCards[frontFruitCard].Edge.Accent, 1f);
            fruitOfferCards.style.opacity = 1f;
            fruitOfferPhase = FruitOfferPhase.Choosing;
            fruitOfferTitle.parent.style.visibility = Visibility.Hidden;
            LayoutFruitCards();
            fruitOfferCaption.text = fruitCards.Count > 1
                ? "탭해서 다음 카드 보기 ›"
                : "가져갈 열매를 선택하세요.";
            if (fruitCards[frontFruitCard].Pick.enabledSelf)
                fruitCards[frontFruitCard].Pick.Focus();
            else
                fruitOffer.Focus();
        }

        private void LayoutFruitCards()
        {
            for (int depth = fruitCards.Count - 1; depth >= 0; depth--)
            {
                FruitOfferCard card = FruitCardAtDepth(depth);
                bool front = depth == 0;
                card.Root.BringToFront();
                ApplyFruitCardPose(card, FruitCardOffset(depth), FruitCardScale(depth), FruitCardTilt(depth), 1f);
                SetFruitCardFace(card, true);
                bool canPick = CanPickFruit(card);
                card.Pick.text = canPick ? "이 열매 선택" : "보유 중";
                card.Pick.EnableInClassList("fruit-card-owned", !canPick);
                card.Pick.SetEnabled(canPick && front && fruitOfferPhase == FruitOfferPhase.Choosing);
                card.Edge.SetDepth(depth);
                card.Edge.SetImpact(0f);
                card.LaunchFlash.style.opacity = 0f;
            }
        }

        private static void SetFruitCardFace(FruitOfferCard card, bool front)
        {
            card.Face.EnableInClassList("hidden", !front);
            card.Back.EnableInClassList("hidden", front);
        }

        private FruitOfferCard FruitCardAtDepth(int depth) =>
            fruitCards[(frontFruitCard + depth) % fruitCards.Count];

        private bool CanPickFruit(FruitOfferCard card) =>
            fruitShop != null && (showingTestFruitOffer || !fruitShop.OwnsFruit(card.Fruit.SkillType));

        private void ResetFruitOffer()
        {
            fruitOfferPhase = FruitOfferPhase.Closed;
            showingTestFruitOffer = false;
            fruitOffer.AddToClassList("hidden");
            fruitOffer.RemoveFromClassList("fruit-offer-focused");
            fruitHalo = default;
            arrivingFruitHalo = default;
            fruitOfferHalo.AddToClassList("hidden");
            fruitCardMotion?.Pause();
            StopFruitCabinView();
            fruitChest.AddToClassList("hidden");
            tapFruitChest.AddToClassList("hidden");
            fruitOfferRays.AddToClassList("hidden");
            fruitOfferPanel.style.translate = StyleKeyword.Null;
            fruitOfferPanel.style.scale = StyleKeyword.Null;
            fruitOffer.style.opacity = StyleKeyword.Null;
            fruitOfferCards.AddToClassList("hidden");
            fruitOfferCards.Clear();
            fruitOfferSparks.Clear();
            fruitCards.Clear();
            if (!IsAtlasOpen) fruitShopPanel.RemoveFromClassList("hidden");
        }
    }
}

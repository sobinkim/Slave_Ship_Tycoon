using System.Collections.Generic;
using SB.Core.EventBus;
using SB.Scripts.Commander;
using SB.Scripts.Fleet;
using SB.Scripts.Fleet.Effects;
using SB.UI.Recruitment;
using UnityEngine;
using UnityEngine.UIElements;

namespace SB.UI.InGame
{
    [DisallowMultipleComponent]
    public sealed class CommanderToolkitController : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private UIDocument document;
        [SerializeField] private CommanderSkillManager manager;

        [Header("Auto Use Feedback")]
        [SerializeField, Min(0f)] private float autoGearDegreesPerSecond = 80f;

        private readonly List<(Button Button, SkillCooldownWater Cooldown)> skillButtons = new();
        private readonly List<(CommanderSkillData Skill, Button Icon, VisualElement Charge)> passiveIcons = new();
        private VisualElement passiveHud;
        private VisualElement passiveTooltip;
        private Button constellationPassiveIcon;
        private Button bulwarkPassiveIcon;
        private FrontlineBulwark displayedBulwark;
        private Constellation? displayedConstellation;
        private VisualElement root;
        private Button autoButton;
        private VisualElement autoGear;
        private float autoGearAngle;
        private int builtSlotCount = -1;

        private sealed class SkillCooldownWater : VisualElement
        {
            private const float ColumnWidth = 6f;
            private const float PixelHeight = 3f;
            private const float MaxWaveHeight = 7f;
            private const float DrainSmoothTime = 0.09f;
            private static readonly Color32 SurfaceTint = new(85, 121, 111, 86);
            private static readonly Color32 DepthTint = new(59, 91, 82, 110);
            private static readonly Color32 RippleTint = new(117, 143, 130, 130);
            private static readonly Color32 CrestTint = new(158, 179, 162, 174);
            private static readonly Color32 ReadyGlintTint = new(206, 224, 195, 246);
            private readonly float slotPhase;
            private float progress;
            private float drainVelocity;
            private float waveTime;
            private float readyProgress;

            public SkillCooldownWater(int slotIndex)
            {
                pickingMode = PickingMode.Ignore;
                AddToClassList("skill-cooldown-water");
                slotPhase = slotIndex * 1.7f;
                generateVisualContent += DrawWater;
            }

            public void SetProgress(float targetProgress, bool animateDrain = false, float readiness = 0f)
            {
                float newProgress = targetProgress;
                if (animateDrain && targetProgress < progress - 0.005f)
                    newProgress = Mathf.SmoothDamp(progress, targetProgress, ref drainVelocity, DrainSmoothTime);
                else
                    drainVelocity = 0f;
                float newWaveTime = newProgress > 0f ? Time.time : 0f;
                if (newProgress == progress && newWaveTime == waveTime && readiness == readyProgress) return;
                progress = newProgress;
                waveTime = newWaveTime;
                readyProgress = readiness;
                MarkDirtyRepaint();
            }

            private void DrawWater(MeshGenerationContext context)
            {
                float width = contentRect.width;
                float height = contentRect.height;
                if (!(progress > 0f && width > 0f && height > 0f)) return;

                float fullWaterline = PixelHeight;
                float waterline = Mathf.Lerp(height, Mathf.Min(fullWaterline, height), progress);
                float rippleHeight = Mathf.Lerp(MaxWaveHeight, PixelHeight, Mathf.InverseLerp(0.85f, 1f, progress));
                float waveHeight = Mathf.Min(rippleHeight, height - waterline);
                float drainTilt = 13f * Mathf.Clamp01(-drainVelocity * 0.14f);
                float phase = waveTime * 3.2f + slotPhase;
                float glintProgress = readyProgress > 0f ? readyProgress : 1f;
                float glintCenter = Mathf.Lerp(-0.14f, 1.14f, glintProgress);
                float glintStrength = 1f - Mathf.SmoothStep(0f, 1f, glintProgress);
                int columnCount = Mathf.CeilToInt(width / ColumnWidth);
                MeshWriteData mesh = context.Allocate(columnCount * 12, columnCount * 18);
                ushort vertex = 0;

                for (int column = 0; column < columnCount; column++)
                {
                    float left = column * ColumnWidth;
                    float right = Mathf.Min(left + ColumnWidth, width);
                    float x = (left + right) * 0.5f / width;
                    float swell = Mathf.Sin(x * 9.5f - phase);
                    float ripple = Mathf.Sin(x * 16f - phase * 1.4f);
                    float surface = waterline + (swell * 0.78f + ripple * 0.22f) * waveHeight + (x - 0.5f) * drainTilt;
                    surface = Mathf.Clamp(Mathf.Round(surface / PixelHeight) * PixelHeight, 0f, height);
                    Color32 foam = swell < -0.35f ? CrestTint : RippleTint;
                    float glint = glintStrength * Mathf.Clamp01(1f - Mathf.Abs(x - glintCenter) * 5f);
                    foam = Color32.Lerp(foam, ReadyGlintTint, glint);
                    float foamHeight = glint > 0.55f ? PixelHeight * 2f : PixelHeight;
                    float foamBottom = Mathf.Min(surface + foamHeight, height);
                    float shallowBottom = Mathf.Min(foamBottom + PixelHeight * 2f, height);

                    WriteQuad(mesh, vertex, left, shallowBottom, right, height, DepthTint);
                    WriteQuad(mesh, (ushort)(vertex + 4), left, foamBottom, right, shallowBottom, SurfaceTint);
                    WriteQuad(mesh, (ushort)(vertex + 8), left, surface, right, foamBottom, foam);
                    vertex += 12;
                }
            }

            private static void WriteQuad(MeshWriteData mesh, ushort first, float left, float top, float right,
                float bottom, Color32 tint)
            {
                mesh.SetNextVertex(new Vertex { position = new Vector3(left, top, Vertex.nearZ), tint = tint });
                mesh.SetNextVertex(new Vertex { position = new Vector3(right, top, Vertex.nearZ), tint = tint });
                mesh.SetNextVertex(new Vertex { position = new Vector3(right, bottom, Vertex.nearZ), tint = tint });
                mesh.SetNextVertex(new Vertex { position = new Vector3(left, bottom, Vertex.nearZ), tint = tint });
                mesh.SetNextIndex(first);
                mesh.SetNextIndex((ushort)(first + 1));
                mesh.SetNextIndex((ushort)(first + 2));
                mesh.SetNextIndex(first);
                mesh.SetNextIndex((ushort)(first + 2));
                mesh.SetNextIndex((ushort)(first + 3));
            }
        }

        private void OnEnable()
        {
            if (document == null || manager == null)
            { Debug.LogError("CommanderToolkitController의 Document와 Manager를 연결하세요.", this); return; }
            root = document.rootVisualElement;
            autoButton = root.Q<Button>("autoButton");
            autoGear = autoButton.Q("autoGear");
            autoGearAngle = 0f;
            autoButton.clicked += ToggleAuto;
            passiveHud = root.Q("captainPassiveHud");
            passiveTooltip = root.Q("captainPassiveTooltip");
            Bus<CommanderSkillLoadoutChangedEvent>.OnEvent += OnPassiveLoadoutChanged;
            manager.PassiveTriggered += OnPassiveTriggered;
            BuildPassiveIcons();
            BuildSkills();
        }
        private void Start() { BuildSkills(); BuildPassiveIcons(); }
        private void OnDisable()
        {
            Bus<CommanderSkillLoadoutChangedEvent>.OnEvent -= OnPassiveLoadoutChanged;
            if (manager != null) manager.PassiveTriggered -= OnPassiveTriggered;
            if (root == null) return;
            autoButton.clicked -= ToggleAuto;
            autoButton = null;
            autoGear = null;
            skillButtons.Clear();
            passiveHud?.Q("captainPassiveIcons")?.Clear();
            passiveIcons.Clear();
            constellationPassiveIcon = null;
            bulwarkPassiveIcon = null;
            displayedBulwark = null;
            displayedConstellation = null;
            HidePassiveTooltip();
            root = null;
        }

        private void OnPassiveLoadoutChanged(CommanderSkillLoadoutChangedEvent evt) => BuildPassiveIcons();

        private void BuildPassiveIcons()
        {
            if (passiveHud == null) return;
            VisualElement row = passiveHud.Q("captainPassiveIcons");
            row.Clear();
            passiveIcons.Clear();
            HidePassiveTooltip();
            for (int i = 0; i < manager.EquippedSlotCount; i++)
            {
                CommanderSkillData skill = manager.GetEquippedSkill(i);
                if (skill == null) continue;
                var passive = CaptainFruitPassive.Get(skill);
                if (string.IsNullOrEmpty(passive.Name)) continue;
                var icon = new Button { name = "passive-" + skill.SkillType };
                icon.AddToClassList("captain-passive-icon");
                var art = new VisualElement { pickingMode = PickingMode.Ignore };
                art.AddToClassList("captain-passive-art");
                ShipCardPresentation.SetIcon(art, skill.FruitIcon != null ? skill.FruitIcon : skill.Icon);
                icon.Add(art);
                VisualElement charge = null;
                if (skill.SkillType == CommanderSkillType.FleetQuickfire)
                {
                    charge = new Label { pickingMode = PickingMode.Ignore };
                    charge.AddToClassList("captain-passive-speed");
                    icon.Add(charge);
                }
                else if (skill.SkillType == CommanderSkillType.FleetIronclad)
                {
                    charge = new VisualElement { pickingMode = PickingMode.Ignore };
                    charge.AddToClassList("captain-passive-charge");
                    for (int pip = 0; pip < CaptainFruitPassive.ShieldHits; pip++)
                    {
                        var marker = new VisualElement { pickingMode = PickingMode.Ignore };
                        marker.AddToClassList("captain-passive-pip");
                        charge.Add(marker);
                    }
                    icon.Add(charge);
                }
                BindPassiveHint(icon, () => ShowPassiveTooltip(skill));
                row.Add(icon);
                passiveIcons.Add((skill, icon, charge));
            }
            if (constellationPassiveIcon != null) row.Add(constellationPassiveIcon);
            if (bulwarkPassiveIcon != null) row.Add(bulwarkPassiveIcon);
        }

        private void UpdateBulwarkPassive()
        {
            FrontlineBulwark wall = manager.ActiveFrontlineBulwark;
            if (passiveHud == null || ReferenceEquals(displayedBulwark, wall)) return;

            if (bulwarkPassiveIcon != null) HidePassiveTooltip();
            bulwarkPassiveIcon?.RemoveFromHierarchy();
            bulwarkPassiveIcon = null;
            displayedBulwark = wall;
            if (wall == null || wall.PassiveIcon == null) return;

            var icon = new Button { name = "frontlineBulwarkPassiveIcon" };
            icon.AddToClassList("captain-passive-icon");
            var art = new VisualElement { pickingMode = PickingMode.Ignore };
            art.AddToClassList("captain-passive-art");
            ShipCardPresentation.SetIcon(art, wall.PassiveIcon);
            icon.Add(art);
            BindPassiveHint(icon, () => ShowPassiveTooltip("방벽 · 방어 타입 시너지",
                "방어 타입 함선 3척으로 같은 세로 열을 채우면 발동합니다. " +
                $"해당 열의 방어함이 받는 피해 {(1f - wall.IncomingDamageMultiplier) * 100f:0.#}% 감소. " +
                $"방벽에 닿은 크리쳐 이동 속도 {(1f - Mathf.Clamp(wall.CreatureSpeedMultiplier, .1f, 1f)) * 100f:0.#}% 감소."));
            passiveHud.Q("captainPassiveIcons").Add(icon);
            bulwarkPassiveIcon = icon;
        }

        private void UpdateConstellationPassive()
        {
            ConstellationBattle battle = ConstellationBattle.Current;
            Constellation? active = battle?.Active;
            if (active != displayedConstellation)
            {
                if (constellationPassiveIcon != null) HidePassiveTooltip();
                constellationPassiveIcon?.RemoveFromHierarchy();
                constellationPassiveIcon = null;
                displayedConstellation = active;
                if (active is Constellation kind && passiveHud != null)
                {
                    var icon = new Button { name = "constellationPassiveIcon" };
                    icon.AddToClassList("captain-passive-icon");
                    var art = new ConstellationChart();
                    art.AddToClassList("captain-passive-art");
                    art.Show(kind, (1 << ConstellationCollection.StarCount) - 1);
                    icon.Add(art);
                    BindPassiveHint(icon, () => ShowPassiveTooltip(ConstellationArt.Name(kind), ConstellationArt.Effect(kind)));
                    passiveHud.Q("captainPassiveIcons").Add(icon);
                    constellationPassiveIcon = icon;
                }
            }
            if (constellationPassiveIcon != null)
                constellationPassiveIcon.EnableInClassList("just-triggered", Time.time - battle.LastActivation < 0.38f);
        }

        private void OnPassiveTriggered(CommanderSkillType type)
        {
            foreach (var entry in passiveIcons)
            {
                if (entry.Skill.SkillType != type) continue;
                entry.Icon.AddToClassList("just-triggered");
                if (entry.Icon.userData is IVisualElementScheduledItem pending) pending.Pause();
                Button icon = entry.Icon;
                icon.userData = icon.schedule.Execute(() => icon.RemoveFromClassList("just-triggered")).StartingIn(380);
                return;
            }
        }

        private void ShowPassiveTooltip(CommanderSkillData skill)
        {
            var passive = CaptainFruitPassive.Get(skill);
            ShowPassiveTooltip(passive.Name, $"{passive.Description}\n추천 · {CaptainFruitPassive.RecommendedShip(skill.SkillType)}");
        }

        private void BindPassiveHint(Button icon, System.Action show)
        {
            icon.RegisterCallback<PointerEnterEvent>(_ => show());
            icon.RegisterCallback<PointerLeaveEvent>(_ => HidePassiveTooltip());
            icon.RegisterCallback<FocusInEvent>(_ => show());
            icon.RegisterCallback<FocusOutEvent>(_ => HidePassiveTooltip());
            icon.clicked += show;
        }

        private void ShowPassiveTooltip(string name, string description)
        {
            if (passiveTooltip == null) return;
            passiveTooltip.Q<Label>("captainPassiveName").text = name;
            passiveTooltip.Q<Label>("captainPassiveDescription").text = description;
            passiveTooltip.RemoveFromClassList("hidden");
        }

        private void HidePassiveTooltip() => passiveTooltip?.AddToClassList("hidden");

        private void ToggleAuto() => manager.SetAutoUseEnabled(!manager.IsAutoUseEnabled);

        private static void AddIcon(Button button)
        {
            var icon = new VisualElement { name = "icon", pickingMode = PickingMode.Ignore };
            icon.AddToClassList("skill-icon"); button.Add(icon);
            var missing = new Label { name = "missingIcon", pickingMode = PickingMode.Ignore };
            missing.AddToClassList("skill-empty-mark"); button.Add(missing);
        }
        private static void SetIcon(Button button, CommanderSkillData skill)
        {
            ShipCardPresentation.SetIcon(button.Q("icon"), skill != null ? skill.FruitIcon : null);
            Label missing = button.Q<Label>("missingIcon");
            missing.text = skill != null ? skill.DisplayName : "+";
            missing.EnableInClassList("skill-icon-fallback", skill != null);
            button.EnableInClassList("has-text-icon", skill != null && skill.FruitIcon == null);
            missing.EnableInClassList("hidden", skill != null && skill.FruitIcon != null);
        }
        private void BuildSkills()
        {
            if (root == null) return;
            skillButtons.Clear();
            VisualElement bar = root.Q("skillBar");
            bar.Clear();
            builtSlotCount = manager.EquippedSlotCount;
            bar.EnableInClassList("has-extra-slots", builtSlotCount > 6);
            for (int i = 0; i < builtSlotCount; i++)
            {
                int slotIndex = i;
                var skillCell = new VisualElement(); skillCell.AddToClassList("skill-cell");
                Button use = null;
                IVisualElementScheduledItem settingsRequest = null;
                use = new Button(() =>
                {
                    CommanderSkillData skill = manager.GetEquippedSkill(slotIndex);
                    if (skill != null) manager.TryUseSkill(skill.SkillType);
                    else
                    {
                        use.AddToClassList("is-tapped");
                        settingsRequest?.Pause();
                        settingsRequest = use.schedule.Execute(() =>
                        {
                            use.RemoveFromClassList("is-tapped");
                            Bus<CommanderSkillSettingsRequestedEvent>.Raise(new CommanderSkillSettingsRequestedEvent());
                        }).StartingIn(160);
                    }
                });
                use.AddToClassList("harbor-button"); use.AddToClassList("command-skill");
                var cooldownWater = new SkillCooldownWater(slotIndex);
                use.Add(cooldownWater);
                AddIcon(use);
                var status = new Label { name = "skillStatus", pickingMode = PickingMode.Ignore };
                status.AddToClassList("skill-status"); status.AddToClassList("hidden"); use.Add(status);
                skillCell.Add(use);
                var skillName = new Label { name = "skillName", pickingMode = PickingMode.Ignore }; skillName.AddToClassList("skill-caption"); skillCell.Add(skillName);
                bar.Add(skillCell); skillButtons.Add((use, cooldownWater));

            }
        }

        private void LateUpdate()
        {
            if (root == null) return;
            UpdateConstellationPassive();
            UpdateBulwarkPassive();
            bool showPassives = bulwarkPassiveIcon != null || constellationPassiveIcon != null ||
                (manager.IsBattleRunning && passiveIcons.Count > 0);
            passiveHud?.EnableInClassList("hidden", !showPassives);
            if (!showPassives) HidePassiveTooltip();
            foreach (var entry in passiveIcons)
            {
                entry.Icon.EnableInClassList("is-captain-down", !manager.HasLivingCaptain(entry.Skill.SkillType));
                if (entry.Charge == null) continue;
                int count = manager.GetPassiveCharge(entry.Skill.SkillType);
                if (entry.Charge is Label speed)
                {
                    if (speed.userData is not int previousCount || previousCount != count)
                    {
                        speed.text = $"+{count * CaptainFruitPassive.QuickfireSpeedPerShot * 100f:0}%";
                        speed.userData = count;
                    }
                    continue;
                }
                for (int i = 0; i < entry.Charge.childCount; i++)
                    entry.Charge[i].EnableInClassList("is-filled", i < count);
            }
            if (builtSlotCount != manager.EquippedSlotCount) BuildSkills();
            bool autoEnabled = manager.IsAutoUseEnabled;
            autoButton.tooltip = autoEnabled ? "스킬 자동 사용 켬" : "스킬 자동 사용 끔";
            autoButton.EnableInClassList("is-auto-enabled", autoEnabled);
            if (autoEnabled && autoGear != null)
            {
                autoGearAngle = Mathf.Repeat(autoGearAngle + autoGearDegreesPerSecond * Time.unscaledDeltaTime, 360f);
                autoGear.style.rotate = new Rotate(Angle.Degrees(autoGearAngle));
            }
            for (int i = 0; i < skillButtons.Count; i++)
            {
                var (button, cooldownWater) = skillButtons[i];
                CommanderSkillData skill = manager.GetEquippedSkill(i);
                button.parent.Q<Label>("skillName").text = skill != null ? skill.DisplayName : "미장착";
                SetIcon(button, skill);
                CommanderSkillRuntimeState state = null;
                bool hasSkill = skill != null && manager.TryGetRuntimeState(skill.SkillType, out state);
                VisualElement icon = button.Q("icon");
                Label statusLabel = button.Q<Label>("skillStatus");
                if (!hasSkill)
                {
                    icon.style.unityBackgroundImageTintColor = StyleKeyword.Null;
                    statusLabel.AddToClassList("hidden");
                    button.SetEnabled(skill == null); button.tooltip = skill == null ? "눌러서 스킬 장착" : "스킬 설정을 확인하세요";
                    cooldownWater.SetProgress(0f);
                    button.RemoveFromClassList("is-active"); button.RemoveFromClassList("is-ready");
                    button.RemoveFromClassList("is-casting");
                    button.RemoveFromClassList("is-captain-down");
                    continue;
                }

                bool canUse = manager.CanUseSkill(skill.SkillType);
                bool captainDown = manager.IsBattleRunning && !state.IsActive && !manager.HasLivingCaptain(skill.SkillType);
                float readiness = state.ReadyProgress;
                icon.style.unityBackgroundImageTintColor = state.IsActive || captainDown
                    ? new StyleColor(StyleKeyword.Null)
                    : new StyleColor(state.ShowReadyBrightness ? Color.white : (Color)new Color32(144, 149, 144, 255));
                float cooldown = skill.Cooldown > 0 ? 1 - Mathf.Clamp01(state.RemainingCooldown / skill.Cooldown) : 1;
                button.SetEnabled(canUse);
                button.EnableInClassList("is-active", state.IsActive);
                button.EnableInClassList("is-ready", canUse);
                button.EnableInClassList("is-casting", state.IsCasting && !captainDown);
                button.EnableInClassList("is-captain-down", captainDown);

                (string shortStatus, string status) = state switch
                {
                    _ when captainDown => ("침몰", "함선 침몰"),
                    { IsCasting: true } => (string.Empty, "시전 중"),
                    { IsActive: true } => ($"{state.RemainingDuration:0.0}초", "사용 중"),
                    { RemainingCooldown: > 0f } => ($"{Mathf.Ceil(state.RemainingCooldown * 10f) * 0.1f:0.0}초", "재사용 대기"),
                    _ when canUse => (string.Empty, "사용 가능"),
                    _ when state.ShowReadyBrightness => (string.Empty, "사용 준비 중"),
                    _ when manager.IsBattleRunning => ("대기", "사용 대기"),
                    _ => ("전투 대기", "전투 대기")
                };
                statusLabel.text = shortStatus;
                statusLabel.EnableInClassList("hidden", string.IsNullOrEmpty(shortStatus));
                button.tooltip = $"{skill.DisplayName} · {status}";
                cooldownWater.SetProgress(captainDown || state.IsCasting ? 0f : cooldown, animateDrain: !captainDown, readiness: readiness);
            }
        }
    }
}



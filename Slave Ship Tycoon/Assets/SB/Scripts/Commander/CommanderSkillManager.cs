using System;
using System.Collections.Generic;
using SB.Core;
using SB.Core.EventBus;
using SB.Scripts.Fleet;
using SB.Scripts.Fleet.Effects;
using UnityEngine;

namespace SB.Scripts.Commander
{
    public partial class CommanderSkillManager : MonoBehaviour
    {
        [SerializeField] private CommanderSkillDatabase _skillDatabase;
        [SerializeField] private CommanderSkillLoadout _skillLoadout;
        [SerializeField] private CommanderSkillFocusPresentation focusPresentation;
        [SerializeField, Min(0f)] private float castDelaySeconds = 0.2f;
        [SerializeField, Min(0f)] private float autoCastIntervalSeconds = 0.5f;
        [SerializeField] private bool _isAutoUseEnabled;

        [SerializeField, Min(0f), Tooltip("Seconds for the captain's white flash before the skill activates.")]
        private float castFlashSeconds = 0.32f;
        [SerializeField, Min(0f), Tooltip("Camera kick distance when a commander skill cast starts.")]
        private float activationShakeDistance = 0.35f;
        [SerializeField, Min(0f), Tooltip("Camera kick duration when a commander skill cast starts.")]
        private float activationShakeSeconds = 0.12f;
        [SerializeField, Range(0f, 1f), Tooltip("Grayscale strength on other ships during the captain's cast highlight.")]
        private float otherShipGrayStrength = 1f;

        private static readonly int CastDimId = Shader.PropertyToID("_CaptainCastDim");

        private readonly Dictionary<CommanderSkillType, CommanderSkillRuntimeState> _runtimeStates =
            new Dictionary<CommanderSkillType, CommanderSkillRuntimeState>();
        private readonly Dictionary<CommanderSkillType, ICommanderSkillEffect> _skillEffects =
            new Dictionary<CommanderSkillType, ICommanderSkillEffect>();

        private CommanderSkillData[] _equippedSkills = Array.Empty<CommanderSkillData>();
        private readonly CommanderSkillData[] captainFruits = new CommanderSkillData[PlayerFleetLoadout.SlotCount];
        private readonly CommanderSkillData[] battleFruits = new CommanderSkillData[PlayerFleetLoadout.SlotCount];
        private readonly Ship[] battleCaptains = new Ship[PlayerFleetLoadout.SlotCount];
        private readonly CaptainFruitAura[] captainAuras = new CaptainFruitAura[PlayerFleetLoadout.SlotCount];
        private readonly CaptainFruitAuraArt auraArt = new();
        private readonly CaptainCastSilhouette[] castSilhouettes = new CaptainCastSilhouette[PlayerFleetLoadout.SlotCount];
        private readonly List<(Ship Ship, int Generation, SpriteRenderer Renderer)> castDimTargets = new();
        private MaterialPropertyBlock castDimProperties;
        private readonly List<CommanderSkillData> skillBarOrder = new List<CommanderSkillData>();
        private PlayerFleetManager fleetManager;
        private bool captainFruitsInitialized;
        private bool hasCaptainSnapshot;
        private CommanderSkillRuntimeState castingSkill;
        private int castingCaptainIndex = -1;
        private int castingCaptainGeneration;
        private BattleSpawnData _battleSpawnData;
        private float nextAutoCastTime;
        private bool _hasBattleSpawnData;
        private bool _isBattleRunning;

        public bool IsAutoUseEnabled => _isAutoUseEnabled;
        public bool IsBattleRunning => _isBattleRunning;
        internal FrontlineBulwark ActiveFrontlineBulwark
        {
            get
            {
                if (!_isBattleRunning) return null;
                foreach (Ship escort in _battleSpawnData.EscortShips)
                {
                    if (escort == null) continue;
                    var wall = escort.GetCompo<FleetEffectReceiver>()?.FrontlineBulwark;
                    if (wall != null && wall.IsHolding) return wall;
                }
                return null;
            }
        }
        public int EquippedSlotCount => _equippedSkills.Length;
        public IReadOnlyList<CommanderSkillData> AvailableSkills => _skillDatabase != null
            ? _skillDatabase.Skills
            : Array.Empty<CommanderSkillData>();

        private void Awake()
        {
            InitializeSkills();
        }

        private void Start() => InitializeCaptainFruits();

        private void OnEnable()
        {
            PassiveManager = this;
            Bus<DamageAppliedEvent>.OnEvent += OnPassiveCaptainDamaged;
            Bus<SeaCreatureSpawnedEvent>.OnEvent += OnFruitCandidateSpawned;
            Bus<EnemyRewardDropRequestedEvent>.OnEvent += OnFruitCarrierDefeated;
            Bus<StageBattleInitializedEvent>.OnEvent += OnStageBattleInitialized;
            Bus<BattleStartEvent>.OnEvent += OnBattleStarted;
            Bus<StageBattleEndedEvent>.OnEvent += OnStageBattleEnded;
            Bus<PlayerFleetFormationChangedEvent>.OnEvent += OnFleetFormationChanged;
            Bus<PlayerFleetFormationSwappedEvent>.OnEvent += OnFleetFormationSwapped;
        }

        private void OnDisable()
        {
            if (PassiveManager == this) PassiveManager = null;
            Bus<DamageAppliedEvent>.OnEvent -= OnPassiveCaptainDamaged;
            Bus<SeaCreatureSpawnedEvent>.OnEvent -= OnFruitCandidateSpawned;
            Bus<EnemyRewardDropRequestedEvent>.OnEvent -= OnFruitCarrierDefeated;
            Bus<StageBattleInitializedEvent>.OnEvent -= OnStageBattleInitialized;
            Bus<BattleStartEvent>.OnEvent -= OnBattleStarted;
            Bus<StageBattleEndedEvent>.OnEvent -= OnStageBattleEnded;
            Bus<PlayerFleetFormationChangedEvent>.OnEvent -= OnFleetFormationChanged;
            Bus<PlayerFleetFormationSwappedEvent>.OnEvent -= OnFleetFormationSwapped;
            _isBattleRunning = false;
            StopAllActiveSkills();
            focusPresentation?.Cancel();
            ClearFrostArmor();
            ClearBattleCaptains();
            for (int i = 0; i < captainAuras.Length; i++)
            {
                if (captainAuras[i] != null) captainAuras[i].Release();
                captainAuras[i] = null;
            }
        }

        private void OnDestroy()
        {
            if (passiveEmber != null)
            {
                Destroy(passiveEmber.texture);
                Destroy(passiveEmber);
            }
            foreach (CaptainCastSilhouette silhouette in castSilhouettes)
                silhouette?.Dispose();
            auraArt.Release();
        }

        private void LateUpdate()
        {
            TickFrostArmor();
            float grayIntensity = 0f;
            foreach (CaptainCastSilhouette silhouette in castSilhouettes)
            {
                if (silhouette == null) continue;
                silhouette.Tick();
                grayIntensity = Mathf.Max(grayIntensity, silhouette.GrayIntensity);
            }

            float dim = grayIntensity * otherShipGrayStrength;
            if (dim <= 0f)
            {
                ClearCastDimming();
                return;
            }

            if (castDimTargets.Count == 0)
            {
                AddCastDimTargets(_battleSpawnData.MainShip);
                foreach (Ship escort in _battleSpawnData.EscortShips)
                    AddCastDimTargets(escort);
                foreach (Enemy enemy in _battleSpawnData.EnemySpawnData.Enemies)
                    AddCastDimTargets(enemy);
            }

            foreach (var target in castDimTargets)
            {
                bool canDim = target.Ship != null && target.Ship.isActiveAndEnabled &&
                    target.Ship.SpawnGeneration == target.Generation && !IsFocusedCaptain(target.Ship);
                SetCastDim(target.Renderer, canDim ? dim : 0f);
            }
        }

        private bool IsFocusedCaptain(Ship ship)
        {
            foreach (CaptainCastSilhouette silhouette in castSilhouettes)
                if (silhouette != null && silhouette.FocusIntensity > 0f && silhouette.Owner == ship)
                    return true;
            return false;
        }

        private void AddCastDimTargets(Ship ship)
        {
            if (ship == null || !ship.isActiveAndEnabled || ship is SeaCreatureEnemy) return;

            Animator animator = ship.GetCompo<EntityAnimator>()?.RuntimeAnimator;
            if (animator == null) return;

            foreach (SpriteRenderer renderer in animator.GetComponentsInChildren<SpriteRenderer>(true))
                if (renderer.sharedMaterial != null && renderer.sharedMaterial.HasProperty(CastDimId))
                    castDimTargets.Add((ship, ship.SpawnGeneration, renderer));
        }

        private void SetCastDim(SpriteRenderer renderer, float amount)
        {
            if (renderer == null) return;
            castDimProperties ??= new MaterialPropertyBlock();
            renderer.GetPropertyBlock(castDimProperties);
            castDimProperties.SetFloat(CastDimId, amount);
            renderer.SetPropertyBlock(castDimProperties);
        }

        private void ClearCastDimming()
        {
            foreach (var target in castDimTargets)
                SetCastDim(target.Renderer, 0f);
            castDimTargets.Clear();
        }

        private void Update()
        {
            UpdatePassiveShields();
            TickSkillStates(Time.deltaTime);

            foreach (CommanderSkillRuntimeState state in _runtimeStates.Values)
            {
                CommanderSkillType skillType = state.SkillData.SkillType;
                state.UpdateReadiness(MeetsSkillRequirements(skillType, FindLivingCaptainIndex(skillType)), Time.deltaTime);
            }

            if (_isBattleRunning == false)
                return;

            TickAutoUse();
        }

        public bool TryUseSkill(CommanderSkillType skillType)
        {
            int captainIndex = FindLivingCaptainIndex(skillType);
            if (!CanUseSkill(skillType, captainIndex))
                return false;

            CommanderSkillRuntimeState runtimeState = _runtimeStates[skillType];
            castingSkill = runtimeState;
            castingCaptainIndex = captainIndex;
            castingCaptainGeneration = battleCaptains[captainIndex].SpawnGeneration;
            runtimeState.StartCast(Time.time + castDelaySeconds);
            CommanderSkillFocusPresentation presentation = runtimeState.SkillData.UseBlackout ? focusPresentation : null;
            presentation?.BeginCast(_battleSpawnData, runtimeState.SkillData.VisibleEnvironment,
                runtimeState.SkillData.CastSeaDesaturation);
            castSilhouettes[captainIndex] ??= new CaptainCastSilhouette();
            castSilhouettes[captainIndex].Prepare(battleCaptains[captainIndex], presentation, castFlashSeconds);
            Bus<CameraShakeRequestedEvent>.Raise(new CameraShakeRequestedEvent(
                activationShakeDistance, activationShakeSeconds, restart: true, verticalKick: true));
            RaiseSkillStateChanged(skillType);
            return true;
        }

        public bool CanUseSkill(CommanderSkillType skillType) =>
            CanUseSkill(skillType, FindLivingCaptainIndex(skillType));

        private bool CanUseSkill(CommanderSkillType skillType, int captainIndex) =>
            _runtimeStates.TryGetValue(skillType, out CommanderSkillRuntimeState state) &&
            state.IsReadyToCast && MeetsSkillRequirements(skillType, captainIndex);

        private bool MeetsSkillRequirements(CommanderSkillType skillType, int captainIndex)
        {
            if (!_isBattleRunning || captainIndex < 0)
                return false;

            if (castingSkill != null)
                return false;

            if (_runtimeStates.TryGetValue(skillType, out CommanderSkillRuntimeState runtimeState) == false ||
                _skillEffects.TryGetValue(skillType, out ICommanderSkillEffect skillEffect) == false)
            {
                return false;
            }

            return !runtimeState.IsCasting && !runtimeState.IsActive &&
                   runtimeState.RemainingCooldown <= 0f &&
                   skillEffect.CanActivate(_battleSpawnData);
        }

        public void SetAutoUseEnabled(bool isEnabled)
        {
            _isAutoUseEnabled = isEnabled;
        }

        public CommanderSkillData GetEquippedSkill(int slotIndex)
        {
            return slotIndex >= 0 && slotIndex < _equippedSkills.Length
                ? _equippedSkills[slotIndex]
                : null;
        }

        public CommanderSkillData GetCaptainFruit(int captainIndex)
        {
            InitializeCaptainFruits();
            return IsCaptainIndex(captainIndex) ? captainFruits[captainIndex] : null;
        }

        public int GetFruitCaptainIndex(CommanderSkillData fruit)
        {
            InitializeCaptainFruits();
            return fruit != null ? Array.IndexOf(captainFruits, fruit) : -1;
        }

        public bool TryAssignCaptainFruit(int captainIndex, CommanderSkillType skillType)
        {
            InitializeCaptainFruits();
            if (!IsCaptainIndex(captainIndex) ||
                fleetManager?.GetFormationAt(captainIndex) == null ||
                !OwnsFruit(skillType) || !_runtimeStates.TryGetValue(skillType, out CommanderSkillRuntimeState runtimeState))
                return false;

            CommanderSkillData fruit = runtimeState.SkillData;
            int previousCaptain = Array.IndexOf(captainFruits, fruit);
            if (previousCaptain == captainIndex)
                return false;

            if (previousCaptain >= 0)
                captainFruits[previousCaptain] = null;
            captainFruits[captainIndex] = fruit;
            RefreshPendingSkillBar();
            return true;
        }

        public bool TryRemoveCaptainFruit(int captainIndex)
        {
            InitializeCaptainFruits();
            if (!IsCaptainIndex(captainIndex) || captainFruits[captainIndex] == null)
                return false;

            captainFruits[captainIndex] = null;
            RefreshPendingSkillBar();
            return true;
        }

        public bool TryGetRuntimeState(
            CommanderSkillType skillType,
            out CommanderSkillRuntimeState runtimeState)
        {
            return _runtimeStates.TryGetValue(skillType, out runtimeState);
        }

        private void InitializeSkills()
        {
            _runtimeStates.Clear();
            _skillEffects.Clear();

            if (_skillDatabase != null)
            {
                IReadOnlyList<CommanderSkillData> skills = _skillDatabase.Skills;

                for (int i = 0; i < skills.Count; i++)
                    RegisterSkill(skills[i]);
            }

            IReadOnlyList<CommanderSkillData> loadoutSkills = _skillLoadout != null
                ? _skillLoadout.EquippedSkills
                : Array.Empty<CommanderSkillData>();
            skillBarOrder.Clear();
            foreach (CommanderSkillData skill in loadoutSkills)
                AddToSkillBarOrder(skill);
            foreach (CommanderSkillData skill in AvailableSkills)
                AddToSkillBarOrder(skill);
            _equippedSkills = new CommanderSkillData[Mathf.Max(loadoutSkills.Count, skillBarOrder.Count)];
        }

        private void AddToSkillBarOrder(CommanderSkillData skill)
        {
            if (skill != null && _runtimeStates.TryGetValue(skill.SkillType, out CommanderSkillRuntimeState state) &&
                !skillBarOrder.Contains(state.SkillData))
                skillBarOrder.Add(state.SkillData);
        }

        private void InitializeCaptainFruits()
        {
            if (captainFruitsInitialized)
                return;
            fleetManager = FindFirstObjectByType<PlayerFleetManager>(FindObjectsInactive.Include);
            if (fleetManager == null)
                return;
            captainFruitsInitialized = true;
            if (_skillLoadout == null)
                return;

            var captainOrder = new List<int>();
            for (int column = 0; column < PlayerFleetLoadout.ColumnCount; column++)
            for (int row = 0; row < PlayerFleetLoadout.RowCount; row++)
            {
                int index = PlayerFleetLoadout.GetEscortSlotIndex(column, row);
                if (index >= 0 && fleetManager.GetFormationAt(index) != null)
                    captainOrder.Add(index);
            }

            int nextCaptain = 0;
            foreach (CommanderSkillData skill in _skillLoadout.EquippedSkills)
            {
                if (nextCaptain >= captainOrder.Count) break;
                if (skill != null && _runtimeStates.TryGetValue(skill.SkillType, out CommanderSkillRuntimeState state) &&
                    Array.IndexOf(captainFruits, state.SkillData) < 0)
                    captainFruits[captainOrder[nextCaptain++]] = state.SkillData;
            }
            RefreshPendingSkillBar();
        }

        private static bool IsCaptainIndex(int index) => index >= 0 && index < PlayerFleetLoadout.SlotCount;

        private void OnFleetFormationChanged(PlayerFleetFormationChangedEvent evt)
        {
            if (evt.PreviousEscort != evt.CurrentEscort && captainFruitsInitialized)
                TryRemoveCaptainFruit(evt.SlotIndex);
        }

        private void OnFleetFormationSwapped(PlayerFleetFormationSwappedEvent evt)
        {
            if (!captainFruitsInitialized)
                return;

            int source = evt.SourceSlot;
            int destination = evt.DestinationSlot;
            (captainFruits[source], captainFruits[destination]) = (captainFruits[destination], captainFruits[source]);
            RefreshPendingSkillBar();
        }

        private void RefreshPendingSkillBar()
        {
            if (!hasCaptainSnapshot)
                RefreshSkillBar(captainFruits);
            else
                Bus<CommanderSkillLoadoutChangedEvent>.Raise(new CommanderSkillLoadoutChangedEvent());
        }

        private void RefreshSkillBar(CommanderSkillData[] fruits)
        {
            for (int i = 0; i < skillBarOrder.Count; i++)
                _equippedSkills[i] = Array.IndexOf(fruits, skillBarOrder[i]) >= 0 ? skillBarOrder[i] : null;
            Bus<CommanderSkillLoadoutChangedEvent>.Raise(new CommanderSkillLoadoutChangedEvent());
        }

        private void CaptureBattleCaptains(BattleSpawnData battle)
        {
            ClearPassiveBattle();
            InitializeCaptainFruits();
            Array.Clear(battleCaptains, 0, battleCaptains.Length);
            foreach (Ship ship in battle.EscortShips)
            {
                if (ship == null) continue;
                Vector2Int slot = ship.myShipData.SpawnSlot;
                int index = PlayerFleetLoadout.GetEscortSlotIndex(slot.x, slot.y);
                if (index >= 0)
                    battleCaptains[index] = ship;
            }
            for (int i = 0; i < battleFruits.Length; i++)
                battleFruits[i] = battleCaptains[i] != null ? captainFruits[i] : null;
            SyncCaptainAuras();
            SyncFrostArmor();
            hasCaptainSnapshot = true;
            RefreshSkillBar(battleFruits);
        }

        private void SyncCaptainAuras()
        {
            // Surviving ships can sail into the next encounter without respawning.
            for (int i = 0; i < captainAuras.Length; i++)
            {
                Ship ship = battleCaptains[i];
                CommanderSkillType type = battleFruits[i] != null ? battleFruits[i].SkillType : CommanderSkillType.None;
                CaptainFruitAura aura = captainAuras[i];
                if (aura != null && aura.IsBoundTo(ship, type)) continue;
                if (aura != null) aura.Release();
                captainAuras[i] = ship != null && !ship.IsDead && type != CommanderSkillType.None
                    ? CaptainFruitAura.Attach(ship, type, auraArt, focusPresentation, i)
                    : null;
            }
        }

        private void ClearBattleCaptains()
        {
            ClearPassiveBattle();
            if (!hasCaptainSnapshot) return;
            hasCaptainSnapshot = false;
            Array.Clear(battleCaptains, 0, battleCaptains.Length);
            Array.Clear(battleFruits, 0, battleFruits.Length);
            RefreshPendingSkillBar();
        }

        public bool HasLivingCaptain(CommanderSkillType skillType) => FindLivingCaptainIndex(skillType) >= 0;

        private int FindLivingCaptainIndex(CommanderSkillType skillType)
        {
            for (int i = 0; i < battleFruits.Length; i++)
            {
                if (battleFruits[i] == null || battleFruits[i].SkillType != skillType) continue;
                Ship captainShip = battleCaptains[i];
                return captainShip != null && captainShip.gameObject.activeInHierarchy && !captainShip.IsDead
                    ? i : -1;
            }
            return -1;
        }

        private void RegisterSkill(CommanderSkillData skillData)
        {
            if (skillData == null ||
                skillData.SkillType == CommanderSkillType.None ||
                _runtimeStates.ContainsKey(skillData.SkillType))
            {
                return;
            }

            _runtimeStates.Add(skillData.SkillType, new CommanderSkillRuntimeState(skillData));
            _skillEffects.Add(skillData.SkillType, skillData.CreateEffect());
        }

        private void TickSkillStates(float deltaTime)
        {
            foreach (CommanderSkillRuntimeState runtimeState in _runtimeStates.Values)
            {
                if (runtimeState.IsCasting)
                {
                    runtimeState.Tick(deltaTime);
                    TryFinishCast(runtimeState);
                    continue;
                }

                if (runtimeState.IsActive == false)
                {
                    runtimeState.Tick(deltaTime);
                    continue;
                }

                ICommanderSkillEffect skillEffect = _skillEffects[runtimeState.SkillData.SkillType];
                skillEffect.Tick(Mathf.Min(deltaTime, runtimeState.RemainingDuration));
                if (!runtimeState.IsActive)
                    continue;

                runtimeState.Tick(deltaTime, skillEffect.RemainingEffectDuration);
                if (runtimeState.IsActive)
                    continue;

                skillEffect.Expire();
                RaiseSkillStateChanged(runtimeState.SkillData.SkillType);
            }
        }

        private void TryFinishCast(CommanderSkillRuntimeState runtimeState)
        {
            CommanderSkillData skill = runtimeState.SkillData;
            CommanderSkillFocusPresentation presentation = skill.UseBlackout ? focusPresentation : null;
            if (Time.time < runtimeState.CastReadyTime ||
                (presentation != null && !presentation.CanRevealAfterBlackout(castDelaySeconds)) ||
                castSilhouettes[castingCaptainIndex].IsActive)
                return;

            ICommanderSkillEffect effect = _skillEffects[skill.SkillType];
            if (FindLivingCaptainIndex(skill.SkillType) != castingCaptainIndex ||
                battleCaptains[castingCaptainIndex].SpawnGeneration != castingCaptainGeneration ||
                !effect.CanActivate(_battleSpawnData))
            {
                CancelCast(runtimeState);
                return;
            }

            float duration;
            try
            {
                duration = effect.Activate(_battleSpawnData, presentation, battleCaptains[castingCaptainIndex]);
            }
            catch (Exception exception)
            {
                Debug.LogException(exception, this);
                try
                {
                    effect.Deactivate();
                }
                finally
                {
                    CancelCast(runtimeState);
                }
                return;
            }

            // An activation can end the battle synchronously and cancel its own cast.
            if (castingSkill != runtimeState)
            {
                effect.Deactivate();
                return;
            }

            presentation?.FinishCast();
            runtimeState.StartSkill(duration);
            castingSkill = null;
            castingCaptainIndex = -1;
            RaiseSkillStateChanged(skill.SkillType);
            Bus<CommanderSkillUsedEvent>.Raise(new CommanderSkillUsedEvent(skill.SkillType));
        }

        private void CancelCast(CommanderSkillRuntimeState runtimeState)
        {
            if (castingSkill != runtimeState)
                return;

            if (runtimeState.SkillData.UseBlackout)
                focusPresentation?.FinishCast();
            castSilhouettes[castingCaptainIndex]?.Clear();
            castingSkill = null;
            castingCaptainIndex = -1;
            runtimeState.StopSkill();
            runtimeState.SetRemainingCooldown(0f);
            RaiseSkillStateChanged(runtimeState.SkillData.SkillType);
        }

        private void TickAutoUse()
        {
            if (!_isAutoUseEnabled || castingSkill != null || Time.time < nextAutoCastTime)
                return;

            if (TryUseFirstAvailableSkill(CommanderSkillCategory.Support) ||
                TryUseFirstAvailableSkill(CommanderSkillCategory.Attack))
            {
                nextAutoCastTime = Time.time + autoCastIntervalSeconds;
            }
        }

        private bool TryUseFirstAvailableSkill(CommanderSkillCategory category)
        {
            for (int i = 0; i < _equippedSkills.Length; i++)
            {
                CommanderSkillData skillData = _equippedSkills[i];

                if (skillData != null &&
                    skillData.Category == category &&
                    TryUseSkill(skillData.SkillType))
                {
                    return true;
                }
            }

            return false;
        }

        private void OnStageBattleInitialized(StageBattleInitializedEvent evt)
        {
            _isBattleRunning = false;
            if (!evt.ContinuesVoyage)
            {
                StopAllActiveSkills();
                focusPresentation?.Cancel();
            }

            Ship castingCaptain = castingSkill != null ? battleCaptains[castingCaptainIndex] : null;
            _battleSpawnData = evt.BattleSpawnData;
            _hasBattleSpawnData = true;
            foreach (Enemy enemy in evt.BattleSpawnData.EnemySpawnData.Enemies)
                if (enemy is not SeaCreatureEnemy && enemy != evt.BattleSpawnData.Boss)
                    TryAssignEnemyFruit(enemy);
            CaptureBattleCaptains(evt.BattleSpawnData);
            if (castingSkill != null && (castingCaptain == null ||
                battleCaptains[castingCaptainIndex] != castingCaptain ||
                castingCaptain.SpawnGeneration != castingCaptainGeneration ||
                battleFruits[castingCaptainIndex] != castingSkill.SkillData))
                CancelCast(castingSkill);
        }

        private void OnBattleStarted(BattleStartEvent evt)
        {
            if (!hasCaptainSnapshot)
                CaptureBattleCaptains(evt.BattleSpawnData);
            _battleSpawnData = evt.BattleSpawnData;
            _hasBattleSpawnData = true;

            _isBattleRunning = true;
            frostArmor?.SetCombatActive(true);
            nextAutoCastTime = Time.time;
        }

        private void OnStageBattleEnded(StageBattleEndedEvent evt)
        {
            _isBattleRunning = false;
            StopAllActiveSkills();
            if (!evt.IsClear) ClearFrostArmor();
            ClearBattleCaptains();
        }

        private void StopAllActiveSkills()
        {
            foreach (CommanderSkillRuntimeState state in _runtimeStates.Values)
                state.UpdateReadiness(false, 0f);

            foreach (CaptainCastSilhouette silhouette in castSilhouettes)
                silhouette?.Clear();
            ClearCastDimming();
            if (_hasBattleSpawnData == false)
                return;

            foreach (CommanderSkillRuntimeState runtimeState in _runtimeStates.Values)
            {
                if (runtimeState.IsCasting)
                {
                    CancelCast(runtimeState);
                    continue;
                }

                if (runtimeState.IsActive == false)
                    continue;

                runtimeState.StopSkill();
                _skillEffects[runtimeState.SkillData.SkillType].Deactivate();
                RaiseSkillStateChanged(runtimeState.SkillData.SkillType);
            }
        }

        private static void RaiseSkillStateChanged(CommanderSkillType skillType)
        {
            Bus<CommanderSkillStateChangedEvent>.Raise(
                new CommanderSkillStateChangedEvent(skillType));
        }
    }
}

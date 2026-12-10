using System.Collections.Generic;
using SB.Core;
using SB.Core.EventBus;
using UnityEngine;

namespace SB.Scripts
{
    public enum TargetLine
    {
        Any = -1,
        Front = 0,
        Middle = 1,
        Back = 2
    }

    public enum TargetSelectionMode
    {
        FormationDistribution,
        HighestCurrentHealth,
        LowestCurrentHealth,
        RandomInRule,
        Nearest
    }

    public enum TargetTeam
    {
        Opponent,
        SameTeam
    }

    [System.Serializable]
    public struct TargetRule
    {
        public TargetLine Line;
        public ShipRole Role;
    }

    public class TargetSelector : MonoBehaviour, IEntityComponent
    {
        [SerializeField] private TargetRule[] targetRules;
        [SerializeField, Tooltip("규칙은 배열 순서대로 적용합니다. RandomInRule은 해당 규칙의 유효 후보 안에서 균등 무작위로 선택합니다.")]
        private TargetSelectionMode selectionMode;
        [SerializeField, Tooltip("적 공격 또는 같은 팀 지원 대상을 선택합니다.")]
        private TargetTeam targetTeam;
        [SerializeField, Tooltip("활성화하면 최대 체력보다 현재 체력이 낮은 함선만 선택합니다.")]
        private bool requiresDamagedTarget;
        [SerializeField, Tooltip("같은 팀의 HealingProjectileAttackCompo 함선을 회복 대상에서 제외합니다.")]
        private bool excludesHealingSupportShips;
        [SerializeField, Tooltip("규칙에 맞는 대상이 없을 때 전체 후보에서 선택합니다. 전열 전용 지원함은 끕니다.")]
        private bool allowsRuleFallback = true;
        [SerializeField, Tooltip("적 연막함은 호위함이 살아 있어도 본선을 전체 무작위 후보에 포함합니다.")]
        private bool includesMainShipWithEscorts;
        [SerializeField, Tooltip("항해 테스트에서는 조우 전 크리쳐에 선제 포격하지 않습니다.")]
        private bool requiresEngagedSeaCreatures;
        [SerializeField, Tooltip("아군 함대에서 자기 바로 앞 열만 지원 대상으로 선택합니다.")]
        private bool supportsNextAllyColumnOnly;
        [Header("Formation attack")]
        [SerializeField, Min(0), Tooltip("아군에서 적까지 닿는 편성 열 거리. 0이면 기존 공격 선택 방식으로 동작합니다.")]
        private int formationAttackRange;
        [SerializeField, Tooltip("사거리 안에서 우선 공격할 적 역할. None이면 가까운 적부터 선택합니다.")]
        private ShipRole preferredFormationTargetRole;
        [SerializeField, Min(0f), Tooltip("이 거리 안에 모인 적이 가장 많은 대상을 우선 공격합니다. 0이면 기존 조준 규칙을 사용합니다.")]
        private float enemyClusterRadius;

        public TargetTeam Team => targetTeam;
        public int FormationAttackRange => targetTeam == TargetTeam.Opponent ? formationAttackRange : 0;
        public ShipRole PreferredFormationTargetRole => preferredFormationTargetRole;

        public bool IsEnemyColumnInRange(int allyColumn, int enemyColumn)
        {
            if (allyColumn < 0 || allyColumn >= PlayerFleetLoadout.ColumnCount ||
                enemyColumn < 0 || enemyColumn >= StageEnemyLayout.ColumnCount)
                return false;

            // Adjacent front columns are one step apart.
            int distance = PlayerFleetLoadout.ColumnCount - allyColumn + enemyColumn;
            return distance <= FormationAttackRange;
        }

        public bool ShouldRefreshTargetAtFire(Ship currentTarget) => PrioritizesEnemyClusters ||
            (UsesFormationAttackRange && preferredFormationTargetRole != ShipRole.None &&
             !IsMatchRole(currentTarget, preferredFormationTargetRole));

        private bool PrioritizesEnemyClusters => targetTeam == TargetTeam.Opponent && enemyClusterRadius > 0f &&
            myship != null && myship.myShipData.ShipType != ShipType.Enemy;

        private bool UsesFormationAttackRange => FormationAttackRange > 0 &&
            myship != null && myship.myShipData.ShipType != ShipType.Enemy;
        public TargetSelectionMode SelectionMode => selectionMode;
        public bool RequiresEngagedSeaCreatures => requiresEngagedSeaCreatures;
        public void SetSelectionMode(TargetSelectionMode mode) => selectionMode = mode;
        public void SetRequiresEngagedSeaCreatures(bool required) => requiresEngagedSeaCreatures = required;
        public IReadOnlyList<TargetRule> TargetRules => targetRules;

        public int GetForwardAllySupportColumn(int sourceColumn)
        {
            if (sourceColumn < 0 || sourceColumn >= PlayerFleetLoadout.ColumnCount - 1) return -1;
            return sourceColumn + 1;
        }

        private bool IsAllySupportColumn(int sourceColumn, int targetColumn)
        {
            if (!supportsNextAllyColumnOnly) return true;
            int forwardColumn = GetForwardAllySupportColumn(sourceColumn);
            return forwardColumn >= 0 && targetColumn == forwardColumn;
        }

        public bool CanSupportFormationSlot(Ship candidatePrefab, Vector2Int sourceSlot, Vector2Int slot, bool isMainShip = false)
        {
            if (targetTeam != TargetTeam.SameTeam || (!isMainShip && candidatePrefab == null) ||
                !IsAllySupportColumn(sourceSlot.x, slot.x)) return false;
            if (excludesHealingSupportShips && candidatePrefab != null &&
                candidatePrefab.GetComponentInChildren<SB.Scripts.AttackCompo.HealingProjectileAttackCompo>(true) != null) return false;
            if (targetRules == null || targetRules.Length == 0 || allowsRuleFallback) return true;
            TargetLine line = isMainShip || slot.x == 0 ? TargetLine.Back :
                slot.x == PlayerFleetLoadout.ColumnCount - 1 ? TargetLine.Front : TargetLine.Middle;
            ShipRole role = candidatePrefab != null ? candidatePrefab.Role : ShipRole.None;
            foreach (TargetRule rule in targetRules)
                if ((rule.Line == TargetLine.Any || rule.Line == line) &&
                    (rule.Role == ShipRole.None || (role & rule.Role) != 0)) return true;
            return false;
        }
        private Ship myship;
        private BattleSpawnData currentStageBattleSpawnData;
        internal IReadOnlyList<Enemy> BattleOpponents => currentStageBattleSpawnData.EnemySpawnData.Enemies;


        private void OnEnable()
        {
            Bus<BattleStartEvent>.OnEvent += GetCurrentStageSpawnData;
        }

        private void OnDisable()
        {
            Bus<BattleStartEvent>.OnEvent -= GetCurrentStageSpawnData;
        }

        public void Initialize(Entity entity)
        {
            myship = entity as Ship;
        }

        private void GetCurrentStageSpawnData(BattleStartEvent evt)
        {
            SetBattleSpawnData(evt.BattleSpawnData);
        }

        public void SetBattleSpawnData(BattleSpawnData battleSpawnData)
        {
            currentStageBattleSpawnData = battleSpawnData;
        }

        public Ship GetTarget() => GetTarget(null);

        public Ship GetTarget(System.Predicate<Ship> candidateFilter) => GetTarget(candidateFilter, null);

        public Ship GetTarget(System.Predicate<Ship> candidateFilter, Ship retainedTarget)
        {
            if (myship == null)
            {
                Debug.LogError($"{nameof(TargetSelector)} needs a {nameof(Ship)} entity.", this);
                return null;
            }

            List<Ship> targetList = GetTargetList();

            if (candidateFilter != null)
                for (int i = targetList.Count - 1; i >= 0; i--)
                    if (!candidateFilter(targetList[i])) targetList.RemoveAt(i);

            if (targetList.Count == 0)
                return null;

            if (PrioritizesEnemyClusters)
                return SelectEnemyClusterTarget(targetList);

            return UsesFormationAttackRange
                ? SelectFormationAttackTarget(targetList, retainedTarget)
                : SelectTargetByRules(targetList);
        }

        internal Ship GetHealingTarget(float criticalHealthRatio, float splitHealingHealthRatio)
        {
            if (myship == null || targetTeam != TargetTeam.SameTeam) return null;

            Ship bestTarget = null;
            int bestPriority = int.MaxValue;
            float lowestRatio = 1f;
            foreach (Ship candidate in GetTargetList())
            {
                EntityHealth health = candidate.GetCompo<EntityHealth>();
                if (health == null || !health.IsAlive || health.CurrentHealth >= health.MaxHealth)
                    continue;

                int priority = GetTargetRulePriority(candidate);
                if (priority < 0) continue;

                float healthRatio = health.NormalizedHealth;
                if (healthRatio >= splitHealingHealthRatio &&
                    Projectiles.HealingProjectile.HasIncomingHealingFromOtherShip(candidate, myship))
                    continue;

                if (healthRatio <= criticalHealthRatio) priority = -1;
                if (priority > bestPriority || (priority == bestPriority && healthRatio >= lowestRatio))
                    continue;

                bestTarget = candidate;
                bestPriority = priority;
                lowestRatio = healthRatio;
            }
            return bestTarget;
        }

        private int GetTargetRulePriority(Ship candidate)
        {
            if (targetRules == null || targetRules.Length == 0) return 0;

            for (int i = 0; i < targetRules.Length; i++)
                if (IsMatchRule(candidate, targetRules[i])) return i;

            return allowsRuleFallback ? targetRules.Length : -1;
        }

        private Ship SelectEnemyClusterTarget(List<Ship> candidates)
        {
            float radiusSquared = enemyClusterRadius * enemyClusterRadius;
            var neighbors = new List<Enemy>();
            foreach (Enemy enemy in BattleOpponents)
                if (IsValidTarget(enemy, false)) neighbors.Add(enemy);

            Ship bestTarget = null;
            int bestCount = -1;
            float nearestDistance = float.PositiveInfinity;
            Vector2 shooterPosition = myship.transform.position;
            foreach (Ship candidate in candidates)
            {
                Vector2 center = candidate.transform.position;
                int count = 0;
                foreach (Enemy enemy in neighbors)
                    if (enemy != candidate && ((Vector2)enemy.transform.position - center).sqrMagnitude <= radiusSquared)
                        count++;

                float distance = (center - shooterPosition).sqrMagnitude;
                if (count < bestCount || (count == bestCount && distance >= nearestDistance)) continue;

                bestTarget = candidate;
                bestCount = count;
                nearestDistance = distance;
            }
            return bestTarget;
        }

        private List<Ship> GetTargetList()
        {
            List<Ship> targetList = new List<Ship>();

            if (targetTeam == TargetTeam.SameTeam)
            {
                if (myship.myShipData.ShipType == ShipType.Enemy)
                {
                    foreach (Enemy ally in currentStageBattleSpawnData.EnemySpawnData.Enemies)
                        if (IsValidTarget(ally)) targetList.Add(ally);
                }
                else
                {
                    foreach (Ship ally in currentStageBattleSpawnData.EscortShips)
                        if (IsValidTarget(ally)) targetList.Add(ally);
                    if (IsValidTarget(currentStageBattleSpawnData.MainShip))
                        targetList.Add(currentStageBattleSpawnData.MainShip);
                }

                return targetList;
            }

            if (myship.myShipData.ShipType == ShipType.EscortShip ||
                myship.myShipData.ShipType == ShipType.MainShip)
            {
                IReadOnlyList<Enemy> enemies = currentStageBattleSpawnData.EnemySpawnData.Enemies;

                for (int i = 0; i < enemies.Count; i++)
                {
                    if (IsValidTarget(enemies[i]))
                        targetList.Add(enemies[i]);
                }

                return targetList;
            }

            if (myship.myShipData.ShipType == ShipType.Enemy)
            {
                IReadOnlyList<Ship> escortShips = currentStageBattleSpawnData.EscortShips;

                for (int i = 0; i < escortShips.Count; i++)
                {
                    if (IsValidTarget(escortShips[i]))
                        targetList.Add(escortShips[i]);
                }

                if ((targetList.Count == 0 || includesMainShipWithEscorts) &&
                    currentStageBattleSpawnData.MainShip != null &&
                    currentStageBattleSpawnData.MainShip.isActiveAndEnabled &&
                    currentStageBattleSpawnData.MainShip.IsDead == false &&
                    IsValidTarget(currentStageBattleSpawnData.MainShip))
                {
                    targetList.Add(currentStageBattleSpawnData.MainShip);
                }

                return targetList;
            }

            return targetList;
        }

        public bool IsValidTarget(Ship target) => IsValidTarget(target, true);

        internal bool IsValidProjectileContact(Ship target) => IsValidTarget(target, false);

        internal bool IsValidExtendedAllySupportTarget(Ship target)
        {
            if (targetTeam != TargetTeam.SameTeam || myship == null || target == null) return false;
            int nextColumn = GetForwardAllySupportColumn(myship.myShipData.SpawnSlot.x);
            int extendedColumn = nextColumn + 1;
            return nextColumn >= 0 && extendedColumn < PlayerFleetLoadout.ColumnCount &&
                target.myShipData.SpawnSlot.x == extendedColumn && IsValidTarget(target, true, extendedSupport: true);
        }

        private bool IsValidTarget(Ship target, bool checkFormationRange, bool extendedSupport = false)
        {
            if (myship == null || target == null || !target.isActiveAndEnabled || target.IsDead)
                return false;
            if (target is SeaCreatureEnemy creature &&
                ((targetTeam == TargetTeam.Opponent && creature.IsInterceptionOnly) ||
                 (requiresEngagedSeaCreatures && !creature.IsEngaged)))
                return false;

            bool isOwnerEnemy = myship is Enemy || myship.myShipData.ShipType == ShipType.Enemy;
            bool isTargetEnemy = target is Enemy || target.myShipData.ShipType == ShipType.Enemy;
            bool isSameTeam = isOwnerEnemy == isTargetEnemy;
            if ((targetTeam == TargetTeam.SameTeam) != isSameTeam)
                return false;
            if (targetTeam == TargetTeam.Opponent &&
                (!myship.CanEngageOpponents || !target.CanEngageOpponents ||
                 target is Enemy { IsProtectedByUndertow: true }))
                return false;
            if (checkFormationRange && UsesFormationAttackRange && target is not SeaCreatureEnemy)
            {
                int allyColumn = myship.myShipData.SpawnSlot.x;
                int enemyColumn = target.myShipData.SpawnSlot.x;
                if (allyColumn >= 0 && enemyColumn >= 0 && !IsEnemyColumnInRange(allyColumn, enemyColumn))
                    return false;
            }
            if (targetTeam == TargetTeam.SameTeam &&
                (target == myship || (!extendedSupport &&
                    !IsAllySupportColumn(myship.myShipData.SpawnSlot.x, target.myShipData.SpawnSlot.x))))
                return false;
            if (targetTeam == TargetTeam.SameTeam && excludesHealingSupportShips &&
                target.GetCompo<SB.Scripts.AttackCompo.HealingProjectileAttackCompo>() != null)
                return false;
            if (targetTeam == TargetTeam.Opponent && target.IsDirectTargetProtected &&
                !myship.CanTargetProtectedShips)
                return false;

            if (!requiresDamagedTarget)
                return true;

            EntityHealth health = target.GetCompo<EntityHealth>();
            return health != null && health.IsAlive && health.CurrentHealth < health.MaxHealth;
        }

        private Ship SelectFormationAttackTarget(List<Ship> candidates, Ship retainedTarget)
        {
            bool keepTarget = retainedTarget != null && candidates.Contains(retainedTarget);
            if (preferredFormationTargetRole == ShipRole.None)
                return keepTarget ? retainedTarget : SelectNearestTarget(candidates, useFormationColumns: true);

            if (keepTarget && IsMatchRole(retainedTarget, preferredFormationTargetRole))
                return retainedTarget;

            Ship preferred = SelectNearestTarget(candidates, preferredFormationTargetRole, useFormationColumns: true);
            if (preferred != null) return preferred;
            return keepTarget ? retainedTarget : SelectNearestTarget(candidates, useFormationColumns: true);
        }

        private Ship SelectTargetByRules(List<Ship> targetList)
        {
            if (selectionMode == TargetSelectionMode.Nearest)
                return SelectNearestTarget(targetList);

            if (targetRules == null || targetRules.Length == 0)
                return SelectDistributedTarget(targetList);

            for (int i = 0; i < targetRules.Length; i++)
            {
                Ship target = SelectDistributedTargetByRule(targetList, targetRules[i]);

                if (target != null)
                    return target;
            }

            return allowsRuleFallback ? SelectDistributedTarget(targetList) : null;
        }

        private Ship SelectDistributedTargetByRule(List<Ship> targetList, TargetRule rule)
        {
            List<Ship> matchingTargets = new List<Ship>();

            for (int i = 0; i < targetList.Count; i++)
            {
                Ship target = targetList[i];

                if (IsMatchRule(target, rule))
                    matchingTargets.Add(target);
            }

            return SelectDistributedTarget(matchingTargets);
        }

        private Ship SelectDistributedTarget(List<Ship> targetList)
        {
            if (targetList == null || targetList.Count == 0)
                return null;

            if (selectionMode == TargetSelectionMode.RandomInRule)
                return targetList[Random.Range(0, targetList.Count)];

            if (selectionMode == TargetSelectionMode.HighestCurrentHealth)
                return SelectHighestCurrentHealth(targetList);
            if (selectionMode == TargetSelectionMode.LowestCurrentHealth)
                return SelectLowestCurrentHealth(targetList);

            int selectionIndex = GetFormationSelectionIndex() % targetList.Count;
            return targetList[selectionIndex];
        }

        private Ship SelectHighestCurrentHealth(List<Ship> targetList)
        {
            Ship selectedTarget = null;
            float highestHealth = float.NegativeInfinity;
            float nearestDistanceSquared = float.PositiveInfinity;

            foreach (Ship candidate in targetList)
            {
                EntityHealth health = candidate.GetCompo<EntityHealth>();
                float currentHealth = health != null ? health.CurrentHealth : 0f;
                float distanceSquared = (candidate.transform.position - myship.transform.position).sqrMagnitude;
                if (selectedTarget == null || currentHealth > highestHealth ||
                    (currentHealth == highestHealth && distanceSquared < nearestDistanceSquared))
                {
                    selectedTarget = candidate;
                    highestHealth = currentHealth;
                    nearestDistanceSquared = distanceSquared;
                }
            }

            return selectedTarget;
        }

        private Ship SelectNearestTarget(List<Ship> targetList, ShipRole preferredRole = ShipRole.None,
            bool useFormationColumns = false)
        {
            Ship selected = null;
            int nearestColumn = int.MaxValue;
            float nearestDistanceSquared = float.PositiveInfinity;
            foreach (Ship candidate in targetList)
            {
                if (!IsMatchRole(candidate, preferredRole)) continue;
                int column = useFormationColumns && candidate is not SeaCreatureEnemy && candidate.myShipData.SpawnSlot.x >= 0
                    ? candidate.myShipData.SpawnSlot.x : int.MaxValue;
                float distanceSquared = (candidate.transform.position - myship.transform.position).sqrMagnitude;
                if (column > nearestColumn || (column == nearestColumn && distanceSquared >= nearestDistanceSquared))
                    continue;
                nearestColumn = column;
                nearestDistanceSquared = distanceSquared;
                selected = candidate;
            }
            return selected;
        }

        private Ship SelectLowestCurrentHealth(List<Ship> targetList)
        {
            Ship selectedTarget = null;
            float lowestHealth = float.PositiveInfinity;
            float nearestDistanceSquared = float.PositiveInfinity;

            foreach (Ship candidate in targetList)
            {
                EntityHealth health = candidate.GetCompo<EntityHealth>();
                if (health == null) continue;
                float currentHealth = health.CurrentHealth;
                float distanceSquared = (candidate.transform.position - myship.transform.position).sqrMagnitude;
                if (selectedTarget == null || currentHealth < lowestHealth ||
                    (currentHealth == lowestHealth && distanceSquared < nearestDistanceSquared))
                {
                    selectedTarget = candidate;
                    lowestHealth = currentHealth;
                    nearestDistanceSquared = distanceSquared;
                }
            }

            return selectedTarget;
        }

        private int GetFormationSelectionIndex()
        {
            Vector2Int spawnSlot = myship.myShipData.SpawnSlot;

            if (spawnSlot.x < 0 || spawnSlot.y < 0)
                return 0;

            int columnCount = myship.myShipData.ShipType == ShipType.Enemy
                ? StageEnemyLayout.ColumnCount
                : PlayerFleetLoadout.ColumnCount;

            return spawnSlot.y * columnCount + spawnSlot.x;
        }

        private bool IsMatchRule(Ship target, TargetRule rule)
        {
            if (target == null || target.isActiveAndEnabled == false || target.IsDead)
                return false;

            return IsMatchLine(target, rule.Line) && IsMatchRole(target, rule.Role);
        }

        private bool IsMatchLine(Ship target, TargetLine line)
        {
            if (line == TargetLine.Any)
                return true;

            // The player main ship has no escort slot and is the last support line.
            if (targetTeam == TargetTeam.SameTeam && target.myShipData.ShipType == ShipType.MainShip)
                return line == TargetLine.Back;

            if (target.myShipData.ShipType == ShipType.Enemy)
            {
                return line switch
                {
                    TargetLine.Front => target.myShipData.SpawnSlot.x == 0,
                    TargetLine.Middle => target.myShipData.SpawnSlot.x == 1,
                    TargetLine.Back => target.myShipData.SpawnSlot.x == 2,
                    _ => false
                };
            }

            return line switch
            {
                TargetLine.Front => target.myShipData.SpawnSlot.x == PlayerFleetLoadout.ColumnCount - 1,
                TargetLine.Middle => target.myShipData.SpawnSlot.x == 1,
                TargetLine.Back => target.myShipData.SpawnSlot.x == 0,
                _ => false
            };
        }

        private bool IsMatchRole(Ship target, ShipRole role)
        {
            return role == ShipRole.None || (target != null && (target.myShipData.Role & role) != 0);
        }
    }
}




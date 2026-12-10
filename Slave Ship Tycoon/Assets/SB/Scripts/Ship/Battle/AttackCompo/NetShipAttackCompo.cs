using System.Collections.Generic;
using SB.Core;
using SB.Scripts.Projectiles;
using UnityEngine;

namespace SB.Scripts.AttackCompo
{
    public sealed class NetShipAttackCompo : ArcProjectileAttackCompo
    {
        [SerializeField] private Transform netAttachment;
        [SerializeField] private NetVolley volleyPrefab;
        [SerializeField, Min(0.1f)] private float netRange = 5f;
        [SerializeField] private Vector2 netSize = new Vector2(1.428f, 1.632f);
        [SerializeField, Min(0.01f)] private float rootSeconds = 1.25f;
        [SerializeField, Min(0f)] private float damagePerShip = 0.85f;
        [SerializeField, Min(.36f)] private float pairedWindUpSeconds = 2f;

        private NetShipAttackCompo partner;
        private int partnerGeneration;
        private bool leadsPair;
        private bool pairedAnimation;
        private bool releaseEventReceived;
        private NetVolley preparingVolley;
        private NetVolley preparingSingle;
        private float singlePrepareTimeout;
        // NetShip_Attack starts the shot at .36 seconds in the shared Attack state.
        private const float ReleaseClipTime = .36f;
        private const float AimRefreshSeconds = .1f;
        private const float ReleaseNormalizedTime = ReleaseClipTime / .75333333f;
        private static readonly int AttackState = UnityEngine.Animator.StringToHash("Attack");
        private float pairedAttackSpeed;
        private Camera battleCamera;
        private ParallaxLayerManager sea;
        private float WaterTop => sea != null ? sea.SeaTopY : float.PositiveInfinity;
        private float prepareTimeout;
        private float nextAimSearch;
        private Vector2 aim;
        private bool aimLocked;
        private float lockedWaterTop;
        private readonly List<Vector2> aimTargets = new();

        private bool HasPair => partner != null && partner.isActiveAndEnabled &&
                                partner.IsBattleRunning && !partner.OwnerShip.IsDead &&
                                partner.OwnerShip.SpawnGeneration == partnerGeneration;
        private bool ReadyForVolley => base.CanAttack && !pairedAnimation &&
                                       OwnerShip.CombatMotionSpeed > 0f && OwnerShip.CanEngageOpponents;

        public override bool TicksCooldownWithoutTarget => true;
        public override bool FinishesAnimationWithoutTarget => pairedAnimation;
        protected override bool ShouldRefreshTargetAtFire => !pairedAnimation;

        public override bool CanAttack
        {
            get
            {
                if (!HasPair) return !pairedAnimation && base.CanAttack;
                if (!leadsPair || !ReadyForVolley || !partner.ReadyForVolley ||
                    Time.time < nextAimSearch || PoolingManager.Instance == null)
                    return false;

                nextAimSearch = Time.time + AimRefreshSeconds;
                return TryFindAim(out aim);
            }
        }

        protected override void OnBattleStarted(BattleSpawnData battle)
        {
            battleCamera = Camera.main;
            sea = FindFirstObjectByType<ParallaxLayerManager>();
            Vector2Int slot = OwnerShip.myShipData.SpawnSlot;
            int lastRow = PlayerFleetLoadout.RowCount - 1;
            if (netAttachment == null || volleyPrefab == null || slot.x < 0 ||
                (slot.y != 0 && slot.y != lastRow))
                return;

            foreach (Ship ally in battle.EscortShips)
            {
                if (ally == null || ally == OwnerShip ||
                    ally.myShipData.SpawnSlot != new Vector2Int(slot.x, lastRow - slot.y))
                    continue;
                var candidate = ally.GetCompo<NetShipAttackCompo>();
                if (candidate == null || candidate.volleyPrefab != volleyPrefab || candidate.netAttachment == null)
                    continue;
                partner = candidate;
                partnerGeneration = ally.SpawnGeneration;
                leadsPair = slot.y == 0;
                break;
            }
        }

        public override bool EnsureTarget() =>
            pairedAnimation || (HasPair && IsBattleRunning) || base.EnsureTarget();

        protected override void OnAttackEnter()
        {
            if (pairedAnimation) return;
            if (!HasPair)
            {
                ClearSinglePreparation();
                if (netAttachment != null && volleyPrefab != null && PoolingManager.Instance != null)
                {
                    preparingSingle = PoolingManager.Instance.Get(volleyPrefab, netAttachment.position, Quaternion.identity);
                    singlePrepareTimeout = Time.time + ReleaseClipTime / Mathf.Max(.05f, FinalAttackSpeed) + .5f;
                }
                return;
            }

            if (!leadsPair) return;

            preparingVolley = PoolingManager.Instance.Get(volleyPrefab, netAttachment.position, Quaternion.identity);
            if (preparingVolley == null)
            {
                ResetCooldown();
                return;
            }

            aimLocked = false;
            pairedAnimation = partner.pairedAnimation = true;
            releaseEventReceived = partner.releaseEventReceived = false;
            float pairSpeed = Mathf.Min(FinalAttackSpeed, partner.FinalAttackSpeed);
            float speed = Mathf.Max(.05f, ReleaseClipTime / pairedWindUpSeconds * pairSpeed);
            pairedAttackSpeed = partner.pairedAttackSpeed = speed;
            prepareTimeout = Time.time + ReleaseClipTime / speed + .9f;
            SetAttackAnimationSpeed(speed);
            partner.OwnerShip.ChangeState(ShipStateType.Attack);
            partner.SetAttackAnimationSpeed(speed);
            preparingVolley.ShowConnection(netAttachment.position, partner.netAttachment.position, 0f,
                null, netSize, WaterTop, LauncherTips(), partner.LauncherTips());
        }

        private (Vector3 Left, Vector3 Right) LauncherTips()
        {
            // Local positions of the fork tips in the loaded NetShip sprite.
            Transform visual = netAttachment.parent;
            return (visual.TransformPoint(new Vector3(.153f, .171f)),
                visual.TransformPoint(new Vector3(.539f, .134f)));
        }

        private void LateUpdate()
        {
            if (preparingSingle != null)
            {
                if (!IsBattleRunning || OwnerShip.IsDead || HasPair || !OwnerShip.CanEngageOpponents ||
                    OwnerShip.CombatMotionSpeed <= 0f || Time.time >= singlePrepareTimeout)
                    ClearSinglePreparation();
                else if (HasAliveTarget && CurrentTarget is Enemy target)
                    preparingSingle.ShowSingleCharge(netAttachment.position, target, GetWindUpProgress(), LauncherTips());
                else
                    ClearSinglePreparation();
            }

            if (preparingVolley == null) return;
            if (!IsBattleRunning || OwnerShip.IsDead || !HasPair ||
                !partner.pairedAnimation || OwnerShip.CombatMotionSpeed <= 0f ||
                partner.OwnerShip.CombatMotionSpeed <= 0f || Time.time >= prepareTimeout ||
                !OwnerShip.CanEngageOpponents || !partner.OwnerShip.CanEngageOpponents)
            {
                CancelPreparation();
                return;
            }
            float progress = Mathf.Min(GetWindUpProgress(), partner.GetWindUpProgress());
            if (!aimLocked)
            {
                if (progress >= NetVolley.PreviewStartProgress && TryFindAim(out aim))
                {
                    aimLocked = true;
                    lockedWaterTop = WaterTop;
                }
                else if (progress < NetVolley.PreviewStartProgress && Time.time >= nextAimSearch)
                {
                    nextAimSearch = Time.time + AimRefreshSeconds;
                    TryFindAim(out aim);
                }
            }

            preparingVolley.ShowConnection(netAttachment.position, partner.netAttachment.position, progress,
                aimLocked ? aim : null, netSize, aimLocked ? lockedWaterTop : WaterTop, LauncherTips(), partner.LauncherTips());
        }

        private float GetWindUpProgress()
        {
            var animator = Animator?.RuntimeAnimator;
            if (animator == null) return 0f;
            AnimatorStateInfo state = animator.GetCurrentAnimatorStateInfo(0);
            return state.shortNameHash == AttackState ? Mathf.Clamp01(state.normalizedTime / ReleaseNormalizedTime) : 0f;
        }

        public override void ApplyAttackAnimationSpeed()
        {
            if (pairedAnimation)
                SetAttackAnimationSpeed(pairedAttackSpeed);
            else
                base.ApplyAttackAnimationSpeed();
        }

        protected override void Fire()
        {
            if (!pairedAnimation)
            {
                if (!HasPair) FireSingleNet();
                return;
            }

            releaseEventReceived = true;
            NetShipAttackCompo leader = leadsPair ? this : partner;
            if (leader != null) leader.TryReleaseVolley();
        }

        private void FireSingleNet()
        {
            if (netAttachment == null || volleyPrefab == null || PoolingManager.Instance == null ||
                !HasAliveTarget || !HasClearFireLane() || CurrentTarget is not Enemy target ||
                !NetVolley.CanHit(TargetSelector, target))
                return;

            Vector3 origin = netAttachment.position;
            NetVolley volley = preparingSingle;
            preparingSingle = null;
            if (volley == null || !volley.gameObject.activeSelf)
                volley = PoolingManager.Instance.Get(volleyPrefab, origin, Quaternion.identity);
            if (volley == null) return;

            volley.LaunchSingle(origin, target, rootSeconds, FinalAttackDamage,
                CombatStatCompo.ProjectileSpeedMultiplier, OwnerShip, TargetSelector, ImpactType);
            NotifyShotFired();
        }

        private void TryReleaseVolley()
        {
            if (preparingVolley == null || !HasPair || !releaseEventReceived || !partner.releaseEventReceived ||
                OwnerShip.IsDead || OwnerShip.CombatMotionSpeed <= 0f || partner.OwnerShip.CombatMotionSpeed <= 0f ||
                !OwnerShip.CanEngageOpponents || !partner.OwnerShip.CanEngageOpponents)
                return;

            if (!aimLocked && !TryFindAim(out aim))
            {
                CancelPreparation();
                return;
            }
            Vector3 startA = netAttachment.position;
            Vector3 startB = partner.netAttachment.position;
            Vector3 destination = new Vector3(aim.x, aim.y, (startA.z + startB.z) * 0.5f);
            var volley = preparingVolley;
            preparingVolley = null;
            pairedAttackSpeed = partner.pairedAttackSpeed = Mathf.Min(FinalAttackSpeed, partner.FinalAttackSpeed);
            ApplyAttackAnimationSpeed();
            partner.ApplyAttackAnimationSpeed();
            volley.Launch(startA, startB, destination, netSize, rootSeconds,
                (FinalAttackDamage + partner.FinalAttackDamage) * damagePerShip,
                Mathf.Min(CombatStatCompo.ProjectileSpeedMultiplier, partner.CombatStatCompo.ProjectileSpeedMultiplier),
                OwnerShip, TargetSelector, ImpactType, aimLocked ? lockedWaterTop : WaterTop);
            NotifyShotFired();
            partner.NotifyShotFired();
        }

        protected override void OnAttackExit()
        {
            ClearSinglePreparation();
            if (preparingVolley != null) CancelPreparation();
            pairedAnimation = releaseEventReceived = false;
            base.OnAttackExit();
        }

        public override void ResetAttackState()
        {
            ClearSinglePreparation();
            CancelPreparation();
            partner = null;
            leadsPair = pairedAnimation = releaseEventReceived = false;
            nextAimSearch = 0f;
            aimLocked = false;
            battleCamera = null;
            sea = null;
            base.ResetAttackState();
        }

        protected override void OnDisable()
        {
            ClearSinglePreparation();
            CancelPreparation();
            base.OnDisable();
        }

        private void ClearSinglePreparation()
        {
            var volley = preparingSingle;
            preparingSingle = null;
            if (volley != null) volley.Release();
        }

        private void CancelPreparation()
        {
            if (preparingVolley == null) return;
            var volley = preparingVolley;
            preparingVolley = null;
            volley.Release();
            StopPairedAnimation();
            if (partner != null && partner.pairedAnimation)
                partner.StopPairedAnimation();
        }

        private void StopPairedAnimation()
        {
            pairedAnimation = releaseEventReceived = false;
            if (OwnerShip == null || OwnerShip.IsDead || !OwnerShip.isActiveAndEnabled) return;
            ResetCooldown();
            OwnerShip.ChangeState(ShipStateType.Idle);
        }

        private bool TryFindAim(out Vector2 center)
        {
            center = default;
            Vector2 halfSize = netSize * 0.5f;
            float minX = Mathf.Max(netAttachment.position.x, partner.netAttachment.position.x) + halfSize.x;
            float maxX = OwnerShip.transform.position.x + netRange;
            if (minX > maxX) return false;

            aimTargets.Clear();
            float waterTop = WaterTop;
            bool useViewport = battleCamera != null &&
                IsInBattleView(battleCamera.WorldToViewportPoint(OwnerShip.transform.position));
            foreach (Enemy enemy in TargetSelector.BattleOpponents)
            {
                if (!NetVolley.CanHit(TargetSelector, enemy)) continue;
                Vector2 point = NetVolley.GetSurfacePoint(enemy);
                if (point.y > waterTop) continue;
                // Limit the far edge so the hull's column really decides where the net can reach.
                if (point.x < minX - halfSize.x || point.x > maxX) continue;
                if (useViewport && !IsInBattleView(battleCamera.WorldToViewportPoint(point))) continue;
                aimTargets.Add(point);
            }
            return FindDensestCenter(aimTargets, halfSize, minX, maxX - halfSize.x, out center);
        }

        private static bool IsInBattleView(Vector3 viewport) =>
            viewport.z > 0f && viewport.x >= 0.02f && viewport.x <= 0.98f &&
            viewport.y >= 0.07f && viewport.y <= 0.98f;

        internal static bool FindDensestCenter(IReadOnlyList<Vector2> targets, Vector2 halfSize,
            float minX, float maxX, out Vector2 center)
        {
            center = default;
            if (maxX < minX || targets.Count == 0) return false;

            int bestCount = 0;
            float bestDistance = float.PositiveInfinity;

            // A valid aim centre lies inside a unit disc around each target after scaling by the net radii.
            // Check disc centres, pair intersections and intersections with the horizontal aim limits.
            for (int i = 0; i < targets.Count; i++)
            {
                Vector2 target = targets[i];
                ConsiderAim(target, targets, halfSize, minX, maxX, ref center, ref bestCount, ref bestDistance);
                ConsiderRangeEdge(minX, target, targets, halfSize, minX, maxX, ref center, ref bestCount, ref bestDistance);
                ConsiderRangeEdge(maxX, target, targets, halfSize, minX, maxX, ref center, ref bestCount, ref bestDistance);
                for (int j = i + 1; j < targets.Count; j++)
                {
                    Vector2 delta = (targets[j] - target) / halfSize;
                    float distanceSq = delta.sqrMagnitude;
                    if (distanceSq <= .00001f || distanceSq > 4f) continue;

                    Vector2 midpoint = (target + targets[j]) * .5f;
                    Vector2 normal = new Vector2(-delta.y, delta.x);
                    Vector2 offset = Vector2.Scale(normal * Mathf.Sqrt(1f / distanceSq - .25f), halfSize);
                    ConsiderAim(midpoint, targets, halfSize, minX, maxX, ref center, ref bestCount, ref bestDistance);
                    ConsiderAim(midpoint + offset, targets, halfSize, minX, maxX, ref center, ref bestCount, ref bestDistance);
                    ConsiderAim(midpoint - offset, targets, halfSize, minX, maxX, ref center, ref bestCount, ref bestDistance);
                }
            }

            if (bestCount == 0) return false;

            Vector2 sum = Vector2.zero;
            foreach (Vector2 target in targets)
                if (NetVolley.Contains(center, halfSize, target)) sum += target;
            ConsiderAim(sum / bestCount, targets, halfSize, minX, maxX, ref center, ref bestCount, ref bestDistance);
            return true;
        }

        private static void ConsiderRangeEdge(float edge, Vector2 target, IReadOnlyList<Vector2> targets, Vector2 halfSize,
            float minX, float maxX, ref Vector2 center, ref int bestCount, ref float bestDistance)
        {
            float dx = (edge - target.x) / halfSize.x;
            if (Mathf.Abs(dx) > 1f) return;

            float dy = halfSize.y * Mathf.Sqrt(1f - dx * dx);
            ConsiderAim(new Vector2(edge, target.y - dy), targets, halfSize, minX, maxX, ref center, ref bestCount, ref bestDistance);
            ConsiderAim(new Vector2(edge, target.y + dy), targets, halfSize, minX, maxX, ref center, ref bestCount, ref bestDistance);
        }

        private static void ConsiderAim(Vector2 candidate, IReadOnlyList<Vector2> targets, Vector2 halfSize,
            float minX, float maxX, ref Vector2 center, ref int bestCount, ref float bestDistance)
        {
            candidate.x = Mathf.Clamp(candidate.x, minX, maxX);
            int count = 0;
            float distance = 0f;
            foreach (Vector2 target in targets)
            {
                if (!NetVolley.Contains(candidate, halfSize, target)) continue;
                count++;
                distance += ((target - candidate) / halfSize).sqrMagnitude;
            }
            if (count == 0 || count < bestCount || (count == bestCount && distance >= bestDistance)) return;

            center = candidate;
            bestCount = count;
            bestDistance = distance;
        }
    }
}

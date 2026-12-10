using System.Collections.Generic;
using SB.Scripts.Projectiles;
using UnityEngine;

namespace SB.Scripts.AttackCompo
{
    public sealed class InterceptorAttackCompo : Base_ShipAttackCompo
    {
        [Header("Interception")]
        [SerializeField] private InterceptorProjectile projectilePrefab;
        [SerializeField] private Transform firePoint;
        [SerializeField, Min(.1f)] private float projectileSpeed = 12f;
        [SerializeField, Min(.1f), Tooltip("발사점에서 예상 요격 지점까지의 최대 거리")]
        private float interceptionRange = 5f;
        [SerializeField, Min(.001f)] private float minimumFlightSeconds = .04f;
        [SerializeField, Min(0f), Tooltip("요격 표적이 아군에게 닿기 전 확보할 최소 여유 시간")]
        private float impactMarginSeconds = .06f;
        [SerializeField, Tooltip("본선을 향하는 위협도 요격합니다.")]
        private bool protectsMainShip = true;

        private IInterceptableFlight selectedFlight;
        private Vector3 meetingPoint;
        private float meetingSeconds;
        private float selectedProjectileSpeed;
        private bool animationCommitted;

        public override bool TicksCooldownWithoutTarget => true;
        public override bool FinishesAnimationWithoutTarget => true;
        public int ShotsFired { get; private set; }
        public bool ProtectsMainShip => protectsMainShip;

        public override bool TryAcquireTarget() => EnsureTarget();

        public override bool EnsureTarget()
        {
            if (!IsBattleRunning || OwnerShip == null || !OwnerShip.isActiveAndEnabled || OwnerShip.IsDead)
                return false;
            if (animationCommitted) return true;
            selectedFlight = null;
            if (!CanAttack || firePoint == null || projectilePrefab == null || PoolingManager.Instance == null)
                return false;
            Vector3 origin = firePoint.position;
            return TrySelectFlight(BaseProjectile.InterceptableFlights, origin, priorityOnly: true) ||
                   TrySelectFlight(InterceptableCreatureFlights.Active, origin) ||
                   TrySelectFlight(BaseProjectile.InterceptableFlights, origin) ||
                   (OwnerShip.myShipData.ShipType == ShipType.EscortShip &&
                    TrySelectFlight(CormorantAirTarget.Active, origin, protectAlly: false));
        }

        private bool TrySelectFlight(IReadOnlyList<IInterceptableFlight> candidates, Vector3 origin,
            bool priorityOnly = false, bool protectAlly = true)
        {
            float launchSpeed = projectileSpeed * (CombatStatCompo != null ? CombatStatCompo.ProjectileSpeedMultiplier : 1f);
            float soonestImpact = float.PositiveInfinity;
            float rangeSquared = interceptionRange * interceptionRange;
            for (int i = 0; i < candidates.Count; i++)
            {
                IInterceptableFlight candidate = candidates[i];
                if (priorityOnly && candidate is not BaseProjectile { PrioritizeInterception: true }) continue;
                if (protectAlly && !ProtectsTarget(candidate.IntendedTarget)) continue;

                float remainingImpact = candidate.RemainingPredictionSeconds;
                if ((protectAlly && remainingImpact >= soonestImpact) ||
                    !InterceptionPrediction.TrySolve(candidate, origin, launchSpeed,
                        minimumFlightSeconds, impactMarginSeconds, out Vector3 point, out float seconds) ||
                    (point - origin).sqrMagnitude > rangeSquared ||
                    (!protectAlly && seconds >= soonestImpact))
                    continue;

                selectedFlight = candidate;
                meetingPoint = point;
                meetingSeconds = seconds;
                selectedProjectileSpeed = launchSpeed;
                soonestImpact = protectAlly ? remainingImpact : seconds;
            }
            return selectedFlight != null;
        }

        private bool ProtectsTarget(Ship ally)
        {
            if (ally == null) return false;
            bool ownerEnemy = OwnerShip.myShipData.ShipType == ShipType.Enemy;
            ShipType targetType = ally.myShipData.ShipType;
            return ownerEnemy == (targetType == ShipType.Enemy) &&
                   (targetType != ShipType.MainShip || protectsMainShip);
        }

        // Fire on attack entry: a windup long enough for artillery would miss fast incoming shells.
        // The dedicated clip starts its recoil/flash on this same frame.
        protected override void OnAttackEnter()
        {
            Fire();
            animationCommitted = true;
        }

        protected override void Fire()
        {
            if (animationCommitted || selectedFlight == null || !selectedFlight.CanBeIntercepted) return;
            var projectile = PoolingManager.Instance.Get(projectilePrefab, firePoint.position, Quaternion.identity);
            if (projectile == null) return;
            if (!projectile.Launch(selectedFlight, firePoint.position, meetingPoint,
                    selectedProjectileSpeed, meetingSeconds, OwnerShip, FinalAttackDamage))
            {
                PoolingManager.Instance.Release(projectile);
                return;
            }
            ShotsFired++;
            PlayMuzzleEffect(firePoint, meetingPoint - firePoint.position);
            selectedFlight = null;
            NotifyShotFired();
        }

        protected override void OnAttackExit()
        {
            animationCommitted = false;
            base.OnAttackExit();
        }

        public override void ResetAttackState()
        {
            selectedFlight = null;
            animationCommitted = false;
            base.ResetAttackState();
        }
    }
}

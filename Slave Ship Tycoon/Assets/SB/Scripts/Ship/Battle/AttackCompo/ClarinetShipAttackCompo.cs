using SB.Core;
using SB.Scripts.Fleet;
using SB.Scripts.Projectiles;
using UnityEngine;

namespace SB.Scripts.AttackCompo
{
    public sealed class ClarinetShipAttackCompo : Base_ShipAttackCompo
    {
        [SerializeField] private Transform bell;
        [SerializeField] private ClarinetSoundWave wavePrefab;
        [SerializeField, Range(.1f, 1f)] private float holdStart = .81f;
        [SerializeField, Min(.02f)] private float aimRefreshSeconds = .10f;

        [SerializeField, Range(0f, 1f)] private float echoDamageMultiplier = .35f;
        [SerializeField, Min(0f)] private float echoDelaySeconds = .26f;

        private OrchestraShip orchestra;
        private const float ReleaseTime = 1.38f;
        private const float ClipLength = 1.74f;
        private static readonly int AttackState = UnityEngine.Animator.StringToHash("Attack");
        private ClarinetSoundWave charge;
        private float nextAimRefresh;
        private Vector2 lastAimDirection;
        private float lastAimDistance;
        private bool attackCommitted;
        private bool releaseRequested;

        public override bool FinishesAnimationWithoutTarget => attackCommitted;
        protected override bool ShouldRefreshTargetAtFire => !attackCommitted;

        public override bool EnsureTarget() => attackCommitted || base.EnsureTarget();

        public override void Initialize(Entity entity)
        {
            base.Initialize(entity);
            entity.TryGetComponent(out orchestra);
        }

        protected override void OnAttackEnter()
        {
            ClearCharge();
            if (!HasAliveTarget || bell == null || wavePrefab == null || PoolingManager.Instance == null)
                return;

            charge = PoolingManager.Instance.Get(wavePrefab, bell.position, Quaternion.identity);
            if (charge == null) return;

            Vector2 initialOffset = ClarinetSoundWave.HitPoint(CurrentTarget) - bell.position;
            lastAimDistance = initialOffset.magnitude;
            lastAimDirection = initialOffset.x > .001f ? initialOffset.normalized : Vector2.right;
            nextAimRefresh = 0f;
            RememberAim();
            attackCommitted = true;
        }

        private void LateUpdate()
        {
            if (charge == null) return;
            if (!IsBattleRunning || OwnerShip.IsDead)
            {
                ClearCharge();
                return;
            }

            RememberAim(releaseRequested);
            if (releaseRequested)
            {
                LaunchPendingWave(false);
                return;
            }

            var animator = Animator?.RuntimeAnimator;
            if (animator == null) return;
            AnimatorStateInfo state = animator.GetCurrentAnimatorStateInfo(0);
            if (animator.IsInTransition(0) && state.shortNameHash != AttackState)
                state = animator.GetNextAnimatorStateInfo(0);
            if (state.shortNameHash != AttackState) return;
            float progress = Mathf.Clamp01(state.normalizedTime * ClipLength / ReleaseTime);
            charge.Charge(bell.position, Vector2.right, progress, holdStart);
        }

        private void RememberAim(bool force = false)
        {
            if (!force && Time.time < nextAimRefresh) return;
            nextAimRefresh = Time.time + aimRefreshSeconds;
            if (!charge.TryFindDenseAim(bell.position, TargetSelector, lastAimDirection,
                    out Vector2 direction, out float distance)) return;
            lastAimDirection = direction;
            lastAimDistance = distance;
        }

        protected override void Fire() => releaseRequested = charge != null;

        internal override void FinishPendingAttackOnVictory()
        {
            if (charge != null && OwnerShip.isActiveAndEnabled && !OwnerShip.IsDead)
                LaunchPendingWave(true);
        }

        private void LaunchPendingWave(bool visualOnly)
        {
            // Normal shots sample the bell in LateUpdate, after the release pose is applied.
            var wave = charge;
            charge = null;
            releaseRequested = false;
            Vector3 origin = bell.position;
            float damage = FinalAttackDamage;
            float speed = CombatStatCompo.ProjectileSpeedMultiplier;
            wave.Launch(origin, lastAimDirection, lastAimDistance, OwnerShip, TargetSelector,
                damage, speed, ImpactType, visualOnly);
            if (visualOnly) return;

            if (orchestra != null && orchestra.HasOrchestraSynergy)
            {
                // Register the phrase for the band's shared timing, while every supported shot gets an echo.
                orchestra.FinishPhrase();
                var echo = PoolingManager.Instance.Get(wavePrefab, origin, Quaternion.identity);
                if (echo != null)
                    echo.Launch(origin, lastAimDirection, lastAimDistance, OwnerShip, TargetSelector,
                        damage * echoDamageMultiplier, speed, AttackImpactType.None, false, echoDelaySeconds, isEcho: true);
            }
            NotifyShotFired();
        }

        protected override void OnAttackExit()
        {
            attackCommitted = false;
            // A long frame can emit both clip events before LateUpdate samples the muzzle.
            if (!releaseRequested) ClearCharge();
            base.OnAttackExit();
        }

        public override void ResetAttackState()
        {
            ClearCharge();
            base.ResetAttackState();
        }

        protected override void OnDisable()
        {
            ClearCharge();
            base.OnDisable();
        }

        private void ClearCharge()
        {
            if (charge != null) charge.Release();
            charge = null;
            attackCommitted = false;
            releaseRequested = false;
        }
    }
}

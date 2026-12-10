using SB.Core.EventBus;
using SB.Scripts.Commander;
using SB.Scripts.Reward;
using UnityEngine;

namespace SB.Scripts
{
    public class Enemy : Ship
    {
        private static readonly int FrostBodyId = Shader.PropertyToID("_CommanderFrostBody");
        private static readonly int FrostThawId = Shader.PropertyToID("_CommanderFrostThaw");
        private PetrificationPose petrification;
        private bool activePetrification;
        private SpriteRenderer[] frostRenderers;
        private MaterialPropertyBlock frostProperties;

        internal bool IsPulledUnderwater { get; set; }
        internal bool IsProtectedByUndertow { get; set; }
        public override bool IsInvincible => base.IsInvincible || IsProtectedByUndertow;
        internal event System.Action UndertowInvalidated;

        private void ResetUndertow()
        {
            UndertowInvalidated?.Invoke();
            IsPulledUnderwater = false;
            IsProtectedByUndertow = false;
        }

        internal void BeginFrost(SpriteRenderer body)
        {
            frostRenderers = body.GetComponentsInChildren<SpriteRenderer>(true);
            frostProperties ??= new MaterialPropertyBlock();
            SetFrostState(true, 1f, 1f);
        }

        internal void ApplyFrostSurface(float coverage, float frozenTime, float remainingIce = 0f, float releaseProgress = 0f)
        {
            if (frostRenderers == null) return;
            foreach (SpriteRenderer renderer in frostRenderers)
            {
                if (renderer == null) continue;
                renderer.GetPropertyBlock(frostProperties);
                Bounds bounds = renderer.bounds;
                Vector3 min = bounds.min;
                frostProperties.SetVector(FrostBodyId, new Vector4(coverage, min.x, min.y, frozenTime));
                frostProperties.SetVector(FrostThawId, remainingIce > 0f
                    ? new Vector4(bounds.size.x, bounds.size.y, remainingIce, releaseProgress)
                    : Vector4.zero);
                renderer.SetPropertyBlock(frostProperties);
            }
        }

        internal override void ClearFrost()
        {
            base.ClearFrost();
            ApplyFrostSurface(0f, 0f);
            frostRenderers = null;
        }

        internal void ApplyPetrification(SpriteRenderer body, Material plainSpriteStoneMaterial,
            float coverage, float speed, float release, float delta)
        {
            activePetrification = true;
            petrification ??= new PetrificationPose(this, body, plainSpriteStoneMaterial);
            CombatMotionSpeed = speed;
            if (Time.time < PassiveFreezeUntil)
                petrification.Apply(body.bounds, 1f, 0f, 0f, delta);
            else
                petrification.Apply(body.bounds, coverage, speed, release, delta);
        }

        internal void ClearPetrification()
        {
            activePetrification = false;
            CombatMotionSpeed = 1f;
            if (Time.time >= PassiveFreezeUntil)
                ClearPetrificationPose();
        }

        internal void ApplyPassivePetrification(SpriteRenderer body, Material stoneMaterial, float duration)
        {
            PassiveFreezeUntil = Time.time + duration;
            if (body == null) return;
            petrification ??= new PetrificationPose(this, body, stoneMaterial);
            petrification.Apply(body.bounds, 1f, 0f, 0f, 0f);
        }

        internal void ClearPassivePetrification()
        {
            PassiveFreezeUntil = 0f;
            if (!activePetrification)
                ClearPetrificationPose();
        }

        private void ResetPetrification()
        {
            ClearPassivePetrification();
            ClearPetrification();
        }

        private void ClearPetrificationPose()
        {
            petrification?.Clear();
            petrification = null;
        }

        protected override void OnEnable()
        {
            base.OnEnable();
            OnDeathEvent.AddListener(Death);
        }

        private void OnDisable()
        {
            ResetUndertow();
            ClearFrost();
            ResetPetrification();
            OnDeathEvent.RemoveListener(Death);
        }

        public override void OnSpawnedFromPool()
        {
            base.OnSpawnedFromPool();
            ResetUndertow();
        }

        protected override void Update()
        {
            base.Update();
        }

        private void Death()
        {
            ResetUndertow();
            ClearFrost();
            ResetPetrification();
            OnDefeated();
        }

        protected virtual void OnDefeated()
        {
            EnemyRewardDropCompo rewardDropCompo = GetCompo<EnemyRewardDropCompo>();
            rewardDropCompo?.DropReward();

            Bus<EnemyWillDespawnEvent>.Raise(new EnemyWillDespawnEvent(this));

            Bus<EnemyEvents.EnemyDead>.Raise(new EnemyEvents.EnemyDead(this));
        }

        public override void OnDespawnedToPool()
        {
            ResetUndertow();
            ResetPetrification();
            base.OnDespawnedToPool();
        }
    }
}

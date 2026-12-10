using SB.Core.EventBus;
using UnityEngine;

namespace SB.Scripts.Boss.Kraken
{
    public enum KrakenPartRole { Head, Defense, Attack }

    public sealed class KrakenPartEnemy : Enemy
    {
        [SerializeField] private KrakenPartRole partRole;
        [SerializeField, Min(1f)] private float maximumHealth = 350f;
        [SerializeField] private KrakenPartPresentation presentation;
        [SerializeField] private KrakenSweepAttackCompo sweepAttack;
        [SerializeField, Min(.1f)] private float sinkSeconds = 1.15f;
        [SerializeField] private Vector3 spawnOffset;
        private float deathAge;
        private bool deathReported;
        public KrakenPartRole PartRole => partRole;
        public KrakenPartPresentation Presentation => presentation;
        public KrakenEncounter Encounter { get; private set; }

        protected override void Update()
        {
            if (IsDead)
            {
                deathAge += Time.deltaTime;
                presentation.TickDeath(deathAge / sinkSeconds);
                if (!deathReported && deathAge >= sinkSeconds)
                {
                    deathReported = true;
                    base.OnDefeated();
                }
                return;
            }
            sweepAttack?.TickAttack(Time.deltaTime);
            presentation.TickLiving(Time.deltaTime);
        }

        public void BindEncounter(KrakenEncounter encounter) => Encounter = encounter;

        protected override void OnDefeated()
        {
            deathAge = 0f;
            sweepAttack?.SuspendCombat();
            presentation.BeginDeath();
            Encounter?.PartDefeated(this);
        }

        public void Withdraw()
        {
            if (IsDead) return;
            IsDead = true;
            GetComponent<Fleet.Effects.FleetEffectProvider>()?.ReleaseEffects(true);
            OnDefeated();
        }

        public override void OnSpawnedFromPool()
        {
            base.OnSpawnedFromPool();
            transform.position += spawnOffset;
            _shipStatCompo.SetBaseValue(_shipStatCompo.GetCommonStatSO(ShipCommonStatType.Health), maximumHealth);
            _healthCompo.ResetHealth();
            Encounter = null;
            deathAge = 0f;
            deathReported = false;
            presentation.ResetPose();
            sweepAttack?.ResetAttackState();
        }

        public override void OnDespawnedToPool()
        {
            Encounter = null;
            presentation.ResetPose();
            base.OnDespawnedToPool();
        }
    }
}

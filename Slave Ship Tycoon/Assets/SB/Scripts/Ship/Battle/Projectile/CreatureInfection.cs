using System.Collections.Generic;
using SB.Core;
using SB.Core.EventBus;
using SB.Scripts.AttackCompo;
using UnityEngine;

namespace SB.Scripts.Projectiles
{
    public sealed class CreatureInfection : MonoBehaviour, IPoolable
    {
        [SerializeField, Min(0.1f)] private float duration = 4f;
        [SerializeField, Min(0.1f)] private float tickInterval = 1f;
        [SerializeField, Min(0f)] private float damagePerTickMultiplier = 0.35f;
        [SerializeField, Min(0.1f)] private float spreadInterval = 1.15f;
        [SerializeField, Min(0f)] private float spreadRadius = 1.5f;
        [SerializeField, Min(0)] private int maximumTransfers = 3;
        [SerializeField] private ParticleSystem infectionParticles;
        [SerializeField] private ParticleSystem vapourParticles;
        [SerializeField] private ParticleSystem transferParticles;
        [SerializeField, Min(0.01f)] private float transferArcHeight = 0.72f;
        [SerializeField, Min(0.01f)] private float transferTravelTime = 0.46f;
        [SerializeField] private Vector3 particleOffset = new(0f, 0.10f, 0f);
        private static readonly int InfectionId = Shader.PropertyToID("_CreatureInfection");
        private static readonly int InfectionSpreadId = Shader.PropertyToID("_InfectionSpread");
        private static readonly int InfectionPulseId = Shader.PropertyToID("_InfectionPulse");
        private const float SpreadInSeconds = 0.42f;
        private const float DamagePulseSeconds = 0.28f;
        private MaterialPropertyBlock infectionProperties;

        private static readonly Dictionary<SeaCreatureEnemy, CreatureInfection> active = new();

        private sealed class InfectionChain
        {
            public readonly HashSet<(SeaCreatureEnemy, int)> Visited = new();
            public readonly CreatureInfection Prefab;
            public readonly IReadOnlyList<Enemy> Opponents;
            public readonly float Damage;
            public int RemainingTransfers;

            public InfectionChain(CreatureInfection prefab, TargetSelector selector, float damage)
            {
                Prefab = prefab;
                Opponents = selector != null ? selector.BattleOpponents : null;
                Damage = damage;
                RemainingTransfers = prefab.maximumTransfers;
            }
        }

        private SeaCreatureEnemy target;
        private EntityHealth health;
        private SpriteRenderer infectedBody;
        private ShipProjectileAnchorCompo targetAnchor;
        private InfectionChain chain;
        private int generation;
        private float elapsed;
        private float nextTick;
        private float nextSpread;
        private float lastDamageTick;
        private Vector3 bodyLocalImpact;
        private bool spreadSucceeded;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetRegistry() => active.Clear();

        internal void Infect(SeaCreatureEnemy recipient, TargetSelector selector, float damage, Vector3 point)
        {
            if (!CanInfect(recipient) || IsAlreadyInfected(recipient) || PoolingManager.Instance == null)
                return;

            var infection = new InfectionChain(this, selector, damage);
            Apply(infection, recipient, point);
        }

        private static bool CanInfect(SeaCreatureEnemy creature) => creature != null &&
            creature.isActiveAndEnabled && creature.IsEngaged && !creature.IsDead &&
            !creature.IsInterceptionOnly && !creature.IsProtectedByUndertow;

        private static bool IsAlreadyInfected(SeaCreatureEnemy creature) =>
            active.TryGetValue(creature, out CreatureInfection infection) &&
            infection != null && infection.generation == creature.SpawnGeneration;

        private static void Apply(InfectionChain infection, SeaCreatureEnemy recipient, Vector3 point)
        {
            var status = PoolingManager.Instance.Get(infection.Prefab, point, Quaternion.identity);
            status.target = recipient;
            status.health = recipient.GetCompo<EntityHealth>();
            status.infectedBody = recipient.BodyRenderer;
            if (status.infectedBody != null)
                status.bodyLocalImpact = status.infectedBody.transform.InverseTransformPoint(point);
            status.targetAnchor = recipient.GetCompo<ShipProjectileAnchorCompo>();
            status.generation = recipient.SpawnGeneration;
            status.chain = infection;
            status.nextTick = status.tickInterval;
            status.nextSpread = status.spreadInterval;
            active[recipient] = status;
            infection.Visited.Add((recipient, status.generation));
            status.UpdatePresentation();
            status.infectionParticles?.Play();
            status.vapourParticles?.Play();
        }

        private void Awake() => infectionProperties = new MaterialPropertyBlock();

        private void OnEnable() => Bus<StageBattleEndedEvent>.OnEvent += HandleBattleEnd;

        private void OnDisable()
        {
            Bus<StageBattleEndedEvent>.OnEvent -= HandleBattleEnd;
            Clear();
        }

        private void Update()
        {
            if (!CanInfect(target) || target.SpawnGeneration != generation || health == null)
            {
                Release();
                return;
            }

            elapsed = Mathf.Min(elapsed + Time.deltaTime, duration);
            if (!spreadSucceeded && elapsed >= nextSpread)
            {
                nextSpread = elapsed + spreadInterval;
                spreadSucceeded = TrySpread();
            }

            while (elapsed >= nextTick)
            {
                nextTick += tickInterval;
                float previousHealth = health.CurrentHealth;
                health.ApplyDamage(chain.Damage * damagePerTickMultiplier, target.transform.position);
                if (target == null) return;
                if (target.IsDead)
                {
                    Release();
                    return;
                }
                if (health.CurrentHealth < previousHealth)
                {
                    lastDamageTick = elapsed;
                    infectionParticles?.Emit(3);
                }
            }

            if (elapsed >= duration) Release();
            else UpdatePresentation();
        }

        private bool TrySpread()
        {
            if (chain.RemainingTransfers <= 0 || chain.Opponents == null) return false;

            SeaCreatureEnemy nearest = null;
            float nearestDistance = spreadRadius * spreadRadius;
            foreach (Enemy enemy in chain.Opponents)
            {
                if (enemy is not SeaCreatureEnemy candidate || !CanInfect(candidate) ||
                    IsAlreadyInfected(candidate) || chain.Visited.Contains((candidate, candidate.SpawnGeneration)))
                    continue;

                float distance = ((Vector2)(candidate.transform.position - target.transform.position)).sqrMagnitude;
                if (distance > nearestDistance) continue;
                nearest = candidate;
                nearestDistance = distance;
            }

            if (nearest == null || PoolingManager.Instance == null) return false;
            var anchors = nearest.GetCompo<ShipProjectileAnchorCompo>();
            Vector3 entry = anchors != null ? anchors.HitPosition : nearest.transform.position;
            EmitTravelingBubbles(entry);
            chain.RemainingTransfers--;
            Apply(chain, nearest, entry);
            return true;
        }

        private void EmitTravelingBubbles(Vector3 destination)
        {
            if (transferParticles == null) return;

            Vector3 origin = targetAnchor != null ? targetAnchor.HitPosition : target.transform.position;
            origin += Vector3.up * 0.11f;
            float gravityMultiplier = 8f * transferArcHeight /
                (Mathf.Max(0.01f, -Physics.gravity.y) * transferTravelTime * transferTravelTime);
            var main = transferParticles.main;
            main.gravityModifier = gravityMultiplier;
            Vector3 gravity = Physics.gravity * gravityMultiplier;
            Vector3 launchVelocity = (destination - origin) / transferTravelTime - gravity * (transferTravelTime * 0.5f);

            transferParticles.Play();
            const int bubbleCount = 5;
            for (int i = 0; i < bubbleCount; i++)
            {
                float fraction = i / (bubbleCount - 1f);
                float leadTime = transferTravelTime * fraction * 0.42f;
                transferParticles.Emit(new ParticleSystem.EmitParams
                {
                    position = origin + launchVelocity * leadTime + gravity * (0.5f * leadTime * leadTime),
                    velocity = launchVelocity + gravity * leadTime,
                    startLifetime = transferTravelTime - leadTime,
                    startSize = Mathf.Lerp(0.23f, 0.53f, fraction * fraction),
                    startColor = Color.Lerp(new Color(0.76f, 1f, 0.27f, 0.90f), new Color(1f, 1f, 0.86f, 1f), fraction)
                }, 1);
            }
        }

        private void UpdatePresentation()
        {
            Vector3 center = targetAnchor != null ? targetAnchor.HitPosition : target.transform.position;
            transform.position = center + particleOffset;
            SetBodyInfection(Mathf.Clamp01((duration - elapsed) / 0.30f));
        }

        private void SetBodyInfection(float strength)
        {
            if (infectedBody == null) return;
            infectedBody.GetPropertyBlock(infectionProperties);
            infectionProperties.SetFloat(InfectionId, strength);
            Vector3 impact = infectedBody.transform.TransformPoint(bodyLocalImpact);
            Vector2 size = infectedBody.bounds.size;
            float reach = Mathf.Max(0.2f, size.magnitude);
            float coverage = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / SpreadInSeconds));
            infectionProperties.SetVector(InfectionSpreadId, new Vector4(impact.x, impact.y, reach, coverage));
            infectionProperties.SetFloat(InfectionPulseId, Mathf.Clamp01(1f - (elapsed - lastDamageTick) / DamagePulseSeconds));
            infectedBody.SetPropertyBlock(infectionProperties);
        }

        private void HandleBattleEnd(StageBattleEndedEvent evt) => Release();

        private void Release()
        {
            Clear();
            if (PoolingManager.Instance != null) PoolingManager.Instance.Release(this);
            else gameObject.SetActive(false);
        }

        private void Clear()
        {
            if (!ReferenceEquals(target, null) && active.TryGetValue(target, out var status) && status == this)
            {
                active.Remove(target);
                SetBodyInfection(0f);
            }
            infectedBody = null;
            targetAnchor = null;
            infectionParticles?.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            vapourParticles?.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            transferParticles?.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            target = null;
            health = null;
            chain = null;
            elapsed = nextTick = nextSpread = 0f;
            lastDamageTick = float.NegativeInfinity;
            spreadSucceeded = false;
        }

        public void OnSpawnedFromPool() => Clear();
        public void OnDespawnedToPool() => Clear();
    }
}

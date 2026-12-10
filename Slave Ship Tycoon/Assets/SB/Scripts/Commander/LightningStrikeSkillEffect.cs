using System;
using System.Collections.Generic;
using SB.Core;
using SB.Core.EventBus;
using SB.Scripts.Projectiles;
using UnityEngine;

namespace SB.Scripts.Commander
{
    internal sealed class LightningStrikeSkillEffect : ICommanderSkillEffect
    {
        private readonly struct Strike
        {
            public readonly Enemy Target;
            public readonly EntityHealth Health;
            public readonly ShipProjectileAnchorCompo Anchor;
            public readonly int SpawnGeneration;
            public readonly LightningStrikeVisual Visual;
            public readonly float StartTime;

            public Strike(Enemy target, EntityHealth health, LightningStrikeVisual visual, float startTime)
            {
                Target = target;
                Health = health;
                Anchor = target.GetCompo<ShipProjectileAnchorCompo>();
                SpawnGeneration = target.SpawnGeneration;
                Visual = visual;
                StartTime = startTime;
            }

            public bool CanHit => IsStrikeTarget(Target) &&
                Target.SpawnGeneration == SpawnGeneration && Health != null && Health.IsAlive;

            public Vector3 HitPosition
            {
                get
                {
                    if (Target is SeaCreatureEnemy creature && creature.TryGetEmergingHitPosition(out Vector3 position))
                        return position;

                    return Anchor != null ? Anchor.HitPosition : Target.transform.position;
                }
            }
        }

        private readonly LightningStrikeSkillData skillData;
        private readonly System.Random visualRandom = new System.Random();
        private Strike[] strikes = Array.Empty<Strike>();
        private GameObject visualRoot;
        private float elapsed;
        private int nextImpactIndex;

        public LightningStrikeSkillEffect(LightningStrikeSkillData skillData)
        {
            this.skillData = skillData;
        }

        public bool CanActivate(BattleSpawnData battleSpawnData)
        {
            foreach (Enemy enemy in battleSpawnData.EnemySpawnData.Enemies)
            {
                if (TryGetTargetHealth(enemy, out _))
                    return true;
            }

            return false;
        }

        public float Activate(BattleSpawnData battleSpawnData, CommanderSkillFocusPresentation focusPresentation, Ship caster)
        {
            if (skillData.DescentFrames.Length > 0)
                visualRoot = new GameObject("Commander Lightning Strike");

            var selectedTargets = new HashSet<Enemy>();
            var pendingStrikes = new List<Strike>();
            int volleyIndex = 0;
            int boltsInVolley = 0;
            foreach (Enemy enemy in battleSpawnData.EnemySpawnData.Enemies)
            {
                if (!TryGetTargetHealth(enemy, out EntityHealth health) || !selectedTargets.Add(enemy))
                    continue;

                LightningStrikeVisual visual = visualRoot != null
                    ? LightningStrikeVisual.Create(visualRoot.transform, skillData, visualRandom)
                    : null;
                var strike = new Strike(enemy, health, visual, volleyIndex * skillData.VolleyInterval);
                visual?.SetPosition(strike.HitPosition);
                pendingStrikes.Add(strike);

                if (++boltsInVolley == 1 + volleyIndex % 2)
                {
                    volleyIndex++;
                    boltsInVolley = 0;
                }
            }

            strikes = pendingStrikes.ToArray();
            focusPresentation?.Begin(battleSpawnData, visualRoot, selectedTargets);
            float lastStart = strikes.Length > 0 ? strikes[strikes.Length - 1].StartTime : 0f;
            return Mathf.Max(skillData.Duration, lastStart + skillData.DescentDuration + skillData.AfterImpactDuration);
        }

        public void Tick(float deltaTime)
        {
            elapsed += deltaTime;
            float descentDuration = skillData.DescentDuration;
            for (int i = nextImpactIndex; i < strikes.Length; i++)
            {
                Strike strike = strikes[i];
                float descentElapsed = elapsed - strike.StartTime;
                if (descentElapsed <= 0f)
                    break;

                if (!strike.CanHit)
                {
                    strike.Visual?.Hide();
                    continue;
                }

                strike.Visual?.SetPosition(strike.HitPosition);
                strike.Visual?.Reveal(Mathf.Clamp01(descentElapsed / descentDuration));
            }

            while (nextImpactIndex < strikes.Length && elapsed >= strikes[nextImpactIndex].StartTime + descentDuration)
            {
                ResolveVolley();
            }
        }

        private void ResolveVolley()
        {
            Strike[] scheduled = strikes;
            int firstImpact = nextImpactIndex;
            float startTime = scheduled[firstImpact].StartTime;
            do
            {
                scheduled[nextImpactIndex].Visual?.BeginFade();
                nextImpactIndex++;
            }
            while (nextImpactIndex < scheduled.Length && scheduled[nextImpactIndex].StartTime == startTime);

            int endImpact = nextImpactIndex;
            if (endImpact == scheduled.Length && visualRoot != null)
            {
                // The final flash can finish even when its hit ends the battle.
                UnityEngine.Object.Destroy(visualRoot, skillData.AfterImpactDuration);
                visualRoot = null;
            }

            for (int i = firstImpact; i < endImpact; i++)
            {
                Strike strike = scheduled[i];
                if (!strike.CanHit)
                    continue;

                float previousHealth = strike.Health.CurrentHealth;
                strike.Health.ApplyDamage(skillData.Damage, strike.HitPosition);
                if (strike.Health.CurrentHealth < previousHealth)
                {
                    strike.Visual?.ShowImpact(strike.Target, strike.SpawnGeneration);
                    Bus<CameraShakeRequestedEvent>.Raise(new CameraShakeRequestedEvent(
                        skillData.ImpactShakeDistance, skillData.ImpactShakeDuration, restart: true, verticalKick: true));
                }
            }
        }

        public void Deactivate()
        {
            if (visualRoot != null)
            {
                visualRoot.SetActive(false);
                UnityEngine.Object.Destroy(visualRoot);
                visualRoot = null;
            }

            strikes = Array.Empty<Strike>();
            elapsed = 0f;
            nextImpactIndex = 0;
        }

        private static bool TryGetTargetHealth(Enemy enemy, out EntityHealth health)
        {
            health = IsStrikeTarget(enemy) ? enemy.GetCompo<EntityHealth>() : null;
            return health != null && health.IsAlive;
        }

        private static bool IsStrikeTarget(Enemy enemy)
        {
            if (enemy == null || !enemy.isActiveAndEnabled || enemy.IsDead || enemy.IsProtectedByUndertow)
                return false;

            return enemy is not SeaCreatureEnemy creature ||
                   (!creature.IsInterceptionOnly && !creature.IsDirectTargetProtected &&
                    (creature.IsEngaged || creature.TryGetEmergingHitPosition(out _)));
        }
    }
}

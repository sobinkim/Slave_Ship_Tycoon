using System.Collections.Generic;
using SB.Core;
using SB.Core.EventBus;
using SB.Scripts.Boss.Kraken;
using UnityEngine;

namespace SB.Scripts.Commander
{
    internal sealed class UndertowSkillEffect : ICommanderSkillEffect
    {
        private readonly UndertowSkillData data;
        private readonly List<(Enemy Enemy, SpriteRenderer Body, float Distance)> candidates = new();
        private readonly List<UndertowTarget> targets = new();
        private GameObject visualRoot;
        private float elapsed;
        private bool gripShakePlayed;

        internal UndertowSkillEffect(UndertowSkillData data) => this.data = data;

        public float? RemainingEffectDuration { get; private set; }

        public bool CanActivate(BattleSpawnData battle)
        {
            if (!data.HasVisuals) return false;
            Camera camera = Camera.main;
            foreach (Enemy enemy in battle.EnemySpawnData.Enemies)
                if (GetEligibleBody(enemy, battle, camera) != null)
                    return true;
            return false;
        }

        public float Activate(BattleSpawnData battle, CommanderSkillFocusPresentation focus, Ship caster)
        {
            Camera camera = Camera.main;
            Vector3 origin = caster.transform.position;
            var seen = new HashSet<Enemy>();
            foreach (Enemy enemy in battle.EnemySpawnData.Enemies)
            {
                SpriteRenderer body = GetEligibleBody(enemy, battle, camera);
                if (body != null && seen.Add(enemy))
                    candidates.Add((enemy, body, (body.bounds.center - origin).sqrMagnitude));
            }
            if (candidates.Count == 0) return 0f;

            candidates.Sort((a, b) => a.Distance.CompareTo(b.Distance));
            visualRoot = new GameObject("Commander Undertow");
            int count = data.GetTargetCount(candidates.Count);
            focus?.BeginTimed(battle, data.PullStart + (count - 1) * data.TargetStagger, visualRoot);
            for (int i = 0; i < count; i++)
            {
                var (enemy, body, _) = candidates[i];
                float rearDirection = body.bounds.center.x < origin.x ? -1f : 1f;
                targets.Add(new UndertowTarget(enemy, body, visualRoot.transform, focus, data, i, rearDirection));
            }
            candidates.Clear();
            Tick(0f);
            return RemainingEffectDuration.GetValueOrDefault();
        }

        public void Tick(float deltaTime)
        {
            elapsed += deltaTime;
            float remaining = 0f;
            for (int i = targets.Count - 1; i >= 0; i--)
            {
                UndertowTarget target = targets[i];
                float age = elapsed - target.Delay;
                if (!target.IsCurrent || age >= data.End)
                {
                    target.Release();
                    targets.RemoveAt(i);
                    continue;
                }

                target.Tick(age);
                if (!gripShakePlayed && age >= data.GripStart)
                {
                    gripShakePlayed = true;
                    Bus<CameraShakeRequestedEvent>.Raise(new CameraShakeRequestedEvent(
                        data.GripShakeDistance, data.GripShakeSeconds, CameraShakeMotion.DownwardKick, restart: true));
                }
                remaining = Mathf.Max(remaining, data.End - age);
            }
            RemainingEffectDuration = remaining;
        }

        public void Deactivate()
        {
            foreach (UndertowTarget target in targets)
                target.Release();
            targets.Clear();
            candidates.Clear();
            if (visualRoot != null)
            {
                visualRoot.SetActive(false);
                Object.Destroy(visualRoot);
            }
            visualRoot = null;
            elapsed = 0f;
            gripShakePlayed = false;
            RemainingEffectDuration = null;
        }

        private static SpriteRenderer GetEligibleBody(Enemy enemy, BattleSpawnData battle, Camera camera)
        {
            if (enemy == null || enemy == battle.Boss || enemy is KrakenPartEnemy || !enemy.isActiveAndEnabled ||
                enemy.IsDead || enemy.IsInvincible || enemy.GetCompo<EntityHealth>()?.IsAlive != true)
                return null;

            SpriteRenderer body;
            if (enemy is SeaCreatureEnemy creature)
            {
                if (!creature.IsPetrificationTarget || creature.IsSurfacing || creature.IsInterceptionOnly)
                    return null;
                body = creature.BodyRenderer;
            }
            else
            {
                body = enemy.GetCompo<EntityAnimator>()?.RuntimeAnimator?.GetComponent<SpriteRenderer>();
            }

            if (body == null || !body.enabled || body.sprite == null || body.color.a <= 0f)
                return null;
            if (camera == null) return body;

            Vector3 point = camera.WorldToViewportPoint(body.bounds.center);
            return point.z > 0f && point.x >= 0f && point.x <= 1f && point.y >= 0f && point.y <= 1f
                ? body : null;
        }
    }
}

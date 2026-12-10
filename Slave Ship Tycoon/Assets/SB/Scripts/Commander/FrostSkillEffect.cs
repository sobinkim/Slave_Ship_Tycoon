using System.Collections.Generic;
using SB.Core;
using SB.Core.EventBus;
using SB.Scripts.Boss.Kraken;
using UnityEngine;

namespace SB.Scripts.Commander
{
    internal sealed class FrostSkillEffect : ICommanderSkillEffect
    {
        private static readonly int FrostSeaId = Shader.PropertyToID("_CommanderFrostSea");
        private static readonly int FrostSeaStrengthId = Shader.PropertyToID("_CommanderSeaIceStrength");
        private static readonly int FrostSeaGlowId = Shader.PropertyToID("_CommanderSeaIceGlow");
        private static readonly int FrostWaveSnapshotId = Shader.PropertyToID("_CommanderFrostWaveSnapshot");
        private static readonly int SeaTravelOffsetId = Shader.PropertyToID("_TravelOffset");
        private readonly FrostSkillData data;
        private readonly List<FrozenTarget> targets = new();
        private readonly List<(SeaCreatureEnemy Creature, int Generation)> enteringCreatures = new();
        private GameObject root;
        private FrostScreenBorder border;
        private float elapsed;
        private float frostOriginX;
        private float seaTravelWidth;
        private float seaDesaturation;
        private bool ownsSeaFrost;

        public float? RemainingEffectDuration { get; private set; }

        internal FrostSkillEffect(FrostSkillData data) => this.data = data;

        public bool CanActivate(BattleSpawnData battle)
        {
            foreach (Enemy enemy in battle.EnemySpawnData.Enemies)
                if (GetBody(enemy, battle) != null)
                    return true;
            return false;
        }

        public float Activate(BattleSpawnData battle, CommanderSkillFocusPresentation focus, Ship caster)
        {
            root = new GameObject("Commander Frost");
            var selected = new HashSet<Enemy>();
            float enemyPositionsX = 0f;
            int visibleTargets = 0;
            foreach (Enemy enemy in battle.EnemySpawnData.Enemies)
            {
                if (!selected.Add(enemy)) continue;
                SpriteRenderer body = GetBody(enemy, battle);
                if (body != null)
                {
                    enemyPositionsX += enemy.transform.position.x;
                    visibleTargets++;
                }

                if (enemy is SeaCreatureEnemy creature && enemy != battle.Boss)
                    FreezeOrQueueCreature(creature);
                else if (body != null)
                    Freeze(enemy, body);
            }

            if (visibleTargets == 0)
            {
                Deactivate();
                return 0f;
            }

            Camera camera = focus?.GameplayCamera ?? Camera.main;
            Ship fleetReference = battle.MainShip != null ? battle.MainShip : caster;
            float direction = enemyPositionsX / visibleTargets < fleetReference.transform.position.x ? -1f : 1f;
            float fleetFront = GetHullForwardEdge(battle.MainShip, direction);
            foreach (Ship escort in battle.EscortShips)
                fleetFront = Mathf.Max(fleetFront, GetHullForwardEdge(escort, direction));

            if (float.IsNegativeInfinity(fleetFront))
                fleetFront = GetHullForwardEdge(caster, direction);
            frostOriginX = (fleetFront + data.FleetFrontClearance) * direction;
            seaTravelWidth = 8f;
            if (camera != null)
            {
                float depth = camera.WorldToViewportPoint(fleetReference.transform.position).z;
                float forwardViewportX = direction > 0f ? 1f : 0f;
                float forwardEdge = camera.ViewportToWorldPoint(new Vector3(forwardViewportX, 0.5f, depth)).x;
                seaTravelWidth = Mathf.Max(0f, (forwardEdge - frostOriginX) * direction) + 0.25f;
                if (data.FrostBorderShader != null)
                {
                    root.transform.SetParent(camera.transform, false);
                    border = new FrostScreenBorder(root.transform, camera, data);
                }
            }
            seaTravelWidth *= direction;

            ownsSeaFrost = true;
            Bus<SeaCreatureSpawnedEvent>.OnEvent += OnCreatureSpawned;
            float freezeIn = Mathf.Min(data.FreezeInSeconds, data.Duration);
            float cameraX = camera != null ? camera.transform.position.x : 0f;
            Shader.SetGlobalVector(FrostWaveSnapshotId,
                new Vector4(Time.time, freezeIn, GetSeaTravelOffset(focus), cameraX));
            focus?.BeginTimed(battle, 0f, root);
            seaDesaturation = focus?.IsPresenting == true && data.VisibleEnvironment == CommanderFocusEnvironment.Sea
                ? data.CastSeaDesaturation : 0f;
            if (border != null)
                focus?.IncludeCombatantEffect(border.Renderer);

            Tick(0f);
            return RemainingEffectDuration.GetValueOrDefault();
        }

        public void Tick(float deltaTime)
        {
            elapsed += deltaTime;
            float remaining = Mathf.Max(0f, data.Duration + data.ThawFadeSeconds - elapsed);
            if (ownsSeaFrost)
            {
                if (remaining > 0f)
                {
                    FreezeSurfacedCreatures();
                    DrawSeaFrost();
                }
                else
                {
                    EndSeaFrost();
                }
            }

            float thawSeconds = data.SlowSeconds;
            float targetDuration = data.Duration + thawSeconds;
            float iceReleaseEnd = Mathf.Min(data.IceReleaseSeconds, thawSeconds * 0.25f);
            float iceMeltStart = Mathf.Min(iceReleaseEnd + data.IceHoldSeconds, thawSeconds * 0.5f);
            for (int i = targets.Count - 1; i >= 0; i--)
            {
                FrozenTarget target = targets[i];
                float age = elapsed - target.StartedAt;
                if (!target.IsCurrent || age >= targetDuration)
                {
                    target.Clear();
                    targets.RemoveAt(i);
                    continue;
                }

                float thawAge = age - data.Duration;
                bool frozen = thawAge < 0f;
                float meltProgress = Mathf.InverseLerp(iceMeltStart, thawSeconds, thawAge);
                float slowStrength = frozen ? 0f : 1f - Mathf.SmoothStep(0f, 1f, meltProgress);
                float movementSpeed = target.Enemy is SeaCreatureEnemy
                    ? Mathf.Lerp(1f, data.SlowMovementMultiplier, slowStrength) : 1f;
                float attackSpeed = Mathf.Lerp(1f, data.SlowAttackSpeedMultiplier, slowStrength);
                target.Enemy.SetFrostState(frozen, movementSpeed, attackSpeed);
                float remainingIce = frozen ? 0f : 1f - meltProgress;
                float releaseProgress = iceReleaseEnd > 0f ? Mathf.InverseLerp(0f, iceReleaseEnd, thawAge) : 1f;
                float opacity = frozen
                    ? Mathf.SmoothStep(0f, 1f, GetFreezeProgress(age)) : Mathf.Clamp01(remainingIce * 100f);
                target.Enemy.ApplyFrostSurface(opacity, target.FrozenTime, remainingIce, releaseProgress);
                remaining = Mathf.Max(remaining, targetDuration - age);
            }
            RemainingEffectDuration = remaining;
        }

        private float GetFreezeProgress(float age) =>
            Mathf.Clamp01(age / Mathf.Min(data.FreezeInSeconds, data.Duration));

        private float GetThawOpacity(float age) =>
            1f - Mathf.SmoothStep(0f, 1f, (age - data.Duration) / data.ThawFadeSeconds);

        private void DrawSeaFrost()
        {
            float freezeProgress = GetFreezeProgress(elapsed);
            float thawOpacity = GetThawOpacity(elapsed);
            float waterTint = seaDesaturation * (1f - Mathf.SmoothStep(0f, 1f, freezeProgress));
            Shader.SetGlobalVector(FrostSeaId, new Vector4(freezeProgress, thawOpacity, frostOriginX, seaTravelWidth));
            Shader.SetGlobalFloat(FrostSeaStrengthId, data.SeaIceStrength);
            Shader.SetGlobalVector(FrostSeaGlowId, new Vector4(elapsed, data.SeaGlowStrength, waterTint, 0f));
            border?.Draw(elapsed, Mathf.SmoothStep(0f, 1f, freezeProgress) * thawOpacity);
        }

        private void OnCreatureSpawned(SeaCreatureSpawnedEvent evt)
        {
            if (ownsSeaFrost)
                FreezeOrQueueCreature(evt.Creature);
        }

        private void FreezeOrQueueCreature(SeaCreatureEnemy creature)
        {
            if (!IsValidTarget(creature) || creature.IsInterceptionOnly) return;

            if (creature.IsSurfacing)
                enteringCreatures.Add((creature, creature.SpawnGeneration));
            else if (creature.IsPetrificationTarget)
                Freeze(creature, creature.BodyRenderer);
        }

        private void FreezeSurfacedCreatures()
        {
            for (int i = enteringCreatures.Count - 1; i >= 0; i--)
            {
                var (creature, generation) = enteringCreatures[i];
                if (!IsValidTarget(creature) || creature.SpawnGeneration != generation)
                {
                    enteringCreatures.RemoveAt(i);
                    continue;
                }
                if (creature.IsSurfacing || !creature.IsPetrificationTarget) continue;

                Freeze(creature, creature.BodyRenderer);
                enteringCreatures.RemoveAt(i);
            }
        }

        private void Freeze(Enemy enemy, SpriteRenderer body)
        {
            targets.Add(new FrozenTarget(enemy, body, elapsed));
            enemy.BeginFrost(body);
        }

        private void EndSeaFrost()
        {
            enteringCreatures.Clear();
            if (!ownsSeaFrost) return;

            ownsSeaFrost = false;
            Bus<SeaCreatureSpawnedEvent>.OnEvent -= OnCreatureSpawned;
            Shader.SetGlobalVector(FrostSeaId, Vector4.zero);
            Shader.SetGlobalFloat(FrostSeaStrengthId, 0f);
            Shader.SetGlobalVector(FrostSeaGlowId, Vector4.zero);
            Shader.SetGlobalVector(FrostWaveSnapshotId, Vector4.zero);
            if (root != null)
                root.SetActive(false);
        }

        public void Deactivate()
        {
            foreach (FrozenTarget target in targets)
                target.Clear();
            targets.Clear();
            EndSeaFrost();
            border?.Dispose();
            border = null;
            elapsed = 0f;
            RemainingEffectDuration = null;
            if (root == null) return;
            Object.Destroy(root);
            root = null;
        }

        private static float GetSeaTravelOffset(CommanderSkillFocusPresentation focus)
        {
            if (focus == null) return 0f;
            foreach (Renderer renderer in focus.SeaRenderers)
            {
                if (renderer == null || !renderer.enabled || !renderer.gameObject.activeInHierarchy ||
                    renderer.sharedMaterial == null || !renderer.sharedMaterial.HasProperty(SeaTravelOffsetId))
                    continue;

                var properties = new MaterialPropertyBlock();
                renderer.GetPropertyBlock(properties);
                return properties.HasFloat(SeaTravelOffsetId)
                    ? properties.GetFloat(SeaTravelOffsetId) : renderer.sharedMaterial.GetFloat(SeaTravelOffsetId);
            }
            return 0f;
        }

        private static float GetHullForwardEdge(Ship ship, float direction)
        {
            if (ship == null || !ship.isActiveAndEnabled || ship.IsDead)
                return float.NegativeInfinity;

            float center = ship.transform.position.x * direction;
            var body = ship.GetCompo<EntityAnimator>()?.RuntimeAnimator?.GetComponent<SpriteRenderer>();
            if (body == null || !body.enabled || body.sprite == null)
                return center;

            Bounds bounds = body.bounds;
            return Mathf.Max(center, bounds.center.x * direction + bounds.extents.x);
        }

        private static SpriteRenderer GetBody(Enemy enemy, BattleSpawnData battle)
        {
            if (!IsValidTarget(enemy) || enemy == battle.Boss || enemy is KrakenPartEnemy)
                return null;

            if (enemy is SeaCreatureEnemy creature)
                return creature.IsPetrificationTarget && !creature.IsInterceptionOnly ? creature.BodyRenderer : null;

            SpriteRenderer body = enemy.GetCompo<EntityAnimator>()?.RuntimeAnimator?.GetComponent<SpriteRenderer>();
            return body != null && body.enabled && body.sprite != null ? body : null;
        }

        private static bool IsValidTarget(Enemy enemy) => enemy != null && enemy.isActiveAndEnabled &&
            !enemy.IsDead && !enemy.IsInvincible && enemy.GetCompo<EntityHealth>()?.IsAlive == true;

        private sealed class FrozenTarget
        {
            private readonly SpriteRenderer body;
            private readonly int generation;

            internal Enemy Enemy { get; }
            internal float StartedAt { get; }
            internal float FrozenTime { get; }
            internal bool IsCurrent => Enemy != null && Enemy.SpawnGeneration == generation &&
                Enemy.isActiveAndEnabled && !Enemy.IsDead && body != null;

            internal FrozenTarget(Enemy enemy, SpriteRenderer body, float startedAt)
            {
                Enemy = enemy;
                this.body = body;
                generation = enemy.SpawnGeneration;
                StartedAt = startedAt;
                FrozenTime = Time.time;
            }

            internal void Clear()
            {
                if (Enemy != null && Enemy.SpawnGeneration == generation)
                    Enemy.ClearFrost();
            }
        }
    }
}

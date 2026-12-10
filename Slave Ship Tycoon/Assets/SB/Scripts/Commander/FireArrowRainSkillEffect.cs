using System.Collections.Generic;
using SB.Core;
using SB.Core.EventBus;
using SB.Scripts.Projectiles;
using UnityEngine;

namespace SB.Scripts.Commander
{
    internal sealed class FireArrowRainSkillEffect : ICommanderSkillEffect
    {
        private const float EnemyViewportStart = 0.55f;
        private const float EnemyViewportEnd = 0.93f;
        private const float FleetViewportClearance = 0.045f;
        private const float MinimumViewportWidth = 0.12f;

        private sealed class Arrow
        {
            public SpriteRenderer Renderer;
            public Vector3 Landing;
            public float StartTime;
            public float FallSeconds;
            public float Phase;
            public bool Impacted;
            public bool ConfirmedHit;
        }

        private readonly FireArrowRainSkillData data;
        private readonly List<Arrow> arrows = new();
        private readonly HashSet<Enemy> damagedTargets = new();
        private StageEnemySpawnData enemyFormation;
        private GameObject visualRoot;
        private FireArrowRainVisual visual;
        private float elapsed;
        private float arrowScale;
        private float tipOffset;
        private int lastImpactShakeFrame = -1;

        internal FireArrowRainSkillEffect(FireArrowRainSkillData data) => this.data = data;

        public bool CanActivate(BattleSpawnData battleSpawnData)
        {
            if (data.ArrowSprite == null || data.EffectsMaterial == null) return false;
            foreach (Transform slot in battleSpawnData.EnemySpawnData.FormationSlots)
                if (slot != null) return true;
            return false;
        }

        public float Activate(BattleSpawnData battleSpawnData, CommanderSkillFocusPresentation focusPresentation, Ship caster)
        {
            enemyFormation = battleSpawnData.EnemySpawnData;
            CacheArrowDimensions();
            visualRoot = new GameObject("Commander Fire Arrow Rain");
            visual = new FireArrowRainVisual(visualRoot.transform, data);
            LaunchBarrage(battleSpawnData, focusPresentation?.GameplayCamera ?? Camera.main);
            focusPresentation?.Begin(battleSpawnData, visualRoot, enemyFormation.Enemies);
            float endTime = data.Duration;
            foreach (Arrow arrow in arrows)
                endTime = Mathf.Max(endTime, arrow.StartTime + arrow.FallSeconds + data.ImpactSeconds);
            return endTime;
        }

        public void Tick(float deltaTime)
        {
            elapsed += deltaTime;
            visual?.BeginFrame();
            for (int i = arrows.Count - 1; i >= 0; i--)
            {
                Arrow arrow = arrows[i];
                float age = elapsed - arrow.StartTime;
                if (age < 0f) continue;
                if (age < arrow.FallSeconds)
                {
                    arrow.Renderer.enabled = true;
                    arrow.Renderer.transform.position = visual.ArrowTip(arrow.Landing, age, arrow.FallSeconds)
                        + visual.Upstream * tipOffset;
                    visual.DrawFlight(arrow.Landing, age, arrow.FallSeconds, arrow.Phase);
                    continue;
                }

                if (!arrow.Impacted)
                {
                    ResolveImpact(arrow);
                    if (visualRoot == null) return;
                }

                float impactProgress = (age - arrow.FallSeconds) / data.ImpactSeconds;
                if (impactProgress >= 1f)
                {
                    arrows.RemoveAt(i);
                    continue;
                }

                visual?.DrawTrail(arrow.Landing, age, arrow.FallSeconds, arrow.Phase);
                visual?.DrawImpact(arrow.Landing, impactProgress, arrow.Phase, arrow.ConfirmedHit);
            }
            visual?.Flush();
        }

        private void CacheArrowDimensions()
        {
            float tip = float.NegativeInfinity;
            float tail = float.PositiveInfinity;
            foreach (Vector2 vertex in data.ArrowSprite.vertices)
            {
                tip = Mathf.Max(tip, vertex.x);
                tail = Mathf.Min(tail, vertex.x);
            }
            arrowScale = data.ArrowSize / Mathf.Max(0.01f, tip - tail);
            tipOffset = tip * arrowScale;
        }

        private void LaunchBarrage(BattleSpawnData battle, Camera camera)
        {
            var landingPositions = new List<Vector3>(enemyFormation.FormationSlots.Count);
            foreach (Transform slot in enemyFormation.FormationSlots)
            {
                if (slot != null)
                    landingPositions.Add(slot.position);
            }
            int slotCount = landingPositions.Count;
            if (slotCount == 0) return;

            if (camera != null)
                FitEnemyFormationToView(landingPositions, battle, camera);

            int passCount = Mathf.CeilToInt((float)data.ArrowCount / slotCount);
            float passWindow = data.DropWindow / passCount;
            for (int firstArrow = 0; firstArrow < data.ArrowCount; firstArrow += slotCount)
            {
                int arrowsInPass = Mathf.Min(slotCount, data.ArrowCount - firstArrow);
                float passStart = firstArrow / slotCount * passWindow;
                for (int i = 0; i < arrowsInPass; i++)
                {
                    int slotIndex = Mathf.RoundToInt(i * (slotCount - 1f) / Mathf.Max(1, arrowsInPass - 1));
                    SpawnArrow(landingPositions[slotIndex], passStart + Random.Range(0f, passWindow));
                }
            }
        }

        private static void FitEnemyFormationToView(List<Vector3> positions, BattleSpawnData battle, Camera camera)
        {
            float front = GetFleetViewportFront(battle.MainShip, camera);
            foreach (Ship escort in battle.EscortShips)
                front = Mathf.Max(front, GetFleetViewportFront(escort, camera));

            float left = Mathf.Clamp(front + FleetViewportClearance, EnemyViewportStart,
                EnemyViewportEnd - MinimumViewportWidth);
            float minX = float.PositiveInfinity;
            float maxX = float.NegativeInfinity;
            for (int i = 0; i < positions.Count; i++)
            {
                Vector3 viewport = camera.WorldToViewportPoint(positions[i]);
                minX = Mathf.Min(minX, viewport.x);
                maxX = Mathf.Max(maxX, viewport.x);
                positions[i] = viewport;
            }

            float width = maxX - minX;
            float fittedWidth = Mathf.Min(width, EnemyViewportEnd - left);
            float fittedMinX = Mathf.Clamp(minX, left, EnemyViewportEnd - fittedWidth);
            float scale = width > 0f ? fittedWidth / width : 1f;
            for (int i = 0; i < positions.Count; i++)
            {
                Vector3 viewport = positions[i];
                viewport.x = fittedMinX + (viewport.x - minX) * scale;
                positions[i] = camera.ViewportToWorldPoint(viewport);
            }
        }

        private static float GetFleetViewportFront(Ship ship, Camera camera)
        {
            if (ship == null || !ship.isActiveAndEnabled || ship.IsDead)
                return float.NegativeInfinity;

            var body = ship.GetCompo<EntityAnimator>()?.RuntimeAnimator?.GetComponent<SpriteRenderer>();
            Vector3 front = ship.transform.position;
            if (body != null)
                front.x = Mathf.Max(front.x, body.bounds.max.x);
            return camera.WorldToViewportPoint(front).x;
        }

        private void SpawnArrow(Vector3 landing, float startTime)
        {
            var renderer = new GameObject("Falling Fire Arrow").AddComponent<SpriteRenderer>();
            renderer.transform.SetParent(visualRoot.transform, false);
            renderer.transform.localScale = Vector3.one * arrowScale;
            renderer.transform.localRotation = Quaternion.FromToRotation(Vector3.right, -visual.Upstream);
            renderer.sprite = data.ArrowSprite;
            renderer.sortingLayerName = "Projectile";
            renderer.sortingOrder = 4200;
            renderer.enabled = false;
            arrows.Add(new Arrow
            {
                Renderer = renderer,
                Landing = landing,
                StartTime = startTime,
                FallSeconds = data.FallSeconds * (1f + Random.Range(-data.FallTimeVariation, data.FallTimeVariation)),
                Phase = Random.Range(0f, 6.28f)
            });
        }

        private void ResolveImpact(Arrow arrow)
        {
            arrow.Impacted = true;
            arrow.Renderer.enabled = false;
            Object.Destroy(arrow.Renderer.gameObject);

            Enemy target = null;
            EntityHealth health = null;
            float nearestDistance = data.HitRadius * data.HitRadius;
            foreach (Enemy enemy in enemyFormation.Enemies)
            {
                if (!CanHit(enemy)) continue;
                float distance = ((Vector2)(HitPosition(enemy) - arrow.Landing)).sqrMagnitude;
                if (distance > nearestDistance) continue;
                EntityHealth candidate = enemy.GetCompo<EntityHealth>();
                if (candidate == null || !candidate.IsAlive) continue;
                nearestDistance = distance;
                target = enemy;
                health = candidate;
            }
            if (health == null) return;
            if (damagedTargets.Contains(target))
            {
                arrow.ConfirmedHit = true;
                return;
            }
            float previousHealth = health.CurrentHealth;
            health.ApplyDamage(data.DamagePerHit, arrow.Landing);
            arrow.ConfirmedHit = health != null && health.CurrentHealth < previousHealth;
            if (!arrow.ConfirmedHit) return;

            if (visualRoot != null) damagedTargets.Add(target);
            if (lastImpactShakeFrame == Time.frameCount || data.ImpactShakeDistance <= 0f ||
                data.ImpactShakeDuration <= 0f)
                return;

            lastImpactShakeFrame = Time.frameCount;
            Bus<CameraShakeRequestedEvent>.Raise(new CameraShakeRequestedEvent(
                data.ImpactShakeDistance, data.ImpactShakeDuration, restart: true, verticalKick: true));
        }

        public void Deactivate()
        {
            visual?.Dispose();
            visual = null;
            if (visualRoot != null)
            {
                visualRoot.SetActive(false);
                Object.Destroy(visualRoot);
            }
            visualRoot = null;
            arrows.Clear();
            damagedTargets.Clear();
            enemyFormation = default;
            elapsed = 0f;
        }

        private static Vector3 HitPosition(Enemy enemy)
        {
            if (enemy is SeaCreatureEnemy creature && creature.TryGetEmergingHitPosition(out Vector3 emerging))
                return emerging;
            return enemy.GetCompo<ShipProjectileAnchorCompo>()?.HitPosition ?? enemy.transform.position;
        }

        private static bool CanHit(Enemy enemy)
        {
            if (enemy == null || !enemy.isActiveAndEnabled || enemy.IsDead || enemy.IsProtectedByUndertow)
                return false;
            return enemy is not SeaCreatureEnemy creature ||
                (!creature.IsInterceptionOnly && !creature.IsDirectTargetProtected &&
                    (creature.IsEngaged || creature.TryGetEmergingHitPosition(out _)));
        }
    }
}

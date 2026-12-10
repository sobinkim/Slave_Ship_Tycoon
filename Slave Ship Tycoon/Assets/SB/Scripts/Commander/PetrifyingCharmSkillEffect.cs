using System.Collections.Generic;
using SB.Core;
using SB.Core.EventBus;
using SB.Scripts.Boss.Kraken;
using UnityEngine;

namespace SB.Scripts.Commander
{
    internal sealed class PetrifyingCharmSkillEffect : ICommanderSkillEffect
    {
        private const float BurstSeconds = 0.16f;
        private const float BurstSparkleSeconds = 0.34f;
        private const float FocusAfterArrivalSeconds = 0.16f;
        private readonly PetrifyingCharmSkillData data;
        private readonly List<Target> targets = new();
        private readonly System.Random timingRandom = new();
        private GameObject visualRoot;
        private CommanderSkillFocusPresentation focusPresentation;
        private SpriteRenderer casterBody;
        private SpriteRenderer chargeHeart;
        private Sprite balloonHeartSprite;
        private SpriteRenderer burstFlash;
        private Sprite burstFlashSprite;
        private SpriteRenderer[] burstSparkles;
        private Sprite burstSparkleSprite;
        private SpriteRenderer[] burstHearts;
        private Vector3 burstOrigin;
        private float chargeWidth;
        private float facing;
        private float elapsed;
        private int lastChargePulse = -1;
        private bool burstShakePlayed;
        private bool petrificationShakePlayed;

        private float HeartLaunchTime => data.HeartGrowthSeconds + data.BurstHitStopSeconds;

        internal PetrifyingCharmSkillEffect(PetrifyingCharmSkillData data) => this.data = data;

        public bool CanActivate(BattleSpawnData battle)
        {
            if (data.HeartSprite == null || data.StoneShardSprite == null)
                return false;

            foreach (Enemy enemy in battle.EnemySpawnData.Enemies)
                if (GetBody(enemy, battle) != null)
                    return true;
            return false;
        }

        public float Activate(BattleSpawnData battle, CommanderSkillFocusPresentation focus, Ship caster)
        {
            visualRoot = new GameObject("Petrifying Charm");
            casterBody = GetShipBody(caster);
            burstOrigin = caster.transform.position;
            facing = 1f;
            var selected = new HashSet<Enemy>();
            foreach (Enemy enemy in battle.EnemySpawnData.Enemies)
            {
                SpriteRenderer body = GetBody(enemy, battle);
                if (body == null || !selected.Add(enemy)) continue;

                targets.Add(new Target(enemy, body, visualRoot.transform, data));
            }
            if (targets.Count == 0)
            {
                Deactivate();
                return 0f;
            }

            facing = targets[0].Body.bounds.center.x >= burstOrigin.x ? 1f : -1f;
            chargeWidth = 1.1f;
            UpdateBurstOrigin();
            int layer = casterBody != null ? casterBody.gameObject.layer : caster.gameObject.layer;
            balloonHeartSprite = CharmHeartArt.CreateBalloonHeart();
            chargeHeart = MakeSprite(visualRoot.transform, layer, "Charge Heart", balloonHeartSprite, 60);
            burstFlashSprite = CharmHeartArt.CreateBurstFlash();
            burstFlash = MakeSprite(visualRoot.transform, layer, "Heart Burst Flash", burstFlashSprite, 61);
            burstSparkleSprite = CharmHeartArt.CreateBurstSparkle();
            burstSparkles = new SpriteRenderer[16];
            for (int i = 0; i < burstSparkles.Length; i++)
            {
                burstSparkles[i] = MakeSprite(visualRoot.transform, layer, "Heart Burst Sparkle", burstSparkleSprite, 0);
                if (i % 3 != 0)
                    burstSparkles[i].sortingLayerName = "BackGround";
            }
            burstHearts = new SpriteRenderer[8];
            for (int i = 0; i < burstHearts.Length; i++)
                burstHearts[i] = MakeSprite(visualRoot.transform, layer, "Heart Burst", data.HeartSprite, 57);

            float nearest = float.PositiveInfinity;
            float farthest = 0f;
            foreach (Target target in targets)
            {
                target.Distance = Vector2.Distance(burstOrigin, target.Body.bounds.center);
                nearest = Mathf.Min(nearest, target.Distance);
                farthest = Mathf.Max(farthest, target.Distance);
            }

            Vector2 flight = data.HeartFlightSeconds;
            float lastArrival = 0f;
            foreach (Target target in targets)
            {
                float range = farthest - nearest > 0.01f
                    ? Mathf.InverseLerp(nearest, farthest, target.Distance) : 0.5f;
                target.ArrivalAt = HeartLaunchTime + Mathf.Lerp(flight.x, flight.y, range);
                float variation = ((float)timingRandom.NextDouble() * 2f - 1f) * data.PetrifyTimingVariation;
                target.FreezeAt = target.ArrivalAt + Mathf.Max(0.05f, data.PetrifySeconds + variation);
                lastArrival = Mathf.Max(lastArrival, target.ArrivalAt);
            }

            targets.Sort((first, second) => first.FreezeAt.CompareTo(second.FreezeAt));
            float lastFreeze = 0f;
            foreach (Target target in targets)
            {
                target.FreezeAt = Mathf.Max(target.FreezeAt, lastFreeze + data.MinimumFreezeInterval);
                lastFreeze = target.FreezeAt;
            }

            if (focus != null)
            {
                focusPresentation = focus;
                focus.BeginTimed(battle, Mathf.Max(lastArrival + FocusAfterArrivalSeconds,
                    HeartLaunchTime + Mathf.Max(data.BurstFlashSeconds, BurstSparkleSeconds)));
                foreach (SpriteRenderer sprite in visualRoot.GetComponentsInChildren<SpriteRenderer>(true))
                    focus.IncludeCombatantEffect(sprite);
            }

            UpdateCast(0f);
            return Mathf.Max(lastFreeze + data.Duration + data.ReleaseSeconds, HeartLaunchTime + data.BurstFlashSeconds);
        }

        public void Tick(float deltaTime)
        {
            elapsed += deltaTime;
            UpdateCast(elapsed);
            float sinceLaunch = elapsed - HeartLaunchTime;
            for (int i = targets.Count - 1; i >= 0; i--)
            {
                Target target = targets[i];
                float release = Mathf.Clamp01((elapsed - target.FreezeAt - data.Duration) / data.ReleaseSeconds);
                if (!target.IsCurrent || release >= 1f)
                {
                    target.Clear();
                    targets.RemoveAt(i);
                    continue;
                }

                target.ShowFlight(burstOrigin, sinceLaunch, target.ArrivalAt - HeartLaunchTime);
                if (elapsed < target.ArrivalAt) continue;

                float petrify = Mathf.InverseLerp(target.ArrivalAt, target.FreezeAt, elapsed);
                float coverage = Mathf.SmoothStep(0f, 1f, petrify);
                target.Enemy.ApplyPetrification(target.Body, data.PlainSpriteStoneMaterial, coverage,
                    1f - coverage * (1f - Mathf.SmoothStep(0f, 1f, release)), release, deltaTime);
                target.ShowHearts(petrify);
                target.ShowShards(release);
                if (petrify >= 1f && !petrificationShakePlayed)
                {
                    petrificationShakePlayed = true;
                    Bus<CameraShakeRequestedEvent>.Raise(new CameraShakeRequestedEvent(
                        data.ImpactShakeDistance, data.ImpactShakeSeconds, restart: true, verticalKick: true));
                }
            }
        }

        private void UpdateBurstOrigin()
        {
            if (casterBody == null || !casterBody.enabled || !casterBody.gameObject.activeInHierarchy)
                return;

            Bounds body = casterBody.bounds;
            chargeWidth = Mathf.Clamp(body.size.x * 0.72f, 0.9f, 1.65f);
            burstOrigin = body.center + new Vector3(facing * (body.extents.x + chargeWidth * 0.24f),
                body.extents.y * 0.42f, 0f);
        }

        private void UpdateCast(float time)
        {
            if (chargeHeart == null) return;
            float growth = data.HeartGrowthSeconds;
            float charge = Mathf.Clamp01(time / growth);
            int pulseCount = data.HeartPulseCount;
            if (time < growth)
            {
                UpdateBurstOrigin();
                float zoomIn = Mathf.Min(data.BurstZoomInSeconds, growth / pulseCount);
                float zoomProgress = Mathf.InverseLerp(growth - zoomIn, growth, time);
                focusPresentation?.SetCameraZoom(burstOrigin, data.BurstZoomAmount * Mathf.SmoothStep(0f, 1f, zoomProgress));
                float pulsePhase = charge * pulseCount;
                int pulseIndex = Mathf.FloorToInt(pulsePhase);
                if (pulseIndex != lastChargePulse)
                {
                    lastChargePulse = pulseIndex;
                    float intensity = pulseCount == 1 ? 1f : Mathf.Lerp(0.45f, 1f, pulseIndex / (pulseCount - 1f));
                    Bus<CameraShakeRequestedEvent>.Raise(new CameraShakeRequestedEvent(
                        data.ChargeShakeDistance * intensity, growth / pulseCount, CameraShakeMotion.Heartbeat, restart: true));
                }
                float beat = Mathf.Abs(Mathf.Sin(pulsePhase * Mathf.PI));
                float pressure = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.68f, 0.94f, charge));
                float wobble = beat * (1f - pressure);
                float inflation = Mathf.SmoothStep(0.46f, 1.15f, charge) + pressure * 0.51f;
                float width = chargeWidth * inflation * (1f + wobble * 0.14f);
                Draw(chargeHeart, true, burstOrigin, width, Mathf.Lerp(data.HeartOpacity, 1f, pressure),
                    -facing * (1f - charge) * 8f);
                Vector3 scale = chargeHeart.transform.localScale;
                scale.y *= 1f - wobble * 0.09f + pressure * 0.12f;
                chargeHeart.transform.localScale = scale;
                return;
            }

            float sinceLaunch = time - HeartLaunchTime;
            if (sinceLaunch < 0f) return;
            if (!burstShakePlayed)
            {
                burstOrigin = chargeHeart.bounds.center;
                burstShakePlayed = true;
                Bus<CameraShakeRequestedEvent>.Raise(new CameraShakeRequestedEvent(
                    data.BurstShakeDistance, data.BurstShakeSeconds, restart: true, verticalKick: true));
            }
            float zoomRemaining = 1f - Mathf.Clamp01(sinceLaunch / data.BurstZoomOutSeconds);
            focusPresentation?.SetCameraZoom(burstOrigin, data.BurstZoomAmount * zoomRemaining * zoomRemaining);

            float burst = Mathf.Clamp01(sinceLaunch / BurstSeconds);
            chargeHeart.enabled = false;
            DrawBurstSparkles(sinceLaunch);
            float flash = Mathf.Clamp01(sinceLaunch / data.BurstFlashSeconds);
            float flashRemaining = 1f - flash;
            float flashExpansion = 1f - flashRemaining * flashRemaining * flashRemaining;
            Draw(burstFlash, flash < 1f, burstOrigin, chargeWidth * Mathf.Lerp(1.40f, 3.05f, flashExpansion),
                flashRemaining * flashRemaining, 0f);

            float remaining = 1f - burst;
            float expansion = 1f - remaining * remaining * remaining;
            for (int i = 0; i < burstHearts.Length; i++)
            {
                float angle = i * 2.39996f;
                Vector3 direction = new(Mathf.Cos(angle), Mathf.Sin(angle), 0f);
                float spread = Mathf.Lerp(0.19f, 1.15f + i % 4 * 0.17f, expansion) * chargeWidth;
                float chipWidth = (0.10f + i % 4 * 0.06f) * (1f - burst * 0.55f);
                Draw(burstHearts[i], burst < 1f, burstOrigin + direction * spread,
                    chargeWidth * chipWidth, data.HeartOpacity * (1f - burst * burst), i * 43f + burst * 64f);
            }
        }

        private void DrawBurstSparkles(float sinceLaunch)
        {
            for (int i = 0; i < burstSparkles.Length; i++)
            {
                float delay = i % 4 * 0.009f;
                float age = Mathf.Clamp01((sinceLaunch - delay) / (BurstSparkleSeconds - delay));
                float remaining = 1f - age;
                float spread = 1f - remaining * remaining * remaining;
                float angle = i * 2.39996f;
                Vector3 direction = new(Mathf.Cos(angle), Mathf.Sin(angle), 0f);
                float radius = chargeWidth * Mathf.Lerp(0.12f, 0.88f + i % 5 * 0.16f, spread);
                float twinkle = Mathf.Lerp(0.46f, 1f, Mathf.Abs(Mathf.Sin(age * Mathf.PI * 2f + i * 0.72f)));
                float width = chargeWidth * (0.14f + i % 3 * 0.07f) * Mathf.Lerp(0.70f, 1f, twinkle) *
                    Mathf.Lerp(1f, 0.30f, age);
                Draw(burstSparkles[i], sinceLaunch >= delay && age < 1f, burstOrigin + direction * radius,
                    width, twinkle * (1f - age * age), i % 2 * 45f);
            }
        }

        public void Deactivate()
        {
            foreach (Target target in targets) target.Clear();
            targets.Clear();
            elapsed = 0f;
            lastChargePulse = -1;
            burstShakePlayed = false;
            petrificationShakePlayed = false;
            focusPresentation?.SetCameraZoom(Vector3.zero, 0f);
            focusPresentation = null;
            casterBody = null;
            chargeHeart = null;
            DestroyBurstSprite(balloonHeartSprite);
            balloonHeartSprite = null;
            burstFlash = null;
            DestroyBurstSprite(burstFlashSprite);
            burstFlashSprite = null;
            DestroyBurstSprite(burstSparkleSprite);
            burstSparkleSprite = null;
            burstSparkles = null;
            burstHearts = null;
            if (visualRoot == null) return;
            visualRoot.SetActive(false);
            Object.Destroy(visualRoot);
            visualRoot = null;
        }

        private static void DestroyBurstSprite(Sprite sprite)
        {
            if (sprite == null) return;
            Object.Destroy(sprite.texture);
            Object.Destroy(sprite);
        }

        private static SpriteRenderer GetBody(Enemy enemy, BattleSpawnData battle)
        {
            if (enemy == null || enemy == battle.Boss || enemy is KrakenPartEnemy ||
                !enemy.isActiveAndEnabled || enemy.IsDead || enemy.IsProtectedByUndertow ||
                enemy.GetCompo<EntityHealth>()?.IsAlive != true)
                return null;

            if (enemy is SeaCreatureEnemy creature)
                return creature.IsPetrificationTarget ? creature.BodyRenderer : null;

            return GetShipBody(enemy);
        }

        private static SpriteRenderer GetShipBody(Ship ship) =>
            ship.GetCompo<EntityAnimator>()?.RuntimeAnimator?.GetComponent<SpriteRenderer>();

        private static SpriteRenderer MakeSprite(Transform parent, int layer, string name, Sprite sprite, int order)
        {
            var visual = new GameObject(name);
            visual.layer = layer;
            visual.transform.SetParent(parent, false);
            SpriteRenderer renderer = visual.AddComponent<SpriteRenderer>();
            renderer.sprite = sprite;
            renderer.sortingLayerName = "Projectile";
            renderer.sortingOrder = order;
            renderer.enabled = false;
            return renderer;
        }

        private static void Draw(SpriteRenderer sprite, bool visible, Vector3 position, float width,
            float alpha, float angle)
        {
            sprite.enabled = visible;
            if (!visible) return;
            sprite.color = new Color(1f, 1f, 1f, Mathf.Clamp01(alpha));
            sprite.transform.SetPositionAndRotation(position, Quaternion.Euler(0f, 0f, angle));
            sprite.transform.localScale = Vector3.one * (width / sprite.sprite.bounds.size.x);
        }

        private sealed class Target
        {
            internal readonly Enemy Enemy;
            internal readonly SpriteRenderer Body;
            private readonly int generation;
            private readonly GameObject root;
            private readonly SpriteRenderer[] flightHearts;
            private readonly SpriteRenderer[] hearts;
            private readonly SpriteRenderer[] shards;
            private readonly float heartOpacity;
            private Vector3 releaseCenter;
            private float releaseSize;
            internal float Distance;
            internal float ArrivalAt;
            internal float FreezeAt;

            internal Target(Enemy enemy, SpriteRenderer body, Transform parent, PetrifyingCharmSkillData data)
            {
                Enemy = enemy;
                Body = body;
                heartOpacity = data.HeartOpacity;
                generation = enemy.SpawnGeneration;
                root = new GameObject(enemy.name + " Charm");
                root.transform.SetParent(parent, false);
                flightHearts = MakeSprites("Flying Heart", data.HeartSprite, 3, 53);
                hearts = MakeSprites("Heart", data.HeartSprite, 8, 40);
                shards = MakeSprites("Stone Chip", data.StoneShardSprite, 12, 40);
            }

            internal bool IsCurrent => Enemy != null && Enemy.SpawnGeneration == generation &&
                Enemy.isActiveAndEnabled && !Enemy.IsDead && Body != null;

            internal void ShowFlight(Vector3 origin, float sinceLaunch, float duration)
            {
                Vector3 destination = Body.bounds.center;
                float arcHeight = Mathf.Clamp(Distance * 0.24f, 0.35f, 1.15f);
                for (int i = 0; i < flightHearts.Length; i++)
                {
                    float progress = (sinceLaunch - i * 0.026f) / duration;
                    float t = Mathf.Clamp01(progress);
                    Vector3 path = Vector3.Lerp(origin, destination, t);
                    path.y += arcHeight * 4f * t * (1f - t);
                    bool visible = progress >= 0f && progress < 1f;
                    float width = Mathf.Lerp(0.19f, 0.42f, Mathf.Sin(t * Mathf.PI)) * (1f - i * 0.22f);
                    Draw(flightHearts[i], visible, path, width, heartOpacity * (1f - i * 0.32f), Mathf.Lerp(20f, -26f, t));
                }
            }

            internal void ShowHearts(float progress)
            {
                Bounds bounds = Body.bounds;
                float size = Mathf.Clamp(bounds.size.y, 0.65f, 2f);
                for (int i = 0; i < hearts.Length; i++)
                {
                    float delay = i == 0 ? 0f : i * 0.045f;
                    float age = Mathf.Clamp01((progress - delay) / (0.86f - delay));
                    float angle = i * 2.39996f + age * 1.6f;
                    Vector3 drift = new(Mathf.Cos(angle) * bounds.extents.x * (0.45f + age),
                        size * (0.08f + age * 0.85f) + Mathf.Sin(angle) * size * 0.19f, 0f);
                    float width = size * (i == 0 ? 0.66f : 0.19f + i % 3 * 0.10f);
                    float alpha = i == 0 ? 1f - age : Mathf.Sin(age * Mathf.PI);
                    Draw(hearts[i], progress >= delay && age < 1f, bounds.center + drift,
                        width * Mathf.Lerp(0.55f, 1.2f, age), heartOpacity * alpha, Mathf.Sin(angle) * 24f);
                }
            }

            internal void ShowShards(float progress)
            {
                if (progress <= 0f) return;
                if (releaseSize == 0f)
                {
                    releaseCenter = Body.bounds.center;
                    releaseSize = Mathf.Clamp(Body.bounds.size.magnitude, 0.65f, 3f);
                }

                for (int i = 0; i < shards.Length; i++)
                {
                    float angle = i * 2.39996f;
                    Vector3 direction = new(Mathf.Cos(angle), Mathf.Sin(angle) * 0.66f, 0f);
                    Vector3 drift = direction * releaseSize * (0.12f + progress * (0.25f + i % 3 * 0.10f));
                    drift.y -= progress * progress * releaseSize * 0.24f;
                    Draw(shards[i], progress < 1f, releaseCenter + drift,
                        releaseSize * (0.045f + i % 3 * 0.022f), 1f - progress, i * 41f + progress * 145f);
                }
            }

            internal void Clear()
            {
                if (Enemy != null && Enemy.SpawnGeneration == generation)
                    Enemy.ClearPetrification();
                root.SetActive(false);
                Object.Destroy(root);
            }

            private SpriteRenderer[] MakeSprites(string name, Sprite sprite, int count, int firstOrder)
            {
                var sprites = new SpriteRenderer[count];
                for (int i = 0; i < count; i++)
                    sprites[i] = MakeSprite(root.transform, Body.gameObject.layer, name, sprite, firstOrder + i);
                return sprites;
            }
        }
    }
}

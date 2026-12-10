using System.Collections.Generic;
using SB.Core;
using SB.Scripts.AttackCompo;
using UnityEngine;

namespace SB.Scripts.Commander
{
    internal sealed class FleetQuickfireSkillEffect : ICommanderSkillEffect
    {
        private static readonly int ActivationFlashId = Shader.PropertyToID("_ActivationFlash");
        private const float ActivationFlashSeconds = 0.18f;

        private readonly struct Recipient
        {
            public readonly Ship Ship;
            public readonly int Generation;
            public readonly ShipCombatStatCompo Stats;
            public readonly SpriteRenderer Visual;
            public readonly ParticleSystem Sparks;
            public readonly int FrameOffset;

            public Recipient(Ship ship, ShipCombatStatCompo stats, SpriteRenderer visual,
                ParticleSystem sparks, int frameOffset)
            {
                Ship = ship;
                Generation = ship.SpawnGeneration;
                Stats = stats;
                Visual = visual;
                Sparks = sparks;
                FrameOffset = frameOffset;
            }

            public bool IsSameSpawn => Ship != null && Ship.SpawnGeneration == Generation;
        }

        private readonly FleetQuickfireSkillData data;
        private readonly List<Recipient> recipients = new();
        private readonly MaterialPropertyBlock streakProperties = new();
        private float elapsed;

        public FleetQuickfireSkillEffect(FleetQuickfireSkillData data) => this.data = data;

        public bool CanActivate(BattleSpawnData battle)
        {
            if (IsLiving(battle.MainShip))
                return true;

            foreach (Ship escort in battle.EscortShips)
                if (IsLiving(escort)) return true;

            return false;
        }

        public float Activate(BattleSpawnData battle, CommanderSkillFocusPresentation focusPresentation, Ship caster)
        {
            focusPresentation?.BeginTimed(battle, data.ActivationFocusDuration);
            streakProperties.SetFloat(ActivationFlashId, 1f);
            Apply(battle.MainShip, focusPresentation);
            foreach (Ship escort in battle.EscortShips)
                Apply(escort, focusPresentation);
            return data.Duration;
        }

        private void Apply(Ship ship, CommanderSkillFocusPresentation focusPresentation)
        {
            if (!IsLiving(ship))
                return;

            ShipCombatStatCompo stats = ship.GetCompo<ShipCombatStatCompo>();
            stats?.SetCommanderAttackSpeedMultiplier(data.AttackSpeedMultiplier);
            stats?.SetCommanderProjectileSpeedMultiplier(data.ProjectileSpeedMultiplier);
            int frameOffset = recipients.Count * 2;
            SpriteRenderer visual = CreateVisual(ship, frameOffset, out ParticleSystem sparks);
            if (visual != null)
                focusPresentation?.IncludeCombatantEffect(visual);
            if (sparks != null)
            {
                focusPresentation?.IncludeCombatantEffect(sparks.GetComponent<ParticleSystemRenderer>());
                sparks.Play(false);
            }
            recipients.Add(new Recipient(ship, stats, visual, sparks, frameOffset));
        }

        private SpriteRenderer CreateVisual(Ship ship, int frameOffset, out ParticleSystem sparks)
        {
            sparks = null;
            if (data.EffectFrames.Length == 0)
                return null;

            Animator animator = ship.GetCompo<EntityAnimator>()?.RuntimeAnimator;
            SpriteRenderer body = animator != null ? animator.GetComponent<SpriteRenderer>() : null;
            Transform parent = body != null ? body.transform : ship.transform;
            var effect = new GameObject("Fleet Quickfire Streaks");
            effect.transform.SetParent(parent, false);
            effect.layer = parent.gameObject.layer;
            var renderer = effect.AddComponent<SpriteRenderer>();
            renderer.sprite = data.EffectFrames[frameOffset % data.EffectFrames.Length];
            if (data.StreakMaterial != null)
                renderer.sharedMaterial = data.StreakMaterial;
            renderer.SetPropertyBlock(streakProperties);
            renderer.sortingLayerName = "Projectile";
            renderer.sortingOrder = -20;
            renderer.flipX = body != null && body.flipX;
            Bounds bodyBounds = body != null ? body.localBounds : new Bounds(Vector3.zero, Vector3.one);
            Bounds frameBounds = renderer.sprite.bounds;
            Vector3 scale = new Vector3(
                bodyBounds.size.x / frameBounds.size.x * data.EffectBodyScale,
                bodyBounds.size.y / frameBounds.size.y * data.EffectBodyScale * data.StreakHeightMultiplier, 1f);
            Vector3 origin = bodyBounds.center;
            origin.y = bodyBounds.min.y;
            var waterContact = ship.GetComponentInChildren<ShipWaterContact>();
            if (waterContact != null && waterContact.isActiveAndEnabled)
            {
                Vector3 waterline = parent.TransformPoint(origin);
                waterline.y = waterContact.SurfaceWorldY;
                origin.y = parent.InverseTransformPoint(waterline).y;
            }

            // The streaks enter from the bottom of the frame at the hull's waterline.
            origin.y -= frameBounds.min.y * scale.y;
            effect.transform.localPosition = origin;
            effect.transform.localScale = scale;
            if (data.SparksPrefab != null)
            {
                sparks = Object.Instantiate(data.SparksPrefab, effect.transform, false);
                sparks.gameObject.layer = effect.layer;
                sparks.transform.localPosition = Vector3.up * frameBounds.min.y;
                sparks.transform.localScale = new Vector3(
                    frameBounds.size.x / data.EffectBodyScale,
                    frameBounds.size.y / (data.EffectBodyScale * data.StreakHeightMultiplier), 1f);
            }
            return renderer;
        }

        public void Tick(float deltaTime)
        {
            elapsed += deltaTime;
            int frame = Mathf.FloorToInt(elapsed * data.EffectFramesPerSecond);
            streakProperties.SetFloat(ActivationFlashId, 1f - Mathf.Clamp01(elapsed / ActivationFlashSeconds));
            for (int i = recipients.Count - 1; i >= 0; i--)
            {
                Recipient recipient = recipients[i];
                if (!recipient.IsSameSpawn || !IsLiving(recipient.Ship))
                {
                    Release(recipient);
                    recipients.RemoveAt(i);
                    continue;
                }

                if (recipient.Visual != null)
                {
                    recipient.Visual.sprite = data.EffectFrames[(frame + recipient.FrameOffset) % data.EffectFrames.Length];
                    recipient.Visual.SetPropertyBlock(streakProperties);
                }
            }
        }

        public void Deactivate() => ReleaseAll(false);

        public void Expire() => ReleaseAll(true);

        private void ReleaseAll(bool fadeOut)
        {
            foreach (Recipient recipient in recipients)
                Release(recipient, fadeOut);
            recipients.Clear();
            elapsed = 0f;
        }

        private void Release(Recipient recipient, bool fadeOut = false)
        {
            if (recipient.IsSameSpawn && recipient.Stats != null)
            {
                recipient.Stats.SetCommanderAttackSpeedMultiplier(1f);
                recipient.Stats.SetCommanderProjectileSpeedMultiplier(1f);
            }
            if (recipient.Visual == null)
                return;

            if (fadeOut && recipient.IsSameSpawn && IsLiving(recipient.Ship) &&
                recipient.Visual.gameObject.activeInHierarchy)
            {
                recipient.Visual.gameObject.AddComponent<FleetQuickfireFadeOut>().Begin(
                    recipient.Ship, recipient.Visual, recipient.Sparks, data, elapsed, recipient.FrameOffset);
                return;
            }

            recipient.Visual.enabled = false;
            if (recipient.Sparks != null)
                recipient.Sparks.Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);
            Object.Destroy(recipient.Visual.gameObject);
        }

        private static bool IsLiving(Ship ship) => ship != null && ship.isActiveAndEnabled && !ship.IsDead;
    }
}

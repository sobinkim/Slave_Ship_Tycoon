using System;
using System.Collections.Generic;
using SB.Core;
using SB.Core.EventBus;
using SB.Scripts.AttackCompo;
using SB.Scripts.Fleet.Effects;
using SB.Scripts.Projectiles;
using UnityEngine;

namespace SB.Scripts.Commander
{
    public partial class CommanderSkillManager
    {
        internal static CommanderSkillManager PassiveManager { get; private set; }
        internal int PassiveBattleVersion { get; private set; }
        internal event Action<CommanderSkillType> PassiveTriggered;

        private sealed class PassiveShield
        {
            public Ship Ship;
            public int Generation;
            public EntityHealth Health;
            public FleetIroncladShield Visual;
        }

        private readonly int[] passiveCounts = new int[PlayerFleetLoadout.SlotCount];
        private readonly float[] passiveReadyAt = new float[PlayerFleetLoadout.SlotCount];
        private readonly List<PassiveShield> passiveShields = new();
        private readonly Dictionary<Enemy, (int Generation, float MarkExpiry, float ReadyAt)> passiveMarks = new();
        private readonly System.Random passiveLightningRandom = new();
        private Transform passiveVisualRoot;
        private FrostHullArmor frostArmor;

        private void SyncFrostArmor()
        {
            int index = FindLivingCaptainIndex(CommanderSkillType.Frost);
            Ship ship = index >= 0 ? battleCaptains[index] : null;
            if (frostArmor != null && frostArmor.Ship == ship && frostArmor.IsCurrent) return;

            ClearFrostArmor();
            if (ship == null || battleFruits[index] is not FrostSkillData data) return;
            var receiver = ship.GetCompo<FleetEffectReceiver>();
            if (receiver == null) return;

            frostArmor = new FrostHullArmor(ship, receiver, data, transform, focusPresentation);
        }

        private void TickFrostArmor()
        {
            if (frostArmor == null) return;
            if (frostArmor.IsCurrent)
                frostArmor.Tick();
            else
                ClearFrostArmor();
        }

        private void ClearFrostArmor()
        {
            frostArmor?.Dispose();
            frostArmor = null;
        }

        private int FindPassiveCaptain(Ship ship, CommanderSkillType type)
        {
            if (!_isBattleRunning || !IsPassiveTarget(ship, ship != null ? ship.SpawnGeneration : -1)) return -1;
            for (int i = 0; i < battleCaptains.Length; i++)
                if (battleCaptains[i] == ship && battleFruits[i]?.SkillType == type) return i;
            return -1;
        }

        private static bool IsPassiveTarget(Ship ship, int generation) =>
            ship != null && ship.isActiveAndEnabled && !ship.IsDead && ship.SpawnGeneration == generation &&
            ship is not Enemy { IsProtectedByUndertow: true };

        internal int GetPassiveCharge(CommanderSkillType type)
        {
            int index = FindLivingCaptainIndex(type);
            return index >= 0 ? passiveCounts[index] : 0;
        }

        internal void NotifyPassiveTriggered(CommanderSkillType type) => PassiveTriggered?.Invoke(type);

        internal void OnPassiveShotFired(Ship source, ShipCombatStatCompo stats)
        {
            int quickfire = FindPassiveCaptain(source, CommanderSkillType.FleetQuickfire);
            if (quickfire < 0 || stats == null) return;

            int shots = ++passiveCounts[quickfire];
            stats.SetPassiveAttackSpeedMultiplier(1f + shots * CaptainFruitPassive.QuickfireSpeedPerShot);
            NotifyPassiveTriggered(CommanderSkillType.FleetQuickfire);
        }

        internal void OnPassiveShotHit(ProjectileLaunchData shot, Ship victim, Vector3 impact, float damage)
        {
            if (!IsPassiveTarget(shot.Source, shot.SourceSpawnGeneration) || victim is not Enemy enemy ||
                enemy.SpawnGeneration != shot.TargetSpawnGeneration) return;

            if (enemy.IsDead) return;
            int lightning = FindPassiveCaptain(shot.Source, CommanderSkillType.LightningStrike);
            if (lightning >= 0 && battleFruits[lightning] is LightningStrikeSkillData lightningData &&
                passiveLightningRandom.NextDouble() < CaptainFruitPassive.LightningChance)
                StartCoroutine(PassiveLightning(enemy, lightningData, shot.Damage * CaptainFruitPassive.LightningDamageRatio));

            int fire = FindPassiveCaptain(shot.Source, CommanderSkillType.FireArrowRain);
            if (fire >= 0 && Time.time >= passiveReadyAt[fire] && battleFruits[fire] is FireArrowRainSkillData fireData)
            {
                passiveReadyAt[fire] = Time.time + CaptainFruitPassive.BurnCooldown;
                StartCoroutine(PassiveBurn(enemy, impact, damage * CaptainFruitPassive.BurnRatio, fireData));
            }

            int charm = FindPassiveCaptain(shot.Source, CommanderSkillType.PetrifyingCharm);
            if (shot.Source.myShipData.ShipType is ShipType.MainShip or ShipType.EscortShip &&
                TryConsumePassiveMark(enemy))
                return;

            if (charm >= 0 && battleFruits[charm] is PetrifyingCharmSkillData charmData &&
                enemy != _battleSpawnData.Boss && enemy is not SB.Scripts.Boss.Kraken.KrakenPartEnemy &&
                enemy is not SeaCreatureEnemy { IsInterceptionOnly: true })
                MarkPassiveTarget(enemy, charmData);
        }

        private void OnPassiveCaptainDamaged(DamageAppliedEvent evt)
        {
            if (evt.IsFatal || evt.Target is not Ship ship) return;
            if (_isBattleRunning && frostArmor != null && frostArmor.Ship == ship && frostArmor.IsCurrent &&
                frostArmor.PlayImpact(evt.HitPosition))
                NotifyPassiveTriggered(CommanderSkillType.Frost);

            int index = FindPassiveCaptain(ship, CommanderSkillType.FleetIronclad);
            if (index < 0 || Time.time < passiveReadyAt[index] ||
                ++passiveCounts[index] < CaptainFruitPassive.ShieldHits ||
                battleFruits[index] is not FleetIroncladSkillData data) return;

            passiveCounts[index] = 0;
            passiveReadyAt[index] = Time.time + CaptainFruitPassive.ShieldCooldown;
            EntityHealth health = ship.GetCompo<EntityHealth>();
            if (health == null) return;
            health.SetBarrier(health.MaxHealth * CaptainFruitPassive.ShieldRatio, CaptainFruitPassive.ShieldDuration);
            NotifyPassiveTriggered(CommanderSkillType.FleetIronclad);
            var body = ship.GetCompo<EntityAnimator>()?.RuntimeAnimator?.GetComponent<SpriteRenderer>();
            FleetIroncladShield visual = null;
            if (data.ShieldPrefab != null && body != null)
            {
                visual = Instantiate(data.ShieldPrefab, ship.transform, false);
                visual.Bind(ship, body, data, health);
                focusPresentation?.IncludeCombatantEffect(visual.Renderer);
                focusPresentation?.IncludeCombatantEffect(visual.MoteRenderer);
            }
            passiveShields.Add(new PassiveShield { Ship = ship, Generation = ship.SpawnGeneration, Health = health, Visual = visual });
        }

        private void UpdatePassiveShields()
        {
            for (int i = passiveShields.Count - 1; i >= 0; i--)
            {
                PassiveShield shield = passiveShields[i];
                if (IsPassiveTarget(shield.Ship, shield.Generation) && shield.Health != null && shield.Health.Barrier > 0f)
                    continue;
                if (shield.Visual != null) shield.Visual.Close();
                passiveShields.RemoveAt(i);
            }
        }

        private void MarkPassiveTarget(Enemy enemy, PetrifyingCharmSkillData data)
        {
            if (passiveMarks.TryGetValue(enemy, out var mark) && mark.Generation == enemy.SpawnGeneration &&
                (Time.time < mark.ReadyAt || Time.time < mark.MarkExpiry)) return;
            passiveMarks[enemy] = (enemy.SpawnGeneration, Time.time + CaptainFruitPassive.MarkDuration, 0f);
            if (data.HeartSprite != null)
                StartCoroutine(PassiveMarkVisual(enemy, data.HeartSprite));
        }

        private bool TryConsumePassiveMark(Enemy enemy)
        {
            if (!_isBattleRunning || !passiveMarks.TryGetValue(enemy, out var mark) ||
                mark.Generation != enemy.SpawnGeneration || Time.time >= mark.MarkExpiry) return false;

            int index = FindLivingCaptainIndex(CommanderSkillType.PetrifyingCharm);
            if (index < 0 || battleFruits[index] is not PetrifyingCharmSkillData data) return false;
            passiveMarks[enemy] = (mark.Generation, 0f, Time.time + CaptainFruitPassive.FreezeCooldown);
            StartCoroutine(PassivePetrification(enemy, data));
            NotifyPassiveTriggered(CommanderSkillType.PetrifyingCharm);
            return true;
        }

        private void ClearPassiveBattle()
        {
            frostArmor?.SetCombatActive(false);
            PassiveBattleVersion++;
            for (int i = 0; i < battleCaptains.Length; i++)
                if (passiveCounts[i] > 0 && battleFruits[i]?.SkillType == CommanderSkillType.FleetQuickfire &&
                    battleCaptains[i] != null)
                    battleCaptains[i].GetCompo<ShipCombatStatCompo>()?.SetPassiveAttackSpeedMultiplier(1f);

            Array.Clear(passiveCounts, 0, passiveCounts.Length);
            Array.Clear(passiveReadyAt, 0, passiveReadyAt.Length);
            foreach (var entry in passiveMarks)
                if (entry.Key != null && entry.Key.SpawnGeneration == entry.Value.Generation &&
                    entry.Key.PassiveFreezeUntil > 0f)
                    entry.Key.ClearPassivePetrification();
            passiveMarks.Clear();
            foreach (PassiveShield shield in passiveShields)
            {
                if (shield.Ship != null && shield.Ship.SpawnGeneration == shield.Generation && shield.Health != null)
                    shield.Health.SetBarrier(0f, 0f);
                if (shield.Visual != null) shield.Visual.Close();
            }
            passiveShields.Clear();
            if (passiveVisualRoot != null) Destroy(passiveVisualRoot.gameObject);
            passiveVisualRoot = null;
        }

        private static Vector3 PassiveHitPoint(Ship ship) =>
            ship.GetCompo<ShipProjectileAnchorCompo>()?.HitPosition ?? ship.transform.position;
    }
}

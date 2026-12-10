using System.Collections.Generic;
using SB.Core;
using SB.Scripts.Projectiles;
using UnityEngine;

namespace SB.Scripts.Fleet
{
    internal sealed class ConstellationBattle
    {
        private sealed class FocusFire
        {
            public readonly HashSet<Ship> Attackers = new();
            public float WindowEnd;
            public float BonusEnd;
        }

        private readonly ConstellationCollection collection;
        private readonly Dictionary<Ship, int> allies = new();
        private readonly Dictionary<(Ship Target, int Generation), FocusFire> marks = new();
        private readonly HashSet<Ship> countershots = new();
        private readonly List<(Ship Ship, EntityHealth Health)> frontLine = new();
        private float nextShieldTime;

        internal static ConstellationBattle Current { get; private set; }
        public Constellation? Active { get; private set; }
        internal Constellation? SkyConstellation => Active ?? collection.Equipped;
        public float LastActivation { get; private set; } = float.NegativeInfinity;

        public ConstellationBattle(ConstellationCollection collection)
        {
            this.collection = collection;
            Current = this;
        }

        public void Begin(BattleSpawnData battle)
        {
            End();
            Active = collection.Equipped;
            if (!Active.HasValue) return;
            Register(battle.MainShip);
            foreach (Ship ship in battle.EscortShips)
            {
                Register(ship);
                if (Active == Constellation.Taurus && ship != null && ship.myShipData.SpawnSlot.x == 2 &&
                    ship.GetCompo<EntityHealth>() is EntityHealth health)
                    frontLine.Add((ship, health));
            }
            nextShieldTime = Time.time + 8f;
        }

        public void End()
        {
            Active = null;
            LastActivation = float.NegativeInfinity;
            allies.Clear();
            marks.Clear();
            countershots.Clear();
            frontLine.Clear();
        }

        public void Dispose()
        {
            End();
            if (Current == this) Current = null;
        }

        private void Register(Ship ship)
        {
            if (ship != null) allies[ship] = ship.SpawnGeneration;
        }

        private bool IsAlly(Ship ship, int generation) =>
            ship != null && !ship.IsDead && ship.isActiveAndEnabled && ship.SpawnGeneration == generation &&
            allies.TryGetValue(ship, out int registered) && registered == generation;

        public void Tick()
        {
            if (Active != Constellation.Taurus || Time.time < nextShieldTime) return;
            nextShieldTime = Time.time + 8f;
            foreach (var entry in frontLine)
            {
                if (entry.Ship == null || !IsAlly(entry.Ship, entry.Ship.SpawnGeneration) || entry.Health.Barrier > 0f) continue;
                entry.Health.SetBarrier(entry.Health.MaxHealth * 0.12f, 4f);
                LastActivation = Time.time;
            }
        }

        public float ModifyHit(ProjectileLaunchData shot, Ship target, float damage)
        {
            if (target is not Enemy || target.IsDead || target.IsInvincible ||
                !IsAlly(shot.Source, shot.SourceSpawnGeneration))
                return damage;

            if (Active == Constellation.Sagittarius && countershots.Remove(shot.Source))
            {
                LastActivation = Time.time;
                return damage * 1.3f;
            }
            return Active == Constellation.Leo && marks.TryGetValue((target, target.SpawnGeneration), out FocusFire mark) &&
                Time.time < mark.BonusEnd ? damage * 1.15f : damage;
        }

        public void RecordHit(ProjectileLaunchData shot, Ship target)
        {
            if (Active != Constellation.Leo || target is not Enemy || target.IsDead ||
                !IsAlly(shot.Source, shot.SourceSpawnGeneration)) return;
            var key = (target, target.SpawnGeneration);
            if (!marks.TryGetValue(key, out FocusFire mark))
                marks.Add(key, mark = new FocusFire());
            if (Time.time < mark.BonusEnd) return;
            if (Time.time >= mark.WindowEnd)
            {
                mark.Attackers.Clear();
                mark.WindowEnd = Time.time + 3f;
            }
            mark.Attackers.Add(shot.Source);
            if (mark.Attackers.Count < 3) return;

            mark.BonusEnd = Time.time + 5f;
            LastActivation = Time.time;
        }

        public void RecordInterception(Ship ship, int generation)
        {
            if (Active == Constellation.Sagittarius && IsAlly(ship, generation) && countershots.Add(ship))
                LastActivation = Time.time;
        }
    }
}

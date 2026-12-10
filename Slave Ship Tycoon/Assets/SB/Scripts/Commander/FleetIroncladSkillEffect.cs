using System.Collections.Generic;
using SB.Core;
using SB.Scripts.Fleet.Effects;
using UnityEngine;

namespace SB.Scripts.Commander
{
    internal sealed class FleetIroncladSkillEffect : ICommanderSkillEffect
    {
        private readonly struct Recipient
        {
            public readonly Ship Ship;
            public readonly int Generation;
            public readonly FleetEffectReceiver Receiver;
            public readonly FleetIroncladShield Shield;

            public Recipient(Ship ship, FleetEffectReceiver receiver, FleetIroncladShield shield)
            {
                Ship = ship;
                Generation = ship.SpawnGeneration;
                Receiver = receiver;
                Shield = shield;
            }

            public bool IsSameSpawn => Ship != null && Ship.SpawnGeneration == Generation;
        }

        private readonly FleetIroncladSkillData data;
        private readonly List<Recipient> recipients = new();

        public FleetIroncladSkillEffect(FleetIroncladSkillData data) => this.data = data;

        public bool CanActivate(BattleSpawnData battle)
        {
            if (CanReceive(battle.MainShip)) return true;
            foreach (Ship ship in battle.EscortShips)
                if (CanReceive(ship)) return true;
            return false;
        }

        public float Activate(BattleSpawnData battle, CommanderSkillFocusPresentation focusPresentation, Ship caster)
        {
            if (data.ShieldPrefab != null)
                focusPresentation?.BeginTimed(battle, data.ShieldPrefab.AppearSeconds);
            Apply(battle.MainShip, focusPresentation);
            foreach (Ship ship in battle.EscortShips)
                Apply(ship, focusPresentation);
            return data.Duration;
        }

        private void Apply(Ship ship, CommanderSkillFocusPresentation focusPresentation)
        {
            if (!CanReceive(ship)) return;
            var receiver = ship.GetCompo<FleetEffectReceiver>();
            receiver.SetCommanderDamageMultiplier(data.IncomingDamageMultiplier);
            var body = ship.GetCompo<EntityAnimator>()?.RuntimeAnimator?.GetComponent<SpriteRenderer>();
            FleetIroncladShield shield = null;
            if (data.ShieldPrefab != null && body != null)
            {
                shield = Object.Instantiate(data.ShieldPrefab, ship.transform, false);
                shield.Bind(ship, body, data);
                focusPresentation?.IncludeCombatantEffect(shield.Renderer);
                focusPresentation?.IncludeCombatantEffect(shield.MoteRenderer);
            }
            recipients.Add(new Recipient(ship, receiver, shield));
        }

        public void Tick(float deltaTime)
        {
            for (int i = recipients.Count - 1; i >= 0; i--)
            {
                Recipient entry = recipients[i];
                if (entry.IsSameSpawn && IsLiving(entry.Ship)) continue;
                Release(entry);
                recipients.RemoveAt(i);
            }
        }

        public void Deactivate()
        {
            foreach (Recipient entry in recipients) Release(entry);
            recipients.Clear();
        }

        private static void Release(Recipient entry)
        {
            if (entry.IsSameSpawn && entry.Receiver != null)
                entry.Receiver.SetCommanderDamageMultiplier(1f);
            if (entry.Shield != null) entry.Shield.Close();
        }

        private static bool IsLiving(Ship ship) => ship != null && ship.isActiveAndEnabled && !ship.IsDead;
        private static bool CanReceive(Ship ship) => IsLiving(ship) && ship.GetCompo<FleetEffectReceiver>() != null;
    }
}

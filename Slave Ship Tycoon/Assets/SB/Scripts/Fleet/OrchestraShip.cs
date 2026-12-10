using System;
using System.Collections.Generic;
using SB.Core.EventBus;
using UnityEngine;

namespace SB.Scripts.Fleet
{
    public sealed class OrchestraShip : MonoBehaviour
    {
        [SerializeField] private Ship ship;

        private IReadOnlyList<Ship> escorts = Array.Empty<Ship>();

        private bool finishedPhrase;
        private int phraseGeneration;

        public bool HasOrchestraSynergy
        {
            get
            {
                if (!IsActiveMember(ship)) return false;

                Vector2Int slot = ship.myShipData.SpawnSlot;
                if (slot.x < 0 || slot.x >= PlayerFleetLoadout.ColumnCount ||
                    slot.y < 0 || slot.y >= PlayerFleetLoadout.RowCount) return false;

                int occupiedRows = 0;
                foreach (Ship escort in escorts)
                    if (TryGetColumnMember(escort, out _))
                        occupiedRows |= 1 << escort.myShipData.SpawnSlot.y;

                return occupiedRows == (1 << PlayerFleetLoadout.RowCount) - 1;
            }
        }

        internal bool FinishPhrase()
        {
            if (!HasOrchestraSynergy)
            {
                finishedPhrase = false;
                return false;
            }

            if (!HasFinishedPartner())
            {
                finishedPhrase = true;
                phraseGeneration = ship.SpawnGeneration;
                return false;
            }

            foreach (Ship escort in escorts)
                if (TryGetColumnMember(escort, out var member))
                    member.finishedPhrase = false;
            return true;
        }

        private bool HasFinishedPartner()
        {
            int row = ship.myShipData.SpawnSlot.y;
            foreach (Ship escort in escorts)
                if (TryGetColumnMember(escort, out var member) && escort.myShipData.SpawnSlot.y != row &&
                    member.finishedPhrase && member.phraseGeneration == escort.SpawnGeneration)
                    return true;

            return false;
        }

        private bool TryGetColumnMember(Ship escort, out OrchestraShip member)
        {
            member = null;
            if (!IsActiveMember(escort)) return false;
            Vector2Int slot = escort.myShipData.SpawnSlot;
            return slot.x == ship.myShipData.SpawnSlot.x && slot.y >= 0 && slot.y < PlayerFleetLoadout.RowCount &&
                escort.TryGetComponent(out member) && member.isActiveAndEnabled;
        }

        private static bool IsActiveMember(Ship candidate) =>
            candidate != null && candidate.isActiveAndEnabled && !candidate.IsDead;

        private void OnEnable()
        {
            Bus<BattleStartEvent>.OnEvent += BeginBattle;
            Bus<StageBattleEndedEvent>.OnEvent += EndBattle;
        }

        private void OnDisable()
        {
            Bus<BattleStartEvent>.OnEvent -= BeginBattle;
            Bus<StageBattleEndedEvent>.OnEvent -= EndBattle;
            ResetBattle();
        }

        private void BeginBattle(BattleStartEvent evt)
        {
            finishedPhrase = false;
            escorts = evt.BattleSpawnData.EscortShips;
        }

        private void EndBattle(StageBattleEndedEvent evt) => ResetBattle();

        private void ResetBattle()
        {
            finishedPhrase = false;
            escorts = Array.Empty<Ship>();
        }
    }
}

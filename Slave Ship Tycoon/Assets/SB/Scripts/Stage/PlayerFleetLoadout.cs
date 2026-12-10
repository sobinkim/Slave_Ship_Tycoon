using System;
using UnityEngine;

namespace SB.Scripts
{
    [CreateAssetMenu(fileName = "PlayerFleetLoadout", menuName = "SB/Stage/Player Fleet Loadout")]
    public class PlayerFleetLoadout : ScriptableObject
    {
        public const int RowCount = 3;
        public const int ColumnCount = 3;
        public const int SlotCount = RowCount * ColumnCount;

        // Append the rear-center slot so existing formations keep their slot indices.
        private static readonly Vector2Int[] EscortSlotCoordinates =
        {
            new Vector2Int(1, 0), new Vector2Int(2, 0),
            new Vector2Int(1, 1), new Vector2Int(2, 1),
            new Vector2Int(1, 2), new Vector2Int(2, 2),
            new Vector2Int(0, 0), new Vector2Int(0, 2), new Vector2Int(0, 1)
        };

        [SerializeField, Tooltip("1~6: 중열·전열 3행. 7: 후열 위. 8: 후열 아래. 9: 후열 가운데.")]
        private Ship[] escortShipPrefabs = new Ship[SlotCount];
        private EscortDeployment[] deployments;

        // Two copies of the same prefab may have different live ship states.
        internal sealed class EscortDeployment
        {
            internal bool StartsAtPartialHealth { get; }

            internal EscortDeployment(bool startsAtPartialHealth)
            {
                StartsAtPartialHealth = startsAtPartialHealth;
            }
        }

        public bool HasEscorts
        {
            get
            {
                EnsureSlotCount();
                foreach (Ship escort in escortShipPrefabs)
                    if (escort != null) return true;
                return false;
            }
        }

        public int EscortSlotCount => SlotCount;
        public int Version { get; private set; }

        public static Vector2Int GetEscortSlotCoordinates(int index)
        {
            ValidateSlotIndex(index);
            return EscortSlotCoordinates[index];
        }

        public static int GetEscortSlotIndex(int column, int row)
        {
            var coordinates = new Vector2Int(column, row);
            for (int i = 0; i < EscortSlotCoordinates.Length; i++)
                if (EscortSlotCoordinates[i] == coordinates) return i;
            return -1;
        }

        public static string GetColumnLabel(int column) => column switch
        {
            0 => "후열", 1 => "중열", 2 => "전열", _ => string.Empty
        };

        public static string GetFormationPositionLabel(int slotIndex)
        {
            Vector2Int slot = GetEscortSlotCoordinates(slotIndex);
            return $"{slot.y + 1}행 {GetColumnLabel(slot.x)}";
        }

        public Ship GetEscortAt(int index)
        {
            ValidateSlotIndex(index);
            EnsureSlotCount();

            return escortShipPrefabs[index];
        }

        public void SetEscortAt(int index, Ship escortShipPrefab)
        {
            SetEscortAt(index, escortShipPrefab, false);
        }

        internal EscortDeployment GetDeploymentAt(int index)
        {
            EnsureDeployments();
            return deployments[index];
        }

        internal void SetEscortAt(int index, Ship escortShipPrefab, bool newlyPlaced)
        {
            ValidateSlotIndex(index);
            EnsureDeployments();

            if (escortShipPrefabs[index] == escortShipPrefab && !newlyPlaced)
                return;

            escortShipPrefabs[index] = escortShipPrefab;
            deployments[index] = escortShipPrefab != null ? new EscortDeployment(newlyPlaced) : null;
            Version++;
        }

        public void RemoveEscortAt(int index)
        {
            SetEscortAt(index, null);
        }

        public void SwapEscorts(int firstIndex, int secondIndex)
        {
            ValidateSlotIndex(firstIndex);
            ValidateSlotIndex(secondIndex);
            EnsureDeployments();

            if (firstIndex == secondIndex || (deployments[firstIndex] == null && deployments[secondIndex] == null))
                return;

            (escortShipPrefabs[firstIndex], escortShipPrefabs[secondIndex]) =
                (escortShipPrefabs[secondIndex], escortShipPrefabs[firstIndex]);
            (deployments[firstIndex], deployments[secondIndex]) = (deployments[secondIndex], deployments[firstIndex]);
            Version++;
        }

        private void EnsureDeployments()
        {
            if (deployments != null)
                return;

            EnsureSlotCount();
            deployments = new EscortDeployment[SlotCount];
            for (int i = 0; i < SlotCount; i++)
                if (escortShipPrefabs[i] != null) deployments[i] = new EscortDeployment(false);
        }

        private void OnValidate()
        {
            EnsureSlotCount();
        }

        private void EnsureSlotCount()
        {
            if (escortShipPrefabs != null && escortShipPrefabs.Length == SlotCount)
                return;

            Ship[] resizedSlots = new Ship[SlotCount];

            if (escortShipPrefabs != null)
            {
                int copyCount = Mathf.Min(escortShipPrefabs.Length, SlotCount);
                Array.Copy(escortShipPrefabs, resizedSlots, copyCount);
            }

            escortShipPrefabs = resizedSlots;
        }

        private static void ValidateSlotIndex(int index)
        {
            if (index < 0 || index >= SlotCount)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(index),
                    index,
                    $"Escort slot index must be between 0 and {SlotCount - 1}.");
            }
        }
    }
}

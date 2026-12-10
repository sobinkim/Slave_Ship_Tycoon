using UnityEngine;

namespace SB.Scripts.Boss.Kraken
{
    // Physical positions are independent of formation slots used by targeting.
    public sealed class KrakenSpawnPoints : MonoBehaviour
    {
        [SerializeField] private Transform[] points = new Transform[StageEnemyLayout.SlotCount];

        public Transform GetPoint(int slotIndex)
        {
            return points != null && slotIndex >= 0 && slotIndex < points.Length
                ? points[slotIndex] : null;
        }
    }
}

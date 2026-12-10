using SB.Core;
using UnityEngine;

namespace SB.Scripts.Boss.Kraken
{
    public sealed class KrakenChainArmor : MonoBehaviour, IIncomingDamageModifier
    {
        [SerializeField, Range(.1f, 1f)] private float incomingDamageMultiplier = .65f;
        public float ModifyIncomingDamage(float incomingDamage) => incomingDamage * incomingDamageMultiplier;
    }
}

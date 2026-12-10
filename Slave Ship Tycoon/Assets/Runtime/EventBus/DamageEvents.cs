using UnityEngine;

namespace SB.Core.EventBus
{
    public readonly struct DamageAppliedEvent : IEvent
    {
        public readonly int Damage;
        public readonly Vector3 HitPosition;
        public readonly bool IsCritical;
        public readonly Entity Target;
        public readonly bool IsFatal;

        public DamageAppliedEvent(int damage, Vector3 hitPosition, bool isCritical,
            Entity target = null, bool isFatal = false)
        {
            Damage = damage;
            HitPosition = hitPosition;
            IsCritical = isCritical;
            Target = target;
            IsFatal = isFatal;
        }
    }
}

using SB.Core.EventBus;

namespace SB.Scripts.AttackCompo
{
    public enum AttackImpactType
    {
        None,
        HeavyImpact,
        Explosion
    }

    internal static class AttackImpactFeedback
    {
        public static void ReportHit(AttackImpactType type)
        {
            switch (type)
            {
                case AttackImpactType.HeavyImpact:
                    Bus<CameraShakeRequestedEvent>.Raise(new CameraShakeRequestedEvent(0.08f, 0.20f));
                    break;
                case AttackImpactType.Explosion:
                    Bus<CameraShakeRequestedEvent>.Raise(new CameraShakeRequestedEvent(0.075f, 0.21f));
                    break;
            }
        }
    }
}

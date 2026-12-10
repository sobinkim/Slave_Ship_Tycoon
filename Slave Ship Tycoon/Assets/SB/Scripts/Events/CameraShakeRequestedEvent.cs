namespace SB.Core.EventBus
{
    public enum CameraShakeMotion
    {
        Random,
        VerticalKick,
        Heartbeat,
        DownwardKick
    }

    public readonly struct CameraShakeRequestedEvent : IEvent
    {
        public readonly float DistanceUnits;
        public readonly float DurationSeconds;
        public readonly bool Restart;
        public readonly CameraShakeMotion Motion;

        public CameraShakeRequestedEvent(float distanceUnits, float durationSeconds, bool restart = false,
            bool verticalKick = false)
            : this(distanceUnits, durationSeconds,
                verticalKick ? CameraShakeMotion.VerticalKick : CameraShakeMotion.Random, restart)
        {
        }

        public CameraShakeRequestedEvent(float distanceUnits, float durationSeconds, CameraShakeMotion motion,
            bool restart = false)
        {
            DistanceUnits = distanceUnits;
            DurationSeconds = durationSeconds;
            Restart = restart;
            Motion = motion;
        }
    }
}

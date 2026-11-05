namespace SB.Core.EventBus
{
    public readonly struct PlayerProgressionChangedEvent : IEvent
    {
        public readonly int Level;
        public readonly long Experience;
        public readonly long RequiredExperience;
        public readonly int AvailablePoints;
        public readonly int LevelsGained;

        public PlayerProgressionChangedEvent(int level, long experience, long requiredExperience, int availablePoints, int levelsGained)
        {
            Level = level;
            Experience = experience;
            RequiredExperience = requiredExperience;
            AvailablePoints = availablePoints;
            LevelsGained = levelsGained;
        }
    }
}

using SB.Scripts.Commander;

namespace SB.Core.EventBus
{
    public readonly struct CommanderSkillStateChangedEvent : IEvent
    {
        public readonly CommanderSkillType SkillType;

        public CommanderSkillStateChangedEvent(CommanderSkillType skillType)
        {
            SkillType = skillType;
        }
    }

    public readonly struct CommanderSkillUsedEvent : IEvent
    {
        public readonly CommanderSkillType SkillType;

        public CommanderSkillUsedEvent(CommanderSkillType skillType)
        {
            SkillType = skillType;
        }
    }

    public readonly struct CommanderSkillLoadoutChangedEvent : IEvent
    {
    }

    public readonly struct CommanderSkillSettingsRequestedEvent : IEvent
    {
    }
}

namespace SB.Scripts.Commander
{
    internal interface ICommanderSkillEffect
    {
        bool CanActivate(BattleSpawnData battleSpawnData);
        float Activate(BattleSpawnData battleSpawnData, CommanderSkillFocusPresentation focusPresentation, Ship caster);
        float? RemainingEffectDuration => null;
        void Tick(float deltaTime);
        void Deactivate();
        void Expire() => Deactivate();
    }
}

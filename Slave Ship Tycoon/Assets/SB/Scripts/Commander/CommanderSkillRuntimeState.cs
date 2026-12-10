namespace SB.Scripts.Commander
{
    public sealed class CommanderSkillRuntimeState
    {
        private const float ReadyHoldSeconds = 0.8f;

        public CommanderSkillData SkillData { get; }
        public float RemainingCooldown { get; private set; }
        public float RemainingDuration { get; private set; }
        public bool IsActive => RemainingDuration > 0f;
        public bool IsCasting { get; private set; }
        public float ReadyProgress { get; private set; }
        internal bool IsReadyToCast { get; private set; }
        public bool ShowReadyBrightness { get; private set; }
        internal float CastReadyTime { get; private set; }

        public CommanderSkillRuntimeState(CommanderSkillData skillData)
        {
            SkillData = skillData;
        }

        internal void StartCast(float readyTime)
        {
            UpdateReadiness(false, 0f);
            RemainingCooldown = SkillData.Cooldown;
            IsCasting = true;
            CastReadyTime = readyTime;
        }

        internal void UpdateReadiness(bool eligible, float deltaTime)
        {
            ReadyProgress = eligible && ShowReadyBrightness
                ? UnityEngine.Mathf.MoveTowards(ReadyProgress, 1f, deltaTime / ReadyHoldSeconds)
                : 0f;
            IsReadyToCast = ReadyProgress >= 1f;
            ShowReadyBrightness = eligible;
        }

        public void StartSkill(float duration)
        {
            IsCasting = false;
            RemainingDuration = duration;
        }

        public void Tick(float deltaTime)
        {
            Tick(deltaTime, null);
        }

        internal void Tick(float deltaTime, float? remainingEffectDuration)
        {
            if (RemainingCooldown > 0f)
                RemainingCooldown = UnityEngine.Mathf.Max(0f, RemainingCooldown - deltaTime);

            RemainingDuration = remainingEffectDuration ?? UnityEngine.Mathf.Max(0f, RemainingDuration - deltaTime);
        }

        public void StopSkill()
        {
            IsCasting = false;
            RemainingDuration = 0f;
        }

        public void SetRemainingCooldown(float remainingCooldown)
        {
            RemainingCooldown = UnityEngine.Mathf.Clamp(
                remainingCooldown,
                0f,
                SkillData.Cooldown);
        }
    }
}

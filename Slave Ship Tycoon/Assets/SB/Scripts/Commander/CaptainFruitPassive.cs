namespace SB.Scripts.Commander
{
    internal static class CaptainFruitPassive
    {
        internal const float LightningChance = 0.15f, LightningDamageRatio = 0.60f;
        internal const float QuickfireSpeedPerShot = 0.05f;
        internal const int ShieldHits = 3;
        internal const float ShieldRatio = 0.12f, ShieldDuration = 4f, ShieldCooldown = 8f;
        internal const float BurnRatio = 0.40f, BurnDuration = 3f, BurnCooldown = 5f;
        internal const float FreezeDuration = 0.4f, FreezeCooldown = 6f, MarkDuration = 8f;

        internal static string RecommendedShip(CommanderSkillType type) => type switch
        {
            CommanderSkillType.LightningStrike => "명중률이 높은 포격선",
            CommanderSkillType.FleetQuickfire => "발사 주기가 짧은 연사선",
            CommanderSkillType.FleetIronclad => "피격이 잦은 전열 방어선",
            CommanderSkillType.FireArrowRain => "한 발이 강한 중포격선",
            CommanderSkillType.PetrifyingCharm => "위험한 적을 먼저 조준할 수 있는 함선",
            CommanderSkillType.Frost => "피격이 잦은 전열 방어선",
            _ => string.Empty
        };

        internal static (string Name, string Description) Get(CommanderSkillData skill) => skill switch
        {
            FrostSkillData frost => ("얼음 장갑",
                $"전투 중 장착 함선에 얼음 장갑이 형성됩니다. 받는 피해가 {frost.ArmorDamageReduction * 100f:0.#}% 감소하고, 장착 함선의 공격 속도가 {frost.ArmorAttackSpeedReduction * 100f:0.#}% 감소합니다."),
            _ => GetByType(skill.SkillType)
        };

        private static (string Name, string Description) GetByType(CommanderSkillType type) => type switch
        {
            CommanderSkillType.LightningStrike => ("추가 낙뢰", $"기본 공격으로 피해를 준 적이 살아 있으면 {LightningChance * 100f:0}% 확률로 낙뢰를 떨어뜨려 공격력의 {LightningDamageRatio * 100f:0}%만큼 추가 피해를 줍니다."),
            CommanderSkillType.FleetQuickfire => ("가속 포격", $"장착 함선이 탄을 발사할 때마다 공격 속도가 {QuickfireSpeedPerShot * 100f:0}%씩 증가합니다. 지원탄도 포함되며 전투가 끝나면 초기화됩니다."),
            CommanderSkillType.FleetIronclad => ("반응 장갑", $"피해를 {ShieldHits}번 받으면 {ShieldDuration:0.#}초 동안 최대 체력의 {ShieldRatio * 100f:0}%만큼 보호막을 얻습니다. 재사용 {ShieldCooldown:0.#}초."),
            CommanderSkillType.FireArrowRain => ("불씨 화살", $"기본 공격 명중 시 불화살이 꽂혀 {BurnDuration:0.#}초에 걸쳐 입힌 피해의 {BurnRatio * 100f:0}%를 추가로 입힙니다. 재사용 {BurnCooldown:0.#}초."),
            CommanderSkillType.PetrifyingCharm => ("순간 석화", $"장착 함선의 기본 공격이 일반 적에게 {MarkDuration:0.#}초간 표식을 남깁니다. 아군 함선의 다음 기본 공격이 그 적에게 피해를 주면 표식이 사라지고 적이 {FreezeDuration:0.#}초간 굳습니다. 같은 적에게 재사용 {FreezeCooldown:0.#}초."),
            _ => (string.Empty, string.Empty)
        };
    }
}

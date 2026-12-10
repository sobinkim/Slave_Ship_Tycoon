using UnityEngine;

namespace SB.Scripts.Commander
{
    public enum CommanderSkillType
    {
        None = 0,
        LightningStrike = 3,
        FleetQuickfire = 4,
        FleetIronclad = 5,
        FireArrowRain = 7,
        PetrifyingCharm = 8,
        Frost = 9,
        Undertow = 10
    }

    public enum CommanderSkillCategory
    {
        Support,
        Attack
    }

    internal enum CommanderFocusEnvironment
    {
        None,
        Sea
    }

    public abstract class CommanderSkillData : ScriptableObject
    {
        [SerializeField] private string _skillId;
        [SerializeField] private string _displayName;
        [SerializeField, TextArea] private string _description;
        [SerializeField] private Sprite _icon;
        [SerializeField] private Sprite _fruitIcon;
        [Header("Fruit offer card")]
        [SerializeField, Tooltip("Optional fruit portrait shown only on the offer card.")]
        private Sprite offerFruitArt;
        [SerializeField, Tooltip("Optional background behind the fruit on its offer card.")]
        private Sprite offerCardBackdrop;
        [SerializeField, Tooltip("Optional effect sprite layered between the backdrop and the fruit.")]
        private Sprite offerCardEffect;
        [SerializeField, Tooltip("Available immediately in the fruit inventory.")]
        private bool _ownedAtStart;
        [SerializeField, Min(0f)] private float _cooldown;
        [SerializeField, Min(0.01f)] private float _duration = 1f;
        [SerializeField, Tooltip("Darken the battle background during the cast and activation.")]
        private bool _useBlackout = true;
        [SerializeField, Tooltip("Environment that stays visible during this skill's casting blackout.")]
        private CommanderFocusEnvironment visibleEnvironment;

        public abstract CommanderSkillType SkillType { get; }
        public abstract CommanderSkillCategory Category { get; }
        public string SkillId => string.IsNullOrWhiteSpace(_skillId) ? SkillType.ToString() : _skillId;
        public string DisplayName => _displayName;
        public string FruitName => SkillType switch
        {
            CommanderSkillType.Undertow => "유령유령",
            CommanderSkillType.LightningStrike => "번쩍번쩍",
            CommanderSkillType.FireArrowRain => "불화살",
            CommanderSkillType.FleetQuickfire => "가속가속",
            CommanderSkillType.FleetIronclad => "단단단단",
            CommanderSkillType.PetrifyingCharm => "매료매료",
            CommanderSkillType.Frost => "얼음얼음",
            _ => DisplayName
        };
        public virtual string Description => _description;
        public Sprite Icon => _icon;
        public Sprite FruitIcon => _fruitIcon != null ? _fruitIcon : _icon;
        public Sprite OfferFruitArt => offerFruitArt != null ? offerFruitArt : FruitIcon;
        public Sprite OfferCardBackdrop => offerCardBackdrop;
        public Sprite OfferCardEffect => offerCardEffect;
        internal bool OwnedAtStart => _ownedAtStart;
        public float Cooldown => _cooldown;
        public float Duration => _duration;
        internal bool UseBlackout => _useBlackout;
        internal CommanderFocusEnvironment VisibleEnvironment => visibleEnvironment;
        internal virtual float CastSeaDesaturation => 0f;

        internal abstract ICommanderSkillEffect CreateEffect();

        protected virtual void OnValidate()
        {
            _cooldown = Mathf.Max(0f, _cooldown);
            _duration = Mathf.Max(0.01f, _duration);
        }
    }
}

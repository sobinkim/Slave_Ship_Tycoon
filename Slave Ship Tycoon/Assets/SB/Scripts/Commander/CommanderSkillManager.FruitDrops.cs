using System.Collections.Generic;
using SB.Core.EventBus;
using SB.Scripts.Reward;
using UnityEngine;

namespace SB.Scripts.Commander
{
    public partial class CommanderSkillManager
    {
        private const string FruitKeyBalance = "SBT.CaptainFruitKeys";
        private const string FruitOfferSaveKey = "SBT.CaptainFruitOffer";
        private const int FruitOfferSize = 3;

        [Header("Captain fruit key drops")]
        [SerializeField, Range(0f, 1f), Tooltip("Chance per eligible enemy spawn.")]
        private float fruitCarrierChance = 0.008f;
        private readonly System.Random fruitRoll = new();

#if UNITY_EDITOR
        private int editorFruitKeyCount = 100;
        private readonly List<CommanderSkillData> editorFruitOffer = new(FruitOfferSize);
#endif

        public int FruitKeyCount
        {
            get
            {
#if UNITY_EDITOR
                if (Application.isPlaying) return editorFruitKeyCount;
#endif
                return Mathf.Max(0, PlayerPrefs.GetInt(FruitKeyBalance));
            }
        }

        internal bool IsTestFruitOffer
        {
            get
            {
#if UNITY_EDITOR
                return Application.isPlaying && !HasUnownedFruit;
#else
                return false;
#endif
            }
        }

        private void SetFruitKeyCount(int count)
        {
#if UNITY_EDITOR
            if (Application.isPlaying)
            {
                editorFruitKeyCount = count;
                return;
            }
#endif
            PlayerPrefs.SetInt(FruitKeyBalance, count);
        }

        public static Sprite FruitKeyIcon => Resources.Load<Sprite>("CaptainFruitKey");

        public bool HasUnownedFruit
        {
            get
            {
                foreach (CommanderSkillData fruit in AvailableSkills)
                    if (CanOfferFruit(fruit) && !OwnsFruit(fruit.SkillType)) return true;
                return false;
            }
        }

        public bool OwnsFruit(CommanderSkillType type)
        {
            if (_skillDatabase == null || !_skillDatabase.TryGetSkill(type, out CommanderSkillData fruit)) return false;
            if (fruit.OwnedAtStart) return true;
            if (_skillLoadout != null)
                foreach (CommanderSkillData starter in _skillLoadout.EquippedSkills)
                    if (starter != null && starter.SkillType == type) return true;

            return PlayerPrefs.GetInt(FruitSaveKey(fruit), 0) == 1;
        }

        private static string FruitSaveKey(CommanderSkillData fruit) => "SBT.CaptainFruit." + fruit.SkillId;

        private static bool CanOfferFruit(CommanderSkillData fruit) =>
            fruit != null && fruit.FruitIcon != null;

        internal bool TryResumeFruitOffer(out IReadOnlyList<CommanderSkillData> cards)
        {
            cards = System.Array.Empty<CommanderSkillData>();
#if UNITY_EDITOR
            if (IsTestFruitOffer)
                return editorFruitOffer.Count > 0 && TryOpenFruitOffer(out cards);
#endif
            return PlayerPrefs.HasKey(FruitOfferSaveKey) && TryOpenFruitOffer(out cards);
        }

        public bool TryOpenFruitOffer(out IReadOnlyList<CommanderSkillData> cards)
        {
#if UNITY_EDITOR
            if (IsTestFruitOffer)
            {
                cards = editorFruitOffer;
                if (FruitKeyCount == 0) return false;
                if (editorFruitOffer.Count == 0)
                {
                    var pool = new List<CommanderSkillData>();
                    foreach (CommanderSkillData fruit in AvailableSkills)
                        if (CanOfferFruit(fruit) && !ContainsFruitType(pool, fruit.SkillType))
                            pool.Add(fruit);
                    FillFruitOffer(editorFruitOffer, pool);
                }
                return editorFruitOffer.Count > 0;
            }
#endif
            var offer = ReadFruitOffer();
            cards = offer;
            if (FruitKeyCount == 0 || !HasUnownedFruit) return false;

            int existingCount = offer.Count;
            if (existingCount == FruitOfferSize && offer.Exists(fruit => !OwnsFruit(fruit.SkillType)))
                return true;
            var newFruits = new List<CommanderSkillData>();
            var ownedFruits = new List<CommanderSkillData>();
            foreach (CommanderSkillData fruit in AvailableSkills)
            {
                if (!CanOfferFruit(fruit) || ContainsFruitType(offer, fruit.SkillType)) continue;
                var pool = OwnsFruit(fruit.SkillType) ? ownedFruits : newFruits;
                if (!ContainsFruitType(pool, fruit.SkillType))
                    pool.Add(fruit);
            }

            // A saved offer can lose its last selectable fruit if it was granted elsewhere.
            if (existingCount == FruitOfferSize)
                offer.RemoveAt(offer.Count - 1);
            FillFruitOffer(offer, newFruits);
            FillFruitOffer(offer, ownedFruits);

            var selectedTypes = new List<int>(offer.Count);
            foreach (CommanderSkillData fruit in offer)
                selectedTypes.Add((int)fruit.SkillType);
            string saveValue = string.Join(",", selectedTypes);
            if (saveValue != PlayerPrefs.GetString(FruitOfferSaveKey))
            {
                PlayerPrefs.SetString(FruitOfferSaveKey, saveValue);
                PlayerPrefs.Save();
            }
            return true;
        }

        private static bool ContainsFruitType(List<CommanderSkillData> fruits, CommanderSkillType type) =>
            fruits.Exists(fruit => fruit.SkillType == type);

        private void FillFruitOffer(List<CommanderSkillData> offer, List<CommanderSkillData> pool)
        {
            while (offer.Count < FruitOfferSize && pool.Count > 0)
            {
                int index = fruitRoll.Next(pool.Count);
                offer.Add(pool[index]);
                pool.RemoveAt(index);
            }
        }

        private List<CommanderSkillData> ReadFruitOffer()
        {
            var offer = new List<CommanderSkillData>(FruitOfferSize);
            if (_skillDatabase == null) return offer;
            foreach (string value in PlayerPrefs.GetString(FruitOfferSaveKey).Split(','))
            {
                if (offer.Count == FruitOfferSize) break;
                if (int.TryParse(value, out int id) &&
                    _skillDatabase.TryGetSkill((CommanderSkillType)id, out CommanderSkillData fruit) &&
                    CanOfferFruit(fruit) && !ContainsFruitType(offer, fruit.SkillType))
                    offer.Add(fruit);
            }
            return offer;
        }

        public bool TrySelectFruit(CommanderSkillType type)
        {
            int keyCount = FruitKeyCount;
            if (keyCount == 0) return false;
#if UNITY_EDITOR
            if (IsTestFruitOffer)
            {
                if (!ContainsFruitType(editorFruitOffer, type)) return false;
                SetFruitKeyCount(keyCount - 1);
                editorFruitOffer.Clear();
                return true;
            }
#endif
            CommanderSkillData selected = ReadFruitOffer().Find(fruit => fruit.SkillType == type);
            if (selected == null || OwnsFruit(type)) return false;

            SetFruitKeyCount(keyCount - 1);
            PlayerPrefs.DeleteKey(FruitOfferSaveKey);
            GrantFruit(selected);
            return true;
        }

        public bool TryAcquireFruit(CommanderSkillType type)
        {
            if (_skillDatabase == null || !_skillDatabase.TryGetSkill(type, out CommanderSkillData fruit) ||
                fruit == null || OwnsFruit(type)) return false;

            GrantFruit(fruit);
            return true;
        }

        private static void GrantFruit(CommanderSkillData fruit)
        {
            PlayerPrefs.SetInt(FruitSaveKey(fruit), 1);
            PlayerPrefs.Save();
            Bus<CommanderSkillLoadoutChangedEvent>.Raise(new CommanderSkillLoadoutChangedEvent());
            Bus<CaptainFruitAcquiredEvent>.Raise(new CaptainFruitAcquiredEvent(fruit));
        }

        private void OnFruitCandidateSpawned(SeaCreatureSpawnedEvent evt)
        {
            if (!evt.Creature.IsInterceptionOnly)
                TryAssignEnemyFruit(evt.Creature);
        }

        private void TryAssignEnemyFruit(Enemy enemy)
        {
            if (enemy == null || !enemy.isActiveAndEnabled || enemy.IsDead ||
                enemy.GetCompo<EnemyRewardDropCompo>() is not { CanCarryFruitKey: true } carrier ||
                fruitRoll.NextDouble() >= fruitCarrierChance || !HasUnownedFruit)
                return;

            carrier.TryCarryFruitKey();
        }

        private void OnFruitCarrierDefeated(EnemyRewardDropRequestedEvent evt)
        {
            if (!evt.DropFruitKey) return;
            SetFruitKeyCount(FruitKeyCount + 1);
            PlayerPrefs.Save();
            Bus<FruitKeyDroppedEvent>.Raise(new FruitKeyDroppedEvent(evt.DropPosition, evt.SurfaceY));
        }
    }
}

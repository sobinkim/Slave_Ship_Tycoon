using System;
using System.Collections.Generic;
using SB.Scripts.Currency;
using UnityEngine;

namespace SB.Scripts.Fleet
{
    internal enum Constellation { Leo, Taurus, Sagittarius }

    internal sealed class ConstellationCollection
    {
        private const string SaveKey = "SB.Constellations.v1";
        public const int StarCount = 5;
        public const int MultiDrawCount = 7;
        public const int DiamondCost = 15;
        public const int SynthesisCost = 5;
        public const int SynthesisFailureChance = 15;
        public const int FocusChance = 60;
        internal const int ObservationIntervalSeconds = 10 * 60;
        private const int ConstellationCount = 3;
        private const int FullChart = (1 << StarCount) - 1;

        [Serializable]
        private sealed class SaveData
        {
            public int equipped = -1;
            public int dust;
            public int fusionStars;
            public int[] charts = new int[ConstellationCount];
            public List<Constellation> inventory = new();
        }

        private readonly SaveData data;
        public IReadOnlyList<Constellation> Inventory => data.inventory;
        public int FusionStars => data.fusionStars;
        public Constellation Focus => ObservationAt(DateTimeOffset.UtcNow.ToUnixTimeSeconds());
        public Constellation? Equipped => data.equipped < 0 ? null : (Constellation)data.equipped;
        public int IncompleteChartCount
        {
            get
            {
                int count = 0;
                for (int i = 0; i < ConstellationCount; i++)
                    if (!IsComplete((Constellation)i)) count++;
                return count;
            }
        }

        public ConstellationCollection()
        {
            string json = PlayerPrefs.GetString(SaveKey);
            var saved = string.IsNullOrEmpty(json) ? new SaveData() : JsonUtility.FromJson<SaveData>(json) ?? new SaveData();
            bool needsMigration = saved.equipped != -1 || Array.IndexOf(saved.charts, FullChart) >= 0 || saved.dust > 0;
            data = CreateSaveSnapshot(saved);
            if (data.dust > 0)
            {
                data.fusionStars += data.dust;
                data.dust = 0;
            }
            if (needsMigration) Save();
        }

        public int Chart(Constellation kind) => data.charts[(int)kind];
        public bool IsComplete(Constellation kind) => Chart(kind) == FullChart;
        public bool IsPlaced(Constellation kind, int slot) => (Chart(kind) & (1 << slot)) != 0;
        public int PlacedCount(Constellation kind)
        {
            int count = 0;
            for (int slot = 0; slot < StarCount; slot++)
                if (IsPlaced(kind, slot)) count++;
            return count;
        }

        public static Constellation Offset(Constellation kind, int direction) =>
            (Constellation)(((int)kind + direction + ConstellationCount) % ConstellationCount);

        internal static Constellation ObservationAt(long unixSeconds) =>
            (Constellation)(unixSeconds / ObservationIntervalSeconds % ConstellationCount);

        internal static int SecondsUntilObservationChanges(long unixSeconds) =>
            ObservationIntervalSeconds - (int)(unixSeconds % ObservationIntervalSeconds);

        public bool TryDraw(CurrencyManager currency, int count, Constellation focus, List<Constellation> results)
        {
            if (count != 1 && count != MultiDrawCount) return false;
            if (!currency.TrySpendCurrency(CurrencyType.Diamond, count * DiamondCost)) return false;

            results.Clear();
            for (int i = 0; i < count; i++)
            {
                Constellation kind = UnityEngine.Random.Range(0, 100) < FocusChance
                    ? focus : Offset(focus, UnityEngine.Random.Range(1, ConstellationCount));
                data.inventory.Add(kind);
                results.Add(kind);
            }
            Save();
            return true;
        }

        public bool TrySynthesize(IReadOnlyList<Constellation?> materials, out Constellation? result)
        {
            result = default;
            if (materials.Count != SynthesisCost) return false;
            int fusionStars = 0;
            var indices = new List<int>(SynthesisCost);
            foreach (Constellation? material in materials)
            {
                if (!material.HasValue)
                {
                    if (++fusionStars > data.fusionStars) return false;
                    continue;
                }
                int index;
                // Equal stars occupy separate inventory entries.
                for (index = 0; index < data.inventory.Count; index++)
                    if (data.inventory[index] == material.Value && !indices.Contains(index)) break;
                if (index == data.inventory.Count) return false;
                indices.Add(index);
            }

            if (UnityEngine.Random.Range(0, 100) >= SynthesisFailureChance)
            {
                int incompleteCharts = IncompleteChartCount;
                bool useAllCharts = incompleteCharts == 0;
                int choice = UnityEngine.Random.Range(0, useAllCharts ? ConstellationCount : incompleteCharts);
                for (int i = 0; i < ConstellationCount; i++)
                {
                    var kind = (Constellation)i;
                    if ((!useAllCharts && IsComplete(kind)) || choice-- != 0) continue;
                    result = kind;
                    break;
                }
            }
            indices.Sort();
            for (int i = indices.Count - 1; i >= 0; i--) data.inventory.RemoveAt(indices[i]);
            data.fusionStars -= fusionStars;
            if (result.HasValue) data.inventory.Add(result.Value);
            Save();
            return true;
        }

        public bool TryPlace(Constellation kind, int slot, int inventoryIndex)
        {
            if (slot < 0 || slot >= StarCount || IsPlaced(kind, slot)) return false;
            if (inventoryIndex < 0 || inventoryIndex >= data.inventory.Count || data.inventory[inventoryIndex] != kind)
                return false;
            data.inventory.RemoveAt(inventoryIndex);

            data.charts[(int)kind] |= 1 << slot;
            Save();
            return true;
        }

        public bool TryEquip(Constellation kind)
        {
            if (!IsComplete(kind)) return false;
            data.equipped = (int)kind;
            return true;
        }

        // Completed charts and their equipment are valid only in the current session.
        private static SaveData CreateSaveSnapshot(SaveData source) => new()
        {
            dust = source.dust,
            fusionStars = source.fusionStars,
            charts = Array.ConvertAll(source.charts, mask => mask == FullChart ? 0 : mask),
            inventory = source.inventory
        };

        private void Save()
        {
            PlayerPrefs.SetString(SaveKey, JsonUtility.ToJson(CreateSaveSnapshot(data)));
            PlayerPrefs.Save();
        }
    }
}

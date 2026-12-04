using System;
using System.Collections.Generic;
using Godot;

namespace Gravebound.Items;

[GlobalClass]
public partial class LootTable : Resource
{
    public readonly record struct LootRollCandidate<T>(T Item, float Weight, float DropChance) where T : class;

    public static class LootRoller
    {
        public static List<T> RollDrops<T>(
            IReadOnlyList<LootRollCandidate<T>> entries,
            int minDrops,
            int maxDrops,
            float tableDropChance,
            Func<double> nextUnitFloat,
            Func<int, int, int> nextIntInclusive) where T : class
        {
            var drops = new List<T>();

            if (entries == null || entries.Count == 0 || nextUnitFloat() > tableDropChance)
            {
                return drops;
            }

            float totalWeight = 0.0f;
            for (int i = 0; i < entries.Count; i++)
            {
                var entry = entries[i];
                if (entry.Item != null && entry.Weight > 0.0f)
                {
                    totalWeight += entry.Weight;
                }
            }

            if (totalWeight <= 0.0f)
            {
                return drops;
            }

            int clampedMin = Math.Max(0, minDrops);
            int clampedMax = Math.Max(clampedMin, maxDrops);
            int dropCount = nextIntInclusive(clampedMin, clampedMax);

            for (int i = 0; i < dropCount; i++)
            {
                float roll = (float)(nextUnitFloat() * totalWeight);
                float currentSum = 0.0f;

                for (int j = 0; j < entries.Count; j++)
                {
                    var entry = entries[j];
                    if (entry.Item == null || entry.Weight <= 0.0f)
                    {
                        continue;
                    }

                    currentSum += entry.Weight;
                    if (roll <= currentSum)
                    {
                        if (nextUnitFloat() <= entry.DropChance)
                        {
                            drops.Add(entry.Item);
                        }
                        break;
                    }
                }
            }

            return drops;
        }
    }

    [Export] public Godot.Collections.Array<LootEntry> Entries { get; set; } = new();
    [Export] public int MinDrops { get; set; } = 1;
    [Export] public int MaxDrops { get; set; } = 2;
    [Export(PropertyHint.Range, "0.0,1.0")] public float DropChance { get; set; } = 1.0f;

    public Godot.Collections.Array<ItemData> RollDrops()
    {
        var candidates = new List<LootRollCandidate<ItemData>>(Entries.Count);
        foreach (var entry in Entries)
        {
            if (entry?.Item != null && entry.Weight > 0.0f)
            {
                candidates.Add(new LootRollCandidate<ItemData>(entry.Item, entry.Weight, entry.DropChance));
            }
        }

        var rolled = LootRoller.RollDrops(
            candidates,
            MinDrops,
            MaxDrops,
            DropChance,
            () => GD.Randf(),
            (min, max) => (int)GD.RandRange(min, max));

        var drops = new Godot.Collections.Array<ItemData>();
        foreach (var item in rolled)
        {
            drops.Add(item);
        }

        return drops;
    }
}

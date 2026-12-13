using System;
using System.Collections.Generic;

namespace ProjectVigilance.Geoscape.Expedition;

/// <summary>
/// Mass-based scenario cargo splitter separating a light expedition survey kit
/// from heavy landing reserves held off-map until a permanent colony claim is staked.
/// </summary>
public static class ExpeditionCargoSplitter
{
    public readonly record struct CargoEntry(int Index, string DefName, float UnitMass, int Count, bool IsEssential = false)
    {
        public float TotalMass => Math.Max(0f, UnitMass) * Math.Max(0, Count);
    }

    public sealed class CargoSplitResult
    {
        public List<int> KitIndices { get; } = new();
        public List<int> ReserveIndices { get; } = new();
        public float KitMass { get; set; }
        public float ReserveMass { get; set; }
    }

    public static CargoSplitResult SplitByMass(
        IReadOnlyList<CargoEntry> entries,
        float partyCarryCapacityKg,
        float carryFraction = 0.60f)
    {
        CargoSplitResult result = new();
        if (entries == null || entries.Count == 0)
        {
            return result;
        }

        float clampedFraction = Math.Clamp(carryFraction, 0.25f, 1.0f);
        float budget = Math.Max(0f, partyCarryCapacityKg) * clampedFraction;

        float totalMass = 0f;
        for (int i = 0; i < entries.Count; i++)
        {
            totalMass += entries[i].TotalMass;
        }

        if (totalMass <= budget + 0.001f)
        {
            for (int i = 0; i < entries.Count; i++)
            {
                result.KitIndices.Add(entries[i].Index);
            }
            result.KitMass = totalMass;
            return result;
        }

        // Sort descending by total stack mass so heaviest bulk stacks move to reserve first.
        List<CargoEntry> sorted = new(entries);
        sorted.Sort((a, b) =>
        {
            int cmp = b.TotalMass.CompareTo(a.TotalMass);
            return cmp != 0 ? cmp : a.Index.CompareTo(b.Index);
        });

        float remainingMass = totalMass;
        HashSet<int> movedToReserve = new();

        for (int i = 0; i < sorted.Count && remainingMass > budget + 0.001f; i++)
        {
            CargoEntry entry = sorted[i];
            if (entry.IsEssential || entry.TotalMass <= 0.0001f)
            {
                continue;
            }

            movedToReserve.Add(entry.Index);
            remainingMass -= entry.TotalMass;
            result.ReserveMass += entry.TotalMass;
        }

        for (int i = 0; i < entries.Count; i++)
        {
            CargoEntry entry = entries[i];
            if (movedToReserve.Contains(entry.Index))
            {
                result.ReserveIndices.Add(entry.Index);
            }
            else
            {
                result.KitIndices.Add(entry.Index);
                result.KitMass += entry.TotalMass;
            }
        }

        return result;
    }
}

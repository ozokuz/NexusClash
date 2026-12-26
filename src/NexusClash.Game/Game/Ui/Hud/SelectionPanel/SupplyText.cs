using System;
using System.Collections.Generic;
using NexusClash.Simulation;
using NexusClash.Simulation.Views;

namespace NexusClash.Ui.Hud.SelectionPanel;

/// <summary>For how long fighters go on without coming home, as the selection panel says it. Empty where Units need no supply.</summary>
public static class SupplyText
{
    private const int SecondsPerMinute = 60;

    /// <summary>"Supply for 8 min  •  1 meal in its Pack", or what a hungry fighter is missing. Empty for a Robot, whose battery has a bar of its own.</summary>
    public static string Of(UnitDetail detail)
    {
        if (detail.Supply is not SupplyView supply || (detail.Battery != null && !supply.IsHungry && supply.Meals == 0))
        {
            return string.Empty;
        }

        return supply.IsHungry
            ? "Hungry: attacks slowly and doesn't recover"
            : $"Supply for {Left(supply.SecondsLeft)}  •  {(supply.Meals == 1 ? "1 meal" : $"{supply.Meals} meals")} in its Pack";
    }

    /// <summary>"Supply for 8 min  •  2 hungry  •  1 flat  •  1 without shots": what the worst supplied of those who aren't out yet has left, and how many are.</summary>
    public static string Of(IReadOnlyList<UnitView> units)
    {
        int? least = null;
        int hungry = 0;
        int flat = 0;
        int empty = 0;
        foreach (UnitView unit in units)
        {
            if (unit.Detail?.Supply is not SupplyView supply)
            {
                continue;
            }

            if (supply.IsHungry)
            {
                hungry++;
            }
            else if (unit.Detail.Battery is { IsFlat: true })
            {
                flat++;
            }
            else
            {
                least = Math.Min(least ?? int.MaxValue, supply.SecondsLeft);
            }

            empty += unit.Detail is { HasMagazine: true, Ammo: 0 } ? 1 : 0;
        }

        List<string> parts = [];
        if (least is int seconds)
        {
            parts.Add($"Supply for {Left(seconds)}");
        }

        if (hungry > 0)
        {
            parts.Add($"{hungry} hungry");
        }

        if (flat > 0)
        {
            parts.Add($"{flat} flat");
        }

        if (empty > 0)
        {
            parts.Add($"{empty} without shots");
        }

        return string.Join("  •  ", parts);
    }

    /// <summary>Whole minutes, and seconds for the last one.</summary>
    private static string Left(int seconds) => seconds >= SecondsPerMinute ? $"{seconds / SecondsPerMinute} min" : $"{seconds} s";
}

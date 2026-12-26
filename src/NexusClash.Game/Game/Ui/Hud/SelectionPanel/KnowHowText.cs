using System.Collections.Generic;
using NexusClash.Match;
using NexusClash.Simulation.Power;
using NexusClash.Simulation.Views;

namespace NexusClash.Ui.Hud.SelectionPanel;

/// <summary>What the HUD says about the ways of working that research opened, for everyone who sees the building.</summary>
public static class KnowHowText
{
    /// <summary>One line for each thing there is to say about <paramref name="building"/>; empty for one that works as buildings do.</summary>
    public static string Of(BuildingView building, MatchController? match)
    {
        if (building.KnowHow is not KnowHowView now)
        {
            return string.Empty;
        }

        List<string> lines = [];
        if (now.RushSeconds is int rush)
        {
            lines.Add($"Everybody serves only this, {Clock(rush)} left");
        }

        if (!now.Partner.IsNone && match?.LastView?.TryGetBuilding(now.Partner, out BuildingView partner) == true)
        {
            string name = match.Config.Buildings.GetDisplayName(partner.Definition);
            lines.Add(now.RestsForPartner ? $"Its crew works at the {name} now" : $"Shares its crew with the {name}");
        }

        if (!now.FaultAt.IsNone)
        {
            lines.Add(now.FaultAt == building.Id ? "Badly damaged: every building of its pattern stands still" : "Stands still: another of its pattern is badly damaged");
        }
        else if (now.IsCopy)
        {
            lines.Add(building.IsUnderConstruction == true ? "Comes as a kit: one Worker is enough" : "Built after a pattern: a fault in one of its type stops all");
        }

        if (now.MasterPercent is int skill)
        {
            lines.Add(now.HasMaster ? "The Master's: slow, and twice the pieces" : skill >= 100 ? "The Master's: waits for its master" : skill > 0 ? $"The Master's: somebody learns, {skill}%" : "The Master's: somebody learns");
        }

        if (now.SecondsToFallIn is int left)
        {
            bool isFurnace = match?.Definitions?.GetBuilding(building.Definition).KnowHow?.Furnace != null;
            lines.Add(isFurnace ? $"No fuel: it cracks in {Clock(left)}" : $"Nothing holds it up: it falls in in {Clock(left)}");
        }

        if (now.DrivenPercent > 0)
        {
            lines.Add(now.DrivenPercent > 100 ? $"Belts from next door drive it, {now.DrivenPercent - 100}% faster" : "Belts from next door drive it");
        }

        if (now.IsLocked)
        {
            lines.Add("Locked: it drives nothing");
        }
        else if (now.RunsWild)
        {
            lines.Add("Runs wild in the Storm: lock it before it breaks everything");
        }
        else if (now.Spot != DriveSpot.None)
        {
            lines.Add($"{(now.Spot switch { DriveSpot.Water => "Water", DriveSpot.Wind => "Wind", _ => "Steam from the ground" })} turns it, and it drives what stands beside it");
        }

        if (now.Pressure is PressureView pressure)
        {
            lines.Add(pressure.HasCracked ? "Cracked: it blows up any moment"
                : $"Pressure {pressure.Percent}%, {(pressure.IsRed ? "in the red: faster, and it may crack" : "in the green")}");
        }

        return string.Join("\n", lines);
    }

    /// <summary>"1:05".</summary>
    public static string Clock(int seconds) => $"{seconds / 60}:{seconds % 60:00}";
}

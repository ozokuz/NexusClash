using System;
using Godot;
using NexusClash.Entities.Buildings;
using NexusClash.Factions;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Match;

/// <summary>What the Tiers of the Match mode played are called and look like for each Side, by their number. Their rules are in <see cref="BuildRights"/>.</summary>
public sealed partial class MatchConfig
{
    /// <summary>What <paramref name="side"/>'s Faction calls Tier number <paramref name="tier"/>; empty in a mode without Tiers.</summary>
    public string TierNameOf(SideId side, int tier)
    {
        (TierDefinition? shared, FactionTierDefinition? own) = AuthoredTierOf(side, tier);
        return own is { DisplayName.Length: > 0 } ? own.DisplayName : shared?.DisplayName ?? string.Empty;
    }

    /// <summary>What the HQ of <paramref name="side"/>'s Faction looks like at Tier number <paramref name="tier"/>; null to leave it as it is.</summary>
    public PackedScene? TierLookOf(SideId side, int tier)
    {
        (TierDefinition? shared, FactionTierDefinition? own) = AuthoredTierOf(side, tier);
        return own?.Look ?? shared?.Look;
    }

    /// <summary>What <paramref name="building"/> looks like on the build bar of <paramref name="side"/>: a new HQ stands at the first Tier, and some worlds build of other stuff.</summary>
    public Texture2D? PreviewOf(BuildingDefinition building, SideId side)
    {
        (TierDefinition? shared, FactionTierDefinition? own) = building.IsHq ? AuthoredTierOf(side, 0) : default;
        return own?.PreviewIcon ?? shared?.PreviewIcon
            ?? (PlayedEnvironment.Look?.BuildingPreviews.TryGetValue(building.Id, out Texture2D? here) == true ? here : building.PreviewIcon);
    }

    private (TierDefinition? Shared, FactionTierDefinition? Own) AuthoredTierOf(SideId side, int tier)
    {
        TierDefinition[] steps = FindMode(PlayedMode)?.Tiers?.Steps ?? [];
        return tier < 0 || tier >= steps.Length ? default
            : (steps[tier], Array.Find(GetFactionDefinition(FactionOf(side).Id)?.Tiers ?? [], own => own.Tier == steps[tier].Id));
    }
}

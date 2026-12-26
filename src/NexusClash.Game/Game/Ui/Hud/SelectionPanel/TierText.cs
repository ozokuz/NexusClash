using System.Collections.Generic;
using System.Linq;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.People;
using NexusClash.Simulation.Views;
using NexusClash.Systems.Construction;

namespace NexusClash.Ui.Hud.SelectionPanel;

/// <summary>The words for the Tiers of an HQ. A new kind of need adds its line to <see cref="Of(TierNeedView, MatchConfig, SideId)"/>.</summary>
public static class TierText
{
    /// <summary>"A bed for everyone who sleeps (12 of 20)"; the count only for one that is missing, and where the match keeps one. What a Faction wants besides meals it says in its own words.</summary>
    public static string Of(TierNeedView need, MatchConfig config, SideId side)
    {
        string text = need.Kind switch
        {
            TierNeedKind.Beds => "a bed for everyone who sleeps",
            TierNeedKind.Meals => "a meal for everyone who eats",
            TierNeedKind.StormsWithNobodyOutside => need.Amount == 1 ? "a Storm with nobody outside" : $"{need.Amount} Storms with nobody outside",
            TierNeedKind.Comforts => "Comforts for a whole Weather cycle",
            TierNeedKind.UpgradedHouses => $"{need.Amount}% of the Houses upgraded",
            TierNeedKind.NoGrumbling => $"nobody {config.MoodOf(side)?.Steps.LastOrDefault(step => !step.IsContent)?.DisplayName ?? "unhappy"} after the last Storm",
            TierNeedKind.NoGuests => "the guests of another Side gone, after the Storm",
            TierNeedKind.Charge => OwnWords(NeedKind.Charge),
            TierNeedKind.DryPlaces => OwnWords(NeedKind.DryPlace),
            TierNeedKind.Maintenance => OwnWords(NeedKind.Care),
            _ => need.Kind.ToString(),
        };
        return !need.IsMet && need.Provided is int provided && need.Amount > 0 && need.Kind is not (TierNeedKind.NoGrumbling or TierNeedKind.NoGuests) ? $"{text} ({provided} of {need.Amount})" : text;

        string OwnWords(NeedKind kind) => config.NeedOf(side, kind)?.TierText.Replace("{Amount}", $"{need.Amount}") ?? need.Kind.ToString();
    }

    /// <summary>Where the way to the next Tier is held up or how long it still takes; empty while nothing is under way.</summary>
    public static string Status(SideTierView tier, bool isPaid, string next) => tier switch
    {
        { ClosedSeconds: > 0f } => $"Closed for {System.MathF.Ceiling(tier.ClosedSeconds)}s, then {next}",
        { Upgrade: { IsRunning: true } upgrade } when isPaid && upgrade.Needs.Any(need => !need.IsMet) => "The Bill is paid. The HQ waits for what is missing",
        { Upgrade.IsRunning: true } => "Haulers bring what the Bill asks for",
        _ => string.Empty,
    };

    /// <summary>
    /// What <paramref name="side"/>'s people go on expecting once it is at Tier number <paramref name="tier"/> and didn't before: "a bed for everyone who sleeps, 1 comfort at any
    /// time". Whatever the Tier needs only once isn't there. Empty when nothing changes.
    /// </summary>
    public static string Expects(MatchController match, SideId side, int tier)
    {
        if (match.Definitions?.RightsOf(match.Config.FactionOf(side).Id, match.Config.Mode).Tiers is not { } tiers || match.Definitions.GetFaction(match.Config.FactionOf(side).Id).Mood is not MoodRecord mood)
        {
            return string.Empty;
        }

        IEnumerable<string> kept = tiers[tier].Needs
            .Where(need => mood.Expects.Contains(need.Kind) && !(tier > 0 && tiers[tier - 1].Needs.Any(before => before.Kind == need.Kind && before.Amount >= need.Amount)))
            .Select(need => need.Kind == TierNeedKind.Comforts
                ? $"{need.Amount} {(need.Amount == 1 ? "comfort" : "comforts")} at any time"
                : Of(new TierNeedView(need.Kind, need.Amount, null, true), match.Config, side));
        IEnumerable<string> wanted = match.Definitions.GetFaction(match.Config.FactionOf(side).Id).Needs
            .Where(need => need.FromTier == tiers[tier].Id)
            .Select(need => match.Config.NeedOf(side, need.Kind)?.TierText.Replace("{Amount}", "100"))
            .OfType<string>();
        return string.Join(", ", kept.Concat(wanted));
    }

    /// <summary>What <paramref name="side"/> can build and make from Tier number <paramref name="tier"/> on, by name: "Brickworks, Farm, Paved road".</summary>
    public static string Opens(MatchController match, SideId side, int tier)
    {
        if (match.Definitions is not MatchDefinitions definitions)
        {
            return string.Empty;
        }

        BuildRights rights = definitions.RightsOf(match.Config.FactionOf(side).Id, match.Config.Mode);
        IReadOnlyList<DefinitionId> buildings = match.Config.PlayedFactionOf(side).Buildings;
        return string.Join(", ", rights.OpensAt.Where(opened => opened.Value == tier).Select(opened => NameOf(match, opened.Key, buildings)).OfType<string>().Distinct());
    }

    /// <summary>The name of something that a Tier opens; null for a building or a recipe that isn't among <paramref name="buildings"/>, where that is asked.</summary>
    public static string? NameOf(MatchController match, DefinitionId id, IReadOnlyList<DefinitionId>? buildings = null)
    {
        if (id == BuildRights.Bigger || id == BuildRights.Cleaner)
        {
            return id == BuildRights.Bigger ? "Bigger buildings" : "Cleaner buildings";
        }

        if (HomeText.NameOf(id, match.Config) is string home)
        {
            return $"{home} for a House";
        }

        if (RoadTools.IsTool(id))
        {
            return RoadTools.ShownAs(id, match.Config)?.DisplayName;
        }

        if (match.Config.Buildings.Find(id) is { } building)
        {
            return buildings?.Contains(id) != false ? building.DisplayName : null;
        }

        if (match.Config.Units.Find(id) is { } unit)
        {
            return unit.DisplayName;
        }

        return match.Definitions?.Recipes.FirstOrDefault(recipe => recipe.Id == id && buildings?.Contains(recipe.Factory) != false) is { Outputs.Count: > 0 } made
            ? match.Config.Goods.GetDisplayName(made.Outputs[0].Good)
            : null;
    }
}

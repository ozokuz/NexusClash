using System;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Views;

namespace NexusClash.Match;

/// <summary>What a Side may build and make so far, for the build bar and the panels: the same answer the match gives an Order (<see cref="BuildRights"/>), read from the view so that a Guest has it too.</summary>
public sealed partial class MatchController
{
    /// <summary>Raised when an HQ closed for its next Tier or opened with it, which everybody hears, or when the viewer's other HQ took over.</summary>
    public event Action<TickEvent>? TierNews;

    /// <summary>Whether <paramref name="side"/> may build or make <paramref name="id"/> as far as its Faction and its Tier go.</summary>
    /// <param name="isBuilding">True for a building to be placed.</param>
    /// <param name="place">Where, as a colony has a Tier of its own; without one, what is open anywhere counts, and what it says it needs is what the main HQ lacks.</param>
    public Permission MayMake(SideId side, DefinitionId id, bool isBuilding = false, Vector3? place = null)
    {
        if (side == SideId.Neutral || Config == null || Definitions == null || LastView is not MatchView view || view.SideOf(side) is not SideView state)
        {
            return new Permission(LockReason.None);
        }

        if (isBuilding && Definitions.ModeOrDefault(Config.Mode).Events?.Peoples?.IsForNobody(id, view.Peoples.Select(people => people.People)) == true)
        {
            return new Permission(LockReason.NeedsPeople);
        }

        BuildRights rights = Definitions.RightsOf(Config.FactionOf(side).Id, Config.Mode);
        if (place is Vector3 at)
        {
            return rights.Of(id, view.ProgressAt(state, rights, at), isBuilding);
        }

        Permission home = rights.Of(id, state.Progress, isBuilding);
        return !home.IsAllowed && state.ColonyProgress(rights.Research) is SideProgress colony && rights.Of(id, colony, isBuilding) is { IsAllowed: true } there ? there : home;
    }

    /// <summary>The most Units <paramref name="side"/> may have, however much Housing it builds: its Faction's cap, or that of its Tier.</summary>
    public int MostUnitsOf(SideId side) =>
        Definitions?.RightsOf(Config.FactionOf(side).Id, Config.Mode).Tiers is { Count: > 0 } tiers && LastView?.SideOf(side) is { } state ? tiers[state.Progress.Tier].UnitCap
        : Config.FactionOf(side).UnitCap;

    /// <summary>"Needs Settlement" for what <paramref name="side"/> may not build or make yet; null for what it may.</summary>
    public string? LockTextOf(SideId side, DefinitionId id, bool isBuilding = false, Vector3? place = null) => MayMake(side, id, isBuilding, place) switch
    {
        { Lock: LockReason.NeedsTier, Tier: int tier } => $"Needs {Config.TierNameOf(side, tier)}",
        { Lock: LockReason.NeedsTechnology, Technology: DefinitionId technology } => $"Needs {Config.TechnologyNameOf(technology)}",
        { Lock: LockReason.NeedsGlade } => "Found in a Glade",
        { Lock: LockReason.NeedsPeople } => "Nobody here wants one",
        { Lock: LockReason.NotInFaction } => "Your Faction cannot build that",
        _ => null,
    };
}

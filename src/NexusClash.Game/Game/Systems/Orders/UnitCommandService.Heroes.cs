using Godot;
using NexusClash.Entities.Buildings;
using NexusClash.Match;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Views;
using NexusClash.World;

namespace NexusClash.Systems.Orders;

/// <summary>Heroes: the Order that casts an ability, and the one that pays to bring a dead Hero back.</summary>
public static partial class UnitCommandService
{
    /// <summary>Casts <paramref name="hero"/>'s ability in <paramref name="slot"/> at <paramref name="point"/> or <paramref name="target"/>, whichever it takes, with the <paramref name="choice"/> made (0 for none).</summary>
    public static void CastAbility(UnitView hero, AbilitySlot slot, Vector3 point, EntityId target, int choice, MatchController match) =>
        match.Submit(
            MatchOrder.CastAbility(hero.Side, hero.Id, slot, point.ToNumerics(), target, choice),
            outcome => match.ReportRefusal(OrderRejectionText.Format(outcome)));

    /// <summary>Brings the dead Hero of <paramref name="building"/>'s Side back there at once.</summary>
    public static void ReviveHero(Building building, MatchController match) =>
        match.Submit(
            MatchOrder.ForBuilding(MatchOrderKind.ReviveHero, building.Side, building.Id),
            outcome => match.ReportRefusal(OrderRejectionText.Format(outcome, building)));
}

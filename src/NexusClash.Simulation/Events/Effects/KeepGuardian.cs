using System.Collections.Generic;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Glades;
using NexusClash.Simulation.Orders;

namespace NexusClash.Simulation.Events.Effects;

/// <summary>
/// The <paramref name="Unit"/> of the Glade goes home with the winner and holds a post there from then on; one that wasn't about comes out of the Glade. Only a Side that has learned to keep guardians
/// (<see cref="KeepGuardians"/>) can choose this, or sees it at all.
/// </summary>
/// <param name="MealSeconds">How often it eats.</param>
/// <param name="Power">How much power it wants all the time in place of <see cref="Meal"/>; 0 for one that eats.</param>
/// <param name="Radius">How near one may come to its post before it attacks, in metres.</param>
/// <param name="Reach">How far from its post it follows, in metres.</param>
public sealed record KeepGuardian(DefinitionId Unit, int MealSeconds, int Power, float Radius, float Reach) : EventEffect
{
    /// <summary>What it eats at a time, with a second Good for a Map on which not everybody can make the first; null for one that lives on power.</summary>
    public GladePriceRecord? Meal { get; init; }

    internal override IEnumerable<DefinitionId> Units => [Unit];

    internal override IEnumerable<GoodAmount> Goods => Meal == null ? [] : Meal.Otherwise is GoodAmount certain ? [new(Meal.Good, Meal.Amount), certain] : [new(Meal.Good, Meal.Amount)];

    internal override EventEffect? Broken(int percent) => null;

    internal override bool IsKnownTo(IEventHost host, SideId side) => host.CheckKeeping(side) != OrderRejection.NeedsTechnology;

    internal override OrderRejection Check(IEventHost host, SideId side) => host.CheckKeeping(side);

    internal override void Apply(IEventHost host, ContestResult result) => host.KeepGuardian(result, this);

    internal override void RequireSane(string owner, MatchModeRecord mode) => Require(
        mode.Glades?.Camp != null && mode.Stores != null && Radius > 0f && Reach >= Radius && (Meal == null ? Power > 0 && mode.Power != null : Power == 0 && MealSeconds > 0 && Meal.Amount > 0 && Meal.Otherwise is null or { Amount: > 0 }), owner);
}

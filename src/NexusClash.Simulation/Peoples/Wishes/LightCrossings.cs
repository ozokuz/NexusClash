using System.Collections.Generic;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Simulation.Peoples.Wishes;

/// <summary>
/// A <paramref name="Lamp"/> of the Side within <paramref name="Reach"/> metres of every crossing of its roads, and one at least. The lamps burn what the people are brought (<see cref="BringGoods"/>): for the rest of
/// the cycle in which it came and through the next. Letting burning ones go dark is an insult; never having built any is not.
/// </summary>
/// <param name="Lamp">The building, which every Faction can place where this people lives.</param>
/// <param name="Reach">How far its light goes, too.</param>
public sealed record LightCrossings(DefinitionId Lamp, float Reach) : PeopleWish
{
    internal override IEnumerable<DefinitionId> Buildings => [Lamp];

    internal override WishProgress ProgressOf(IPeopleHost host, PeopleState people, SideId side)
    {
        (int crossings, int lit) = host.CrossingsOf(side, Lamp, Reach);
        return new WishProgress(lit, crossings, lit >= crossings && host.CountOf(side, Lamp) > 0);
    }

    internal override WishAnswer Judge(IPeopleHost host, PeopleState people, SideId side) =>
        people.Of(side).WasServed && !people.IsServedNow(side) && host.CountOf(side, Lamp) > 0 ? WishAnswer.Insulted : base.Judge(host, people, side);

    internal override void RequireSane(string owner, MatchModeRecord mode, NeutralPeopleRecord people) =>
        Require(Reach > 0f && mode.Roads != null && System.Linq.Enumerable.Any(people.Wishes, wish => wish is BringGoods), owner);
}

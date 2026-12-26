using System.Collections.Generic;
using System.Linq;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Simulation.Peoples.Wishes;

/// <summary>In each cycle <paramref name="Amount"/> in all of any of <paramref name="AnyOf"/>, brought to the settlement.</summary>
/// <param name="PerTrip">The most a Worker carries there at once.</param>
public sealed record BringGoods(ValueList<DefinitionId> AnyOf, int Amount, int PerTrip) : PeopleWish
{
    internal override WishProgress ProgressOf(IPeopleHost host, PeopleState people, SideId side)
    {
        int brought = people.Of(side).Brought;
        return new WishProgress(brought, Amount, brought >= Amount);
    }

    internal override bool CanBeMet(IReadOnlySet<DefinitionId> goods) => AnyOf.Any(goods.Contains);

    internal override void RequireSane(string owner, MatchModeRecord mode, NeutralPeopleRecord people) => Require(AnyOf.Count > 0 && Amount >= 1 && PerTrip >= 1 && people.Wishes.OfType<BringGoods>().Count() == 1, owner);
}

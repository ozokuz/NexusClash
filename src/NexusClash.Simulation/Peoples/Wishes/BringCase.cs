using System.Linq;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Simulation.Peoples.Wishes;

/// <summary>
/// Whoever brought what the people asks for may complain of what a rival really did (<see cref="Court"/>). The wish is met for as long as a complaint of the Side waits for its verdict. To complain of what didn't
/// happen is an insult.
/// </summary>
/// <param name="Cycles">How many Weather cycles after the complaint the verdict comes.</param>
/// <param name="Remembers">For how many cycles a deed can be complained of.</param>
/// <param name="Good">What a deed cost that took no Goods from anybody, and what a complaint without a case costs: <paramref name="Damage"/> of it.</param>
/// <param name="Times">How often the guilty Side pays what the deed cost.</param>
/// <param name="VerdictRenown">The Renown it loses besides.</param>
public sealed record BringCase(int Cycles, int Remembers, DefinitionId Good, int Damage, int Times, int VerdictRenown) : PeopleWish
{
    internal override WishProgress ProgressOf(IPeopleHost host, PeopleState people, SideId side)
    {
        int waiting = people.Court!.Cases.Count(each => each.By == side);
        return new WishProgress(waiting, 1, waiting > 0);
    }

    internal override bool CanBeMet(System.Collections.Generic.IReadOnlySet<DefinitionId> goods) => goods.Contains(Good);

    internal override void RequireSane(string owner, MatchModeRecord mode, NeutralPeopleRecord people) =>
        Require(Cycles >= 1 && Remembers >= 1 && Damage >= 1 && Times >= 1 && VerdictRenown >= 0 && people.WishOf<BringGoods>() != null, owner);
}

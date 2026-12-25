using System.Collections.Generic;
using System.Linq;

namespace NexusClash.Simulation.Matches;

/// <summary>
/// Who owns whom. A Side that was bought out lives on as a Branch of its buyer: it keeps its Faction, people, buildings, Stockpile, lines and settings,
/// and pays its own Upkeep and Freight in Goods and ways of its own. What it shares with its owner is one purse (<see cref="BooksOf"/>) and one set of Claims (<see cref="LandOf"/>),
/// so that nothing it has counts twice. It is on its owner's Team, for sight and for everything Units do to each other. A Branch is always owned
/// by a Side that isn't one: when that is bought, its Branches go along.
/// </summary>
public sealed partial class Match
{
    /// <summary>For each Side by its number, the Side that owns it: itself, unless it is a Branch. What is neutral owns itself.</summary>
    private readonly SideId[] _owners = [.. SideIds.All, SideId.Neutral];

    /// <summary>Which Seats give Orders for which Sides.</summary>
    public SideControl Control { get; }

    /// <summary>The Side <paramref name="side"/> is a Branch of, or itself.</summary>
    public SideId OwnerOf(SideId side) => _owners[(int)side];

    /// <summary>True once <paramref name="side"/> was bought out.</summary>
    public bool IsBranch(SideId side) => OwnerOf(side) != side;

    /// <summary>The Team <paramref name="side"/> is on now: its owner's. The Team its Seat plays for never changes (<see cref="MatchFormats.TeamOf"/>).</summary>
    public TeamId TeamOf(SideId side) => MatchFormats.TeamOf(Settings.Format, OwnerOf(side));

    /// <summary>True when <paramref name="a"/> and <paramref name="b"/> are on the same Team now, which includes being the same Side.</summary>
    public bool AreAllies(SideId a, SideId b) => TeamOf(a) == TeamOf(b);

    /// <summary>True when nothing of <paramref name="side"/> goes on: it is Defeated and no Branch, or its owner is.</summary>
    public bool IsOutOfPlay(SideId side) => IsDefeated(OwnerOf(side));

    /// <summary><paramref name="side"/> and the Branches it has, in Seat order.</summary>
    private List<SideId> GroupOf(SideId side) => [.. _sides.Where(each => OwnerOf(each) == side)];

    /// <summary>In a mode where a Side can be bought, which Seats give Orders for which Sides. In any other that never changes, and its hashes don't know of it.</summary>
    private void WalkControl(IStateWalker walker)
    {
        if (BuyoutRules != null)
        {
            Control.Walk(walker);
        }
    }
}

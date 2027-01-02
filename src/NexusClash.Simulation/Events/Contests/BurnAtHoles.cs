using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Views;

namespace NexusClash.Simulation.Events.Contests;

/// <summary>
/// Something large under the ice needs air. Each Team keeps one hole open, <paramref name="Apart"/> metres from the next, and burns any of <paramref name="Fuels"/> there, <paramref name="PerTrip"/> at a time. At the Close it
/// comes up at the warmest hole, the first of two that are as warm, and the Side that burnt most there gets <paramref name="Gift"/>. Rivals see only how thick the steam is, one step for every <paramref name="SteamAt"/> burnt.
/// Where nobody burnt anything it breaks through under the busiest road, and <paramref name="LostRoad"/> cells of that are gone.
/// </summary>
public sealed record BurnAtHoles(float Apart, ValueList<DefinitionId> Fuels, int PerTrip, int SteamAt, GoodAmounts Gift, int LostRoad) : ContestRules
{
    internal override IEnumerable<GoodAmount> Goods => Gift;

    internal override bool CanBeMet(IReadOnlySet<DefinitionId> goods) => Fuels.Any(goods.Contains);

    internal override Contest Create() => new BurnAtHolesContest(this);

    internal override ContestRules WithPrize(int perMille) => this with { Gift = Prize.Of(Gift, perMille) };

    internal override void RequireSane(string owner, MatchModeRecord mode) => Require(
        mode.Events?.Open != null && Apart > 0f && Fuels.Count > 0 && PerTrip >= 1 && SteamAt >= 1 && Gift.Count > 0 && LostRoad >= 0, owner);
}

/// <summary>What the guest under the ice does.</summary>
public enum HolePhase
{
    Waits = 0,

    /// <summary>It came up at a hole that somebody kept open.</summary>
    Breathed = 1,

    /// <summary>It broke through where it liked.</summary>
    BrokeThrough = 2,
}

/// <summary>Its first parts are what burns. The others are the holes, one for each Team, with the state for the steam over it: nobody is told more of a rival's. A Side's score is what it burnt, which its rivals don't see before the end.</summary>
internal sealed class BurnAtHolesContest(BurnAtHoles rules) : FieldContest, ITakesDeliveries
{
    /// <summary>The thickest steam there is.</summary>
    public const int MostSteam = 3;

    /// <summary>The state of the hole at which it came up.</summary>
    public const int Breathes = 4;

    /// <summary>The state of what is a fuel and no hole.</summary>
    public const int Fuel = 5;

    /// <summary>Which part is the first hole.</summary>
    private int First => rules.Fuels.Count;

    public override bool IsDecided => Phase != (int)HolePhase.Waits;

    public int PerTrip => rules.PerTrip;

    public override void Open(IEventHost host)
    {
        int holes = host.Sides.Select(host.TeamOf).Distinct().Count();
        Parts.AddRange(rules.Fuels.Select(fuel => new FieldPart(host.Places[0], Fuel, Good: fuel)));
        for (int i = 0; i < holes; i++)
        {
            Parts.Add(new FieldPart(host.OpenPlaceNear(host.Places[0] + (SimMath.Direction(i * 2f * SimMath.Pi / holes) * rules.Apart))));
        }
    }

    public bool Wants(IEventHost host, DefinitionId good) => !IsDecided && rules.Fuels.Contains(good);

    public int RoomFor(IEventHost host, SideId side, DefinitionId good) => Wants(host, good) ? int.MaxValue / 2 : 0;

    public void Take(IEventHost host, SideId side, DefinitionId good, int amount)
    {
        Score(side, amount);
        int hole = HoleOf(host, side);
        hole = hole >= 0 ? hole : Parts.FindIndex(First, part => part.Side == null);
        if (hole >= 0)
        {
            Parts[hole] = Parts[hole] with { Side = Parts[hole].Side ?? side, State = SimMath.Min(MostSteam, 1 + (HeatOf(host, side) / rules.SteamAt)) };
        }
    }

    private int HoleOf(IEventHost host, SideId side) => Parts.FindIndex(First, part => part.Side is SideId other && host.TeamOf(other) == host.TeamOf(side));

    /// <summary>All that the Team of <paramref name="side"/> burnt.</summary>
    private int HeatOf(IEventHost host, SideId side) => Sides.Where(each => !host.IsOut(each.Side) && host.TeamOf(each.Side) == host.TeamOf(side)).Sum(each => each.Score);

    public override void Close(IEventHost host)
    {
        int warmest = -1;
        for (int i = First; i < Parts.Count; i++)
        {
            if (Parts[i].Side is SideId side && HeatOf(host, side) > (warmest < 0 ? 0 : HeatOf(host, Parts[warmest].Side!.Value)))
            {
                warmest = i;
            }
        }

        if (warmest < 0)
        {
            Begin(host, (int)HolePhase.BrokeThrough);
            host.EatRoad(host.BusiestRoad(rules.LostRoad));
            return;
        }

        Begin(host, (int)HolePhase.Breathed);
        Parts[warmest] = Parts[warmest] with { State = Breathes };
        SideId most = Result(host).Standings.First(standing => standing.Rank == 1).Side;
        host.LayBeforeHq(rules.Gift, host.HomeOf(most) ?? Parts[warmest].Place);
    }

    /// <summary>Partners share a hole, and the gift goes to the one that burnt more there.</summary>
    public override ContestResult Result(IEventHost host) => new(
    [
        .. Sides.Where(side => side.Score > 0 && !host.IsOut(side.Side)).OrderByDescending(side => HeatOf(host, side.Side)).ThenBy(side => HoleOf(host, side.Side)).ThenByDescending(side => side.Score).ThenBy(side => side.Side)
            .Select((side, place) => new ContestStanding(side.Side, side.Score, place + 1)),
    ]);

    protected override FieldSide ShownTo(IEventHost host, FieldSide side, SideId? seat) =>
        IsDecided || seat is not SideId viewer || host.TeamOf(viewer) == host.TeamOf(side.Side) ? side : side with { Score = 0 };

    protected override void WalkMore(IStateWalker walker)
    {
    }
}

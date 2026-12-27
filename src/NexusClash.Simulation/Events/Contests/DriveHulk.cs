using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Movement;
using NexusClash.Simulation.Orders;

namespace NexusClash.Simulation.Events.Contests;

/// <summary>
/// A huge old machine that anybody may fire: <paramref name="Fuel"/> pieces of any of the <paramref name="Fuels"/> fill its boiler. Whoever gave most then drives it: it names up to <paramref name="MostLegs"/> places within
/// <paramref name="DrawSeconds"/>, which everybody sees, and the machine walks from one to the next in straight lines, over whatever is in the way, for <paramref name="WalkSeconds"/> at most. It damages all buildings within
/// <paramref name="Tread"/> metres by <paramref name="Stamp"/> each second, whosever they are, but no HQ. Where it ends it falls, and leaves <paramref name="Wreck"/>.
/// It is no Unit: it goes over the ground without a path, so nothing has to make way for it, and nobody can fight it.
/// </summary>
/// <param name="Speed">How fast it walks, in metres a second.</param>
/// <param name="PerTrip">How much one brings at a time.</param>
/// <param name="LeastHelp">Whoever gave as much as this and doesn't drive gets <paramref name="HelpRenown"/>.</param>
public sealed record DriveHulk(ValueList<DefinitionId> Fuels, int Fuel, int PerTrip, int DrawSeconds, int MostLegs, int WalkSeconds, float Speed, float Tread, int Stamp, GoodAmounts Wreck, int LeastHelp, int HelpRenown) : ContestRules
{
    /// <summary>Adds the place as the next it goes to.</summary>
    public const int GoThere = 0;

    /// <summary>Has it set out for the places it has.</summary>
    public const int SetOut = 1;

    internal override IEnumerable<GoodAmount> Goods => Wreck;

    internal override bool CanBeMet(IReadOnlySet<DefinitionId> goods) => Fuels.Any(goods.Contains);

    public override bool AsksForHelp => true;

    internal override (ValueList<DefinitionId> Goods, int PerTrip) Helps => (Fuels, PerTrip);

    internal override Contest Create() => new DriveHulkContest(this);

    internal override ContestRules WithPrize(int perMille) => this with { Wreck = Prize.Of(Wreck, perMille), HelpRenown = Prize.Of(HelpRenown, perMille) };

    internal override void RequireSane(string owner, MatchModeRecord mode) => Require(
        mode.Events?.Open != null && Fuels.Count > 0 && Fuel >= 1 && PerTrip >= 1 && DrawSeconds >= 1 && MostLegs >= 1 && WalkSeconds >= 1 && Speed > 0f && Tread > 0f && Stamp >= 0 && LeastHelp >= 1 && HelpRenown >= 0, owner);
}

/// <summary>What the machine does: the phase, and the state of its own part, which is the first. The others are what it burns.</summary>
public enum HulkPhase
{
    Cold = 0,

    /// <summary>It is fired, and its driver says where it goes.</summary>
    Waits = 1,
    Walks = 2,
    Fallen = 3,
}

/// <summary>The Colossus as it goes: its fuel, whoever is at the ladder, and its walk in a straight line to where that Side sends it.</summary>
internal sealed class DriveHulkContest(DriveHulk rules) : FieldContest, ITakesDeliveries, ITakesChoices, IAsksForHelp
{
    private int _leg;

    public override bool IsDecided => Phase == (int)HulkPhase.Fallen;

    /// <summary>Fired it goes on, whatever the hour.</summary>
    public override bool GoesOn => Phase is (int)HulkPhase.Waits or (int)HulkPhase.Walks;

    public int PerTrip => rules.PerTrip;

    public bool NeedsHelp => Phase == (int)HulkPhase.Cold;

    public override void Open(IEventHost host)
    {
        Parts.Add(new FieldPart(host.Places[0]));
        Parts.AddRange(rules.Fuels.Select(fuel => new FieldPart(host.Places[0], Good: fuel, Most: rules.Fuel)));
    }

    public bool Wants(IEventHost host, DefinitionId good) => Phase == (int)HulkPhase.Cold && rules.Fuels.Contains(good);

    public int RoomFor(IEventHost host, SideId side, DefinitionId good) => Phase == (int)HulkPhase.Cold ? rules.Fuel - Parts.Sum(part => part.Count) : 0;

    public void Take(IEventHost host, SideId side, DefinitionId good, int amount)
    {
        int at = Parts.FindIndex(part => part.Good == good);
        Parts[at] = Parts[at] with { Count = Parts[at].Count + amount };
        int left = rules.Fuel - Parts.Sum(part => part.Count);
        for (int i = 1; i < Parts.Count; i++)
        {
            Parts[i] = Parts[i] with { Most = Parts[i].Count + left };
        }

        Score(side, amount);
    }

    public OrderRejection MayChoose(IEventHost host, SideId side, int choice, Vector3 point) =>
        Phase != (int)HulkPhase.Waits || choice is not (DriveHulk.GoThere or DriveHulk.SetOut) || (choice == DriveHulk.SetOut && Way.Count < 2) || (choice == DriveHulk.GoThere && Way.Count > rules.MostLegs) ? OrderRejection.NotAChoiceThere
        : Parts[0].Side != side ? OrderRejection.NotYoursToSay
        : choice == DriveHulk.GoThere && !host.IsOnMap(point) ? OrderRejection.DestinationUnreachable
        : OrderRejection.None;

    public void Choose(IEventHost host, SideId side, int choice, Vector3 point)
    {
        if (choice == DriveHulk.GoThere)
        {
            Way.Add(host.OnGround(point));
        }

        if (choice == DriveHulk.SetOut || Way.Count > rules.MostLegs)
        {
            Turn(host, HulkPhase.Walks, rules.WalkSeconds);
        }
    }

    private void Turn(IEventHost host, HulkPhase phase, int seconds)
    {
        Begin(host, (int)phase, seconds);
        Parts[0] = Parts[0] with { State = (int)phase };
    }

    public override void Tick(IEventHost host)
    {
        switch ((HulkPhase)Phase)
        {
            case HulkPhase.Cold when Parts.Sum(part => part.Count) >= rules.Fuel:
                Parts[0] = Parts[0] with { Side = Sides.OrderByDescending(side => side.Score).ThenBy(side => side.Side).First().Side };
                foreach (FieldSide helper in Sides.Where(side => side.Side != Parts[0].Side && side.Score >= rules.LeastHelp).ToArray())
                {
                    Honour(host, helper.Side, rules.HelpRenown);
                }

                Way.Add(Parts[0].Place);
                Turn(host, HulkPhase.Waits, rules.DrawSeconds);
                break;
            case HulkPhase.Waits when IsPhaseOver(host):
                Turn(host, HulkPhase.Walks, rules.WalkSeconds);
                break;
            case HulkPhase.Walks:
                Walk(host);
                break;
        }
    }

    private void Walk(IEventHost host)
    {
        Vector3 place = Parts[0].Place;
        if (IsPhaseOver(host) || _leg + 1 >= Way.Count)
        {
            Turn(host, HulkPhase.Fallen, 0);
            host.Lay(rules.Wreck, host.OpenPlaceNear(place));
            return;
        }

        Vector3 goal = Way[_leg + 1];
        float left = UnitMover.FlatDistance(place, goal);
        float step = rules.Speed * TickRate.TickSeconds;
        _leg += left <= step ? 1 : 0;
        Parts[0] = Parts[0] with { Place = left <= step ? goal : host.OnGround(place + ((goal - place) * (step / left))) };
        if (host.Tick % TickRate.TicksPerSecond == 0)
        {
            host.StrikeBuildings(Parts[0].Place, rules.Tread, rules.Stamp);
        }
    }

    protected override void WalkMore(IStateWalker walker) => walker.Walk(ref _leg);
}

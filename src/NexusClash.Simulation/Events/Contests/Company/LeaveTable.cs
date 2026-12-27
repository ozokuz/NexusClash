using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Events.Stories;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Movement;
using NexusClash.Simulation.Orders;

namespace NexusClash.Simulation.Events.Contests.Company;

/// <summary>The Company has gone. Beside its table and its pen lies one <paramref name="Crate"/> for every Side that never signed, which a Worker carries home. Whatever it had bought is free again.</summary>
public sealed record LeaveTable(GoodAmount Crate) : ContestRules
{
    internal override IEnumerable<GoodAmount> Goods => [Crate];

    internal override Contest Create() => new LeaveTableContest(this);

    internal override ContestRules WithPrize(int perMille) => this with { Crate = Prize.Of(Crate, perMille) };

    internal override void RequireSane(string owner, MatchModeRecord mode) => Require(Crate.Amount >= 1, owner);
}

/// <summary>Its first part is the table, and each of the others the crate of one Side.</summary>
internal sealed class LeaveTableContest(LeaveTable rules) : FieldContest, IHandsOut
{
    public const int Waits = 0;
    public const int Taken = 1;

    public override bool IsDecided => Parts.Skip(1).All(crate => crate.State == Taken);

    public override void Open(IEventHost host)
    {
        CompanyStory story = host.StoryAs<CompanyStory>();
        story.Depart(host);
        foreach (CompanyPlot plot in story.Plots.ToArray())
        {
            story.GiveUp(host, plot.Land);
        }

        story.Note(host.Event, StoryDeed.CompanyLeft);
        Parts.Add(new FieldPart(host.Places[0]));
        SideId[] honest = [.. host.Sides.Where(side => !host.IsOut(side) && !story.Signers.Contains(side))];
        for (int i = 0; i < honest.Length; i++)
        {
            // Where no place is fair to all, each finds it at the one that is its own.
            Vector3 home = host.HomeOf(honest[i]) ?? host.Places[0];
            Vector3 place = host.Places.OrderBy(each => UnitMover.FlatDistance(each, home)).First();
            Parts.Add(new FieldPart(place + new Vector3((i - ((honest.Length - 1) / 2f)) * 1.1f, 0f, 1.6f), Waits, honest[i], rules.Crate.Good, rules.Crate.Amount, rules.Crate.Amount));
        }
    }

    public OrderRejection MayFetch(IEventHost host, SideId side, int spot) => Parts.FindIndex(1, crate => crate.Side == side) switch
    {
        < 0 => OrderRejection.NotYoursToSay,
        int crate when Parts[crate].State == Taken => OrderRejection.NothingLeftThere,
        _ => OrderRejection.None,
    };

    public GoodAmount? HandOut(IEventHost host, SideId side, int spot)
    {
        int index = Parts.FindIndex(1, crate => crate.Side == side && crate.State == Waits);
        if (index < 0)
        {
            return null;
        }

        Parts[index] = Parts[index] with { State = Taken, Count = 0 };
        Score(side, 1);
        return rules.Crate;
    }

    public override void Leave(IEventHost host, SideId side)
    {
        if (host.IsOut(side))
        {
            Parts.RemoveAll(part => part.Side == side);
        }
    }

    protected override void WalkMore(IStateWalker walker)
    {
    }
}

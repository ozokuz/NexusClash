using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;

namespace NexusClash.Simulation.Events.Stories;

/// <summary>
/// The Company from Elsewhere: it buys a plot beside the HQ of whoever signs. Where all signed it puts a workshop on each plot, hires Workers and goes bankrupt; where some did it opens shops there that pay a rent and look into
/// the Stockpile next door; where nobody did it asks once more, for one plot only, and leaves.
/// </summary>
/// <param name="Agent">Who sits at its table.</param>
/// <param name="Then">The second step when all signed, when some did, and when nobody did.</param>
/// <param name="Last">The third for each of these.</param>
/// <param name="PlotCells">How many cells a plot is wide and deep.</param>
/// <param name="Workshop">What it puts on a plot in its town: nobody works in it but those it hired.</param>
/// <param name="Works">The factory such a workshop is for whoever bought it. The Company makes the same by its recipes.</param>
/// <param name="WorkSeconds">How often a workshop of the Company makes something, one recipe after the other.</param>
/// <param name="Hands">How many Workers of each Side it hires.</param>
/// <param name="Rent">What a shop pays every <paramref name="RentSeconds"/>.</param>
/// <param name="PlotReach">How far from the HQ a plot begins at most, in cells.</param>
/// <param name="LongestWay">How long somebody it hired looks for the way there, in seconds.</param>
/// <param name="WorkersKept">How many Workers a Side keeps, however many it hires.</param>
public sealed record CompanyStoryRules(
    DefinitionId Id, DefinitionId First, int LeastBetween, int MostBetween, DefinitionId Agent, CompanyCards Then, CompanyCards Last, int PlotCells, DefinitionId Workshop, DefinitionId Works, DefinitionId Shop, int WorkSeconds, int Hands, Payment Rent, int RentSeconds, int PlotReach, int LongestWay, int WorkersKept)
    : StoryRules(Id, First, LeastBetween, MostBetween)
{
    public override IEnumerable<DefinitionId> Later => [.. Then.All, .. Last.All];

    internal override IEnumerable<DefinitionId> Units => [Agent];

    internal override IEnumerable<DefinitionId> Buildings => [Workshop, Works, Shop];

    internal override Story Create() => new CompanyStory(this);

    private protected override bool IsSaneIn(MatchModeRecord mode) => PlotCells >= 3 && WorkSeconds >= 1 && Hands >= 0 && RentSeconds >= 1 && PlotReach >= 0 && LongestWay >= 0 && WorkersKept >= 0 && Rent.IsSaneIn(mode);
}

/// <summary>One card for each thing the Sides can have answered.</summary>
public sealed record CompanyCards(DefinitionId AllSigned, DefinitionId SomeSigned, DefinitionId NobodySigned)
{
    internal IEnumerable<DefinitionId> All => [AllSigned, SomeSigned, NobodySigned];
}

/// <summary>What became of the Company's offer.</summary>
internal enum CompanyFate
{
    Asks = 0,
    AllSigned = 1,
    SomeSigned = 2,
    NobodySigned = 3,
}

/// <summary>A plot that was sold.</summary>
/// <param name="Land">Beside whose HQ it is. There is one there at most.</param>
/// <param name="Holder">Who bought it from the Company; null while it is the Company's.</param>
/// <param name="Building">What stands on it; none before anything does.</param>
internal readonly record struct CompanyPlot(SideId Land, Vector3 Center, SideId? Holder, EntityId Building);

/// <summary>A Worker the Company hired, who takes no Orders until it goes bankrupt.</summary>
/// <param name="Unit">Who is on the way there; none once they are inside.</param>
/// <param name="Seconds">For how long they have been on the way.</param>
internal readonly record struct CompanyHand(SideId Side, DefinitionId Definition, EntityId Unit, int Seconds);

/// <summary>Who sold their land, what stands on it and who works there. All of it can be seen.</summary>
internal sealed class CompanyStory(CompanyStoryRules rules) : Story
{
    /// <summary>How far from the HQ a plot begins at most, in cells.</summary>
    public int PlotReach => rules.PlotReach;

    private int _fate;
    private EntityId _agent;
    private int _seconds;
    private int _made;
    private bool _hasLeft;

    /// <summary>What each Side got of the rents.</summary>
    private readonly int[] _rent = new int[(int)SideId.Neutral];

    public CompanyFate Fate => (CompanyFate)_fate;

    public int PlotCells => rules.PlotCells;

    /// <summary>In the order they were sold.</summary>
    public List<CompanyPlot> Plots { get; } = [];

    /// <summary>Everybody who ever sold one.</summary>
    public List<SideId> Signers { get; } = [];

    public List<CompanyHand> Hands { get; } = [];

    public override (ValueList<Vector3> Centers, int Cells) Grounds => ([.. Plots.Select(plot => plot.Center)], rules.PlotCells);

    public override IEnumerable<DefinitionId> WorkersAway(SideId side) => Hands.Where(hand => hand.Side == side && hand.Unit.IsNone).Select(hand => hand.Definition);

    public override (EntityId Unit, int Hungry) Seen => (_agent, 0);

    public int RentOf(SideId side) => _rent[(int)side];

    /// <summary>It never comes again once it left, also when the last who signed was out during its last visit.</summary>
    public override bool IsOver => _hasLeft;

    public override DefinitionId? Next => (Step, Fate) switch
    {
        (1, CompanyFate.AllSigned) => rules.Then.AllSigned,
        (1, CompanyFate.SomeSigned) => rules.Then.SomeSigned,
        (1, CompanyFate.NobodySigned) => rules.Then.NobodySigned,
        (2, CompanyFate.AllSigned) => rules.Last.AllSigned,
        (2, CompanyFate.SomeSigned) => rules.Last.SomeSigned,
        (2, CompanyFate.NobodySigned) => rules.Last.NobodySigned,
        _ => null,
    };

    public override void Stage(IEventHost host, DefinitionId next, SideId owner, Vector3 place)
    {
        bool isLast = rules.Last.All.Contains(next);
        CompanyCards cards = isLast ? rules.Last : rules.Then;
        Arrive(host, place);
        foreach (SideId side in host.Sides.Where(side => next == cards.AllSigned || (next == cards.SomeSigned && side == owner)))
        {
            if (host.FindPlot(side, rules.PlotCells, rules.PlotReach) is Vector3 plot)
            {
                Buy(rules.First, side, plot);
            }
        }

        Decide(Signers.Count, next == cards.AllSigned);
        if (isLast && Plots.Count > 0)
        {
            Build(host, isTown: next == cards.AllSigned);
            Note(next == cards.AllSigned ? rules.Then.AllSigned : rules.Then.SomeSigned, next == cards.AllSigned ? StoryDeed.CompanyTownOpened : StoryDeed.ShopsOpened);
        }

        StageStep(isLast ? 2 : 1);
    }

    /// <summary>It puts its table down at <paramref name="place"/>, where it is until it has another.</summary>
    public void Arrive(IEventHost host, Vector3 place)
    {
        Vector3 seat = place + new Vector3(0f, 0f, -1.2f);
        if (host.PlaceOf(_agent) == null)
        {
            _agent = host.BringUp(rules.Agent, seat);
            return;
        }

        host.Direct(_agent, NeutralGoal.Stand(host.OpenPlaceNear(seat)));
    }

    /// <summary>Its last visit is over: nobody sees the agent again.</summary>
    public void Depart(IEventHost host)
    {
        host.SendAway(_agent);
        _agent = EntityId.None;
        _hasLeft = true;
    }

    /// <summary><paramref name="side"/> signs away <paramref name="plot"/>, where nobody else builds from now on.</summary>
    public void Buy(DefinitionId mapEvent, SideId side, Vector3 plot)
    {
        Plots.Add(new CompanyPlot(side, plot, null, EntityId.None));
        Signers.Add(side);
        Note(mapEvent, StoryDeed.PlotSold, side);
    }

    /// <summary>Everybody has answered: <paramref name="signed"/> Sides sold, and that were <paramref name="all"/> who could.</summary>
    public void Decide(int signed, bool all)
    {
        _fate = (int)(signed == 0 ? CompanyFate.NobodySigned : all ? CompanyFate.AllSigned : CompanyFate.SomeSigned);
        if (signed == 0)
        {
            Note(rules.First, StoryDeed.NobodySoldPlot);
        }
    }

    /// <summary>It builds on all its plots: workshops with hired Workers in a <paramref name="isTown">town</paramref>, or else shops.</summary>
    public void Build(IEventHost host, bool isTown)
    {
        _seconds = 0;
        for (int i = 0; i < Plots.Count; i++)
        {
            CompanyPlot plot = Plots[i];
            Plots[i] = plot with { Building = host.Erect(isTown ? rules.Workshop : rules.Shop, plot.Center) };
            if (isTown)
            {
                Hands.AddRange(host.Hire(plot.Land, plot.Center, rules.Hands, rules.WorkersKept));
            }
        }
    }

    public CompanyPlot? PlotOf(SideId land) => Plots.FindIndex(plot => plot.Land == land) is >= 0 and int index ? Plots[index] : null;

    /// <summary>True for a Worker on the way to its new job.</summary>
    public override bool IsHired(EntityId unit) => Hands.Exists(hand => hand.Unit == unit);

    /// <summary>True when whoever looks for <paramref name="viewer"/> sees through a shop window what lies in the Stockpile of <paramref name="land"/>.</summary>
    public override bool ShowsStockpile(SideId land, System.Func<SideId, bool> viewer) =>
        Fate == CompanyFate.SomeSigned && PlotOf(land) is { Building.IsNone: false } plot && (plot.Holder is not SideId holder || viewer(holder));

    /// <summary>Those who worked for it stand before its door again.</summary>
    public void Dismiss(IEventHost host)
    {
        foreach (CompanyHand hand in Hands)
        {
            if (hand.Unit.IsNone && !host.IsOut(hand.Side))
            {
                host.BringBack(hand.Side, hand.Definition, PlotOf(hand.Side)?.Building ?? EntityId.None);
            }
        }

        Hands.Clear();
    }

    /// <summary>What stands beside the HQ of <paramref name="land"/> is <paramref name="buyer"/>'s own building from now on.</summary>
    public void HandOver(IEventHost host, SideId land, SideId buyer)
    {
        if (PlotOf(land) is CompanyPlot plot)
        {
            Plots.Remove(plot);
            host.TakeDown(plot.Building);
            host.SettleAt(buyer, rules.Works, plot.Center);
        }
    }

    /// <summary><paramref name="buyer"/> gets the rent of the shop beside <paramref name="land"/>, and is the only one to look through its window.</summary>
    public void SellTo(SideId land, SideId buyer)
    {
        int index = Plots.FindIndex(plot => plot.Land == land);
        if (index >= 0)
        {
            Plots[index] = Plots[index] with { Holder = buyer };
        }
    }

    /// <summary>The ground beside <paramref name="land"/> is free again.</summary>
    public void GiveUp(IEventHost host, SideId land)
    {
        if (PlotOf(land) is CompanyPlot plot)
        {
            Plots.Remove(plot);
            host.TakeDown(plot.Building);
        }
    }

    public override void Tick(IEventHost host)
    {
        for (int i = 0; i < Plots.Count; i++)
        {
            // Whatever is destroyed is insured, and stands again at once.
            if (!Plots[i].Building.IsNone && !host.IsStanding(Plots[i].Building))
            {
                Plots[i] = Plots[i] with { Building = host.Erect(Fate == CompanyFate.AllSigned ? rules.Workshop : rules.Shop, Plots[i].Center) };
            }
        }

        for (int i = Hands.Count - 1; i >= 0; i--)
        {
            CompanyHand hand = Hands[i];
            if (hand.Unit.IsNone || (PlotOf(hand.Side) != null && host.IsInside(hand.Unit)))
            {
                // At work already, or in a Shelter until the Storm is over: then it goes on.
                continue;
            }

            if (PlotOf(hand.Side) is not CompanyPlot plot || host.PlaceOf(hand.Unit) == null)
            {
                Hands.RemoveAt(i);
            }
            else
            {
                Hands[i] = host.GoInto(hand.Unit, plot.Building, isLate: hand.Seconds >= rules.LongestWay) ? hand with { Unit = EntityId.None } : hand with { Seconds = hand.Seconds + 1 };
            }
        }

        _seconds++;
        bool isTown = Fate == CompanyFate.AllSigned;
        if (_seconds % (isTown ? rules.WorkSeconds : rules.RentSeconds) != 0)
        {
            return;
        }

        foreach (CompanyPlot plot in Plots.Where(plot => !plot.Building.IsNone))
        {
            if (isTown)
            {
                host.WorkFor(plot.Land, rules.Works, _made);
            }
            else if ((plot.Holder ?? plot.Land) is var landlord && !host.IsOut(landlord))
            {
                host.Give(landlord, rules.Rent);
                _rent[(int)landlord] += rules.Rent.Amount;
            }
        }

        _made++;
    }

    public override void Leave(IEventHost host, SideId side)
    {
        Hands.RemoveAll(hand => hand.Side == side);
        GiveUp(host, side);
        for (int i = 0; i < Plots.Count; i++)
        {
            // What was sold to somebody who is out is the Company's again, and pays whoever's land it is.
            Plots[i] = Plots[i].Holder == side ? Plots[i] with { Holder = null } : Plots[i];
        }

        if (Signers.Remove(side) && Signers.Count == 0 && Next != null && Fate is CompanyFate.AllSigned or CompanyFate.SomeSigned)
        {
            _fate = (int)CompanyFate.NobodySigned;
            Note(rules.First, StoryDeed.SignersGone);
        }
    }

    protected override void WalkMore(IStateWalker walker)
    {
        walker.Walk(ref _fate);
        walker.Walk(ref _agent);
        walker.Walk(ref _seconds);
        walker.Walk(ref _made);
        walker.Walk(ref _hasLeft);
        for (int i = 0; i < _rent.Length; i++)
        {
            walker.Walk(ref _rent[i]);
        }

        WalkSides(walker, Signers);
        Match.WalkList<CompanyPlot>(walker, Plots, plot =>
        {
            (SideId land, Vector3 center, SideId? holder, EntityId building) = plot;
            SideId held = holder ?? SideId.Neutral;
            walker.Walk(ref land);
            walker.Walk(ref center);
            walker.Walk(ref held);
            walker.Walk(ref building);
            return new CompanyPlot(land, center, held == SideId.Neutral ? null : held, building);
        });
        Match.WalkList<CompanyHand>(walker, Hands, hand =>
        {
            (SideId side, DefinitionId definition, EntityId unit, int seconds) = hand;
            walker.Walk(ref side);
            walker.Walk(ref definition);
            walker.Walk(ref unit);
            walker.Walk(ref seconds);
            return new CompanyHand(side, definition, unit, seconds);
        });
    }
}

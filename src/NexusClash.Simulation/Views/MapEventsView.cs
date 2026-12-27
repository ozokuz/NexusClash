using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Economy;
using NexusClash.Simulation.Events;
using NexusClash.Simulation.Matches;

namespace NexusClash.Simulation.Views;

/// <summary>The Map events as a viewer knows them; a match without any has none of this.</summary>
/// <param name="Deck">Which events can come, by their ids in the order of the mode's catalogue: that is no hint of when. Every chain that fits is among them until one begins, as nobody knows which it is, or whether there is one.</param>
/// <param name="Grounds">The places kept free for events, which everybody knows from the start.</param>
/// <param name="Played">Those that are over, in the order they came.</param>
/// <param name="Current">The event that is coming or open; null while the viewer has heard of none.</param>
/// <param name="Last">How the last one ended; null before the first did.</param>
public sealed record MapEventsView(ValueList<DefinitionId> Deck, ValueList<EventGroundView> Grounds, ValueList<DefinitionId> Played, MapEventView? Current, MapEventEnd? Last)
{
    /// <summary>The event that is over but still takes Goods, for everybody; null when there is none.</summary>
    public MapEventView? LeftOpen { get; init; }

    /// <summary>The Ramp that begins the match closed; null on a Map without one.</summary>
    public ClosedRampView? Ramp { get; init; }

    /// <summary>The Event seed once the match is over; null before, for everybody.</summary>
    public int? EventSeed { get; init; }

    /// <summary>How many Claims a Map event left on sale, for anybody.</summary>
    public int SpareClaims { get; init; }

    /// <summary>What one of the <see cref="SpareClaims"/> costs.</summary>
    public Credits SpareClaimPrice { get; init; }

    /// <summary>The chain of events that has begun, as far as everybody knows it; null before that.</summary>
    public StoryView? Story { get; init; }

    /// <summary>What events have in open country; null in a mode without that.</summary>
    public OpenCountryView? Open { get; init; }
}

/// <summary>A chain of events: what was done so far and by whom, which its next card repeats.</summary>
/// <param name="Step">How many of its steps are over.</param>
/// <param name="Steps">Every event that can be a step of it: whoever sees one of them open knows that there is history here.</param>
/// <param name="Owner">In whose hands it is now; null for nobody's.</param>
/// <param name="Unit">What of it lives on the Map between its steps; none for nothing.</param>
/// <param name="Hungry">How many cycles that went without enough to eat.</param>
public sealed record StoryView(DefinitionId Id, int Step, ValueList<DefinitionId> Steps, ValueList<StoryNote> Notes, SideId? Owner, EntityId Unit, int Hungry)
{
    /// <summary>How each Side stands in it, in the order of the Sides; empty in a story that counts nothing.</summary>
    public ValueList<StorySideView> Sides { get; init; } = [];

    /// <summary>True once each Side has a crown of paper.</summary>
    public bool HasCrowns { get; init; }

    /// <summary>The event that comes after the next one, as a guest told their host: a secret of that Side. Null for everybody else.</summary>
    public DefinitionId? Foreseen { get; init; }

    /// <summary>The ground beside HQs that was sold, where nobody builds now.</summary>
    public ValueList<StoryPlotView> Plots { get; init; } = [];
}

/// <summary>A plot that a Side sold.</summary>
/// <param name="Land">Beside whose HQ it is.</param>
/// <param name="Holder">Who has it now; null while it is the first buyer's.</param>
/// <param name="Cells">How many cells it is wide and deep.</param>
public readonly record struct StoryPlotView(SideId Land, Vector3 Center, SideId? Holder, int Cells)
{
    /// <summary>X by Z, in metres.</summary>
    public Vector2 Size => new(Cells * Buildings.BuildGrid.CellSize);
}

/// <summary>What a Side has of a chain of events, for everybody.</summary>
/// <param name="Titles">How many titles it was given or bought.</param>
/// <param name="TaxPaid">How many crates its Carts gave to the ruler of the roads.</param>
/// <param name="TaxGot">How many of those it got.</param>
/// <param name="Hired">How many of its Workers work for somebody else.</param>
/// <param name="Rent">What it got for land beside an HQ, in Credits or in Goods where there are none.</param>
public readonly record struct StorySideView(int Titles = 0, int TaxPaid = 0, int TaxGot = 0, int Hired = 0, int Rent = 0);

/// <summary>Rings, Renown and Carts of Map events in open country.</summary>
/// <param name="Rings">For everybody.</param>
/// <param name="Renown">What each Side has by events, in the order of the Sides, for everybody.</param>
/// <param name="Carts">What the viewer's own Carts bring; empty for a Spectator.</param>
public sealed record OpenCountryView(ValueList<RingView> Rings, ValueList<int> Renown, ValueList<EventCartsView> Carts)
{
    /// <summary>At the end of how many Weather cycles each Side wins by Renown, the one that is on counted; 0 for one that isn't about to. Empty in a match that isn't won by it.</summary>
    public ValueList<int> WinsIn { get; init; } = [];

    /// <summary>For how many seconds no Map event is called and no people gives anything; 0 as long as they come.</summary>
    public float NobodyComesFor { get; init; }
}

/// <summary>White stones, among which nobody fights, or an arena.</summary>
/// <param name="SecondsLeft">Until its last stone turns grey; 0 while its event is open.</param>
public readonly record struct RingView(Vector3 Center, float Radius, bool IsArena, float SecondsLeft);

/// <summary>How many Carts of a Side bring a Good to an event.</summary>
public readonly record struct EventCartsView(SideId Side, EntityId Event, DefinitionId Good, int Count);

/// <summary>A place kept free for events, in Build grid cells along x and along z.</summary>
public readonly record struct EventGroundView(Vector3 Position, int CellsX, int CellsZ)
{
    /// <summary>X by Z, in metres.</summary>
    public Vector2 Size => new Vector2(CellsX, CellsZ) * Buildings.BuildGrid.CellSize;
}

/// <summary>The Ramp that is closed until a Map event opens it.</summary>
/// <param name="Ground">Its number in <see cref="MapEventsView.Grounds"/>.</param>
/// <param name="Toll">What each building behind it pays with every settlement once it is open.</param>
/// <param name="Shares">Who gets how much of that.</param>
public sealed record ClosedRampView(int Ground, bool IsOpen, Credits Toll, ValueList<WorkShare> Shares);

/// <summary>A Map event the viewer has heard of.</summary>
/// <param name="Id">What an Order names.</param>
/// <param name="Grounds">Where it is, as numbers in <see cref="MapEventsView.Grounds"/>; none for one that is nowhere in particular.</param>
/// <param name="SecondsLeft">Until its Call, or from then on until its Close.</param>
/// <param name="Contest">How the contest stands; null before the Call.</param>
public sealed record MapEventView(EntityId Id, DefinitionId Event, ValueList<int> Grounds, float SecondsLeft, ContestView? Contest)
{
    public bool IsOpen => Contest != null;

    /// <summary>Which of its places the one with <paramref name="ground"/> as its number in <see cref="MapEventsView.Grounds"/> is, from 0; negative when it is elsewhere.</summary>
    public int NumberOf(int ground)
    {
        for (int i = 0; i < Grounds.Count; i++)
        {
            if (Grounds[i] == ground)
            {
                return i;
            }
        }

        return -1;
    }
}

/// <summary>What everybody hears when an event closes.</summary>
/// <param name="ClosedAt">The tick in which it did.</param>
/// <param name="Sides">Everybody who took part, best first; empty when nobody did.</param>
/// <param name="Contest">How the contest stood at the end, with nothing hidden any more.</param>
public sealed record MapEventEnd(DefinitionId Event, long ClosedAt, ValueList<MapEventShare> Sides, ContestView? Contest = null);

/// <summary>How a Side did and what that brought it.</summary>
/// <param name="Paid">The Credits it got, below zero for what it had to pay.</param>
/// <param name="Goods">How many Goods it got, below zero for what it lost.</param>
/// <param name="Claims">How many Claims it got.</param>
/// <param name="Renown">How much Renown it won, below zero for what it lost.</param>
public readonly record struct MapEventShare(SideId Side, int Score, int Rank, Credits Paid, int Goods = 0, int Claims = 0, int Renown = 0);

/// <summary>What a viewer may know of an open contest. Each kind has its own, beside its rules in Events/Contests, and a line in <see cref="Net.ContestViewCodec"/>.</summary>
public abstract record ContestView;

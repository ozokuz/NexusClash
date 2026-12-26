using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Peoples;

namespace NexusClash.Simulation.Views;

/// <summary>A neutral people as a viewer knows it. Where it lives, what it thinks of whom and why is public; how far a Side is with its wishes is known to those who may order it, and to Spectators.</summary>
/// <param name="Id">What Orders that bring it Goods name.</param>
/// <param name="Ground">Its place, as a number in <see cref="MapEventsView.Grounds"/>.</param>
/// <param name="Building">Its settlement.</param>
/// <param name="Flag">Whose flag flies there; null when nobody's does.</param>
/// <param name="Likings">What it thinks of every Side, in the order of the Sides.</param>
/// <param name="IsRobbed">True once its crates fell out: there is nothing more to rob.</param>
public sealed record PeopleView(EntityId Id, DefinitionId People, int Ground, EntityId Building, SideId? Flag, ValueList<LikingView> Likings, bool IsRobbed)
{
    /// <summary>The Map event that comes after the one that is on or next, for the Side with the flag of a people that sees ahead; null for everybody else, Spectators too.</summary>
    public DefinitionId? Foreseen { get; init; }

    /// <summary>Who stays there and speaks for a Side; null for nobody.</summary>
    public EnvoyView? Envoy { get; init; }

    /// <summary>What it does for the Sides whose envoys asked for it.</summary>
    public ValueList<FavourView> Favours { get; init; } = [];

    /// <summary>What the viewer knows of the complaints it hears; null for a people that hears none.</summary>
    public CourtView? Court { get; init; }

    /// <summary>Whether it is ready to stand between two armies, and where it does; null for a people that never does.</summary>
    public TruceView? Truce { get; init; }

    /// <summary>Where it plays and who watches; null for a people that stays at home.</summary>
    public StageView? Stage { get; init; }

    /// <summary>Its dry river; null for a people without one.</summary>
    public RiverView? River { get; init; }
}

/// <summary>What a people thinks of <paramref name="Side"/>.</summary>
/// <param name="GrudgeCycles">In how many Weather cycles it gets over its grudge; 0 without one.</param>
/// <param name="Notes">The last changes and why, the newest at the end.</param>
/// <param name="Wishes">How far the Side is in this cycle with each wish, in their order; empty for a viewer who can't know.</param>
public sealed record LikingView(SideId Side, int Liking, int GrudgeCycles, ValueList<PeopleNote> Notes, ValueList<WishProgress> Wishes)
{
    /// <summary>What its last envoy brought, which they don't want again; null when none came.</summary>
    public DefinitionId? LastGift { get; init; }
}

/// <summary>For everybody, so that a rival knows what it takes to outdo it.</summary>
/// <param name="Good">What the envoy brought, and how much.</param>
/// <param name="FavoursLeft">How many favours it can still ask for.</param>
public sealed record EnvoyView(SideId Side, EntityId Unit, DefinitionId Good, int Amount, int FavoursLeft);

/// <summary>What they do for a Side because its envoy asked, for everybody to read.</summary>
/// <param name="Against">The rival a gate is shut to; null for the other favours.</param>
/// <param name="Cycles">For how many Weather cycles still, the one that is on counted.</param>
public sealed record FavourView(FavourKind Kind, SideId For, SideId? Against, int Cycles);

/// <summary>The dry river of a people, from edge to edge of the Map.</summary>
/// <param name="IsBack">True while the water is there.</param>
/// <param name="CameIn">The Weather cycle in whose Storm it was there; 0 before.</param>
/// <param name="ComesIn">The Weather cycle in whose Storm it will be, for whoever has been told; 0 for everybody else.</param>
public sealed record RiverView(Vector3 From, Vector3 To, float Width, bool IsBack, int CameIn, int ComesIn);

/// <summary>A court as a viewer knows it: its own complaints and those of it, and for a Spectator all.</summary>
/// <param name="Offences">What the viewer could complain of, the oldest first.</param>
/// <param name="Debts">What has to be paid after verdicts.</param>
public sealed record CourtView(ValueList<Offence> Offences, ValueList<CaseView> Cases, ValueList<CourtDebt> Debts);

/// <summary>A complaint the court is still thinking about.</summary>
/// <param name="Cycles">In how many Weather cycles the verdict comes.</param>
public sealed record CaseView(CourtCase Case, int Cycles);

/// <summary>For everybody, so that nobody dares to try.</summary>
/// <param name="IsReady">True while the Side with the flag can still send them.</param>
/// <param name="Place">Where they go or sit; null while they are at home.</param>
/// <param name="ComesIn">In how many seconds they sit down there; 0 once they do.</param>
/// <param name="LeavesIn">In how many seconds they leave again.</param>
public sealed record TruceView(bool IsReady, Vector3? Place, float ComesIn, float LeavesIn);

/// <summary>For everybody but <paramref name="Crowd"/> and <paramref name="Wanted"/>, which tell how many Workers the host has: 0 for others.</summary>
/// <param name="Host">In whose town it is; null for nobody's.</param>
/// <param name="Last">Who can't invite it before the next cycle.</param>
/// <param name="IsShow">True while it plays, and guests see the town.</param>
/// <param name="CyclesLeft">After how many Weather cycles it leaves as a friend.</param>
public sealed record StageView(SideId? Host, SideId? Last, int Crowd, int Wanted, bool IsShow, bool WasFull, int CyclesLeft);

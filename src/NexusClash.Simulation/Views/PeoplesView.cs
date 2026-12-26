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
    /// <summary>Its dry river; null for a people without one.</summary>
    public RiverView? River { get; init; }
}

/// <summary>What a people thinks of <paramref name="Side"/>.</summary>
/// <param name="GrudgeCycles">In how many Weather cycles it gets over its grudge; 0 without one.</param>
/// <param name="Notes">The last changes and why, the newest at the end.</param>
/// <param name="Wishes">How far the Side is in this cycle with each wish, in their order; empty for a viewer who can't know.</param>
public sealed record LikingView(SideId Side, int Liking, int GrudgeCycles, ValueList<PeopleNote> Notes, ValueList<WishProgress> Wishes);

/// <summary>The dry river of a people, from edge to edge of the Map.</summary>
/// <param name="IsBack">True while the water is there.</param>
/// <param name="CameIn">The Weather cycle in whose Storm it was there; 0 before.</param>
/// <param name="ComesIn">The Weather cycle in whose Storm it will be, for whoever has been told; 0 for everybody else.</param>
public sealed record RiverView(Vector3 From, Vector3 To, float Width, bool IsBack, int CameIn, int ComesIn);

using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;

namespace NexusClash.Simulation.Views;

/// <summary>A Unit that fell and lies wounded, or is carried to a bed; no <see cref="MatchView.Units"/> lists it, as nobody can do anything to it.</summary>
/// <param name="SecondsLeft">How long it still lives where it lies.</param>
/// <param name="Carrier">Who carries it; none while it lies there.</param>
/// <param name="IsFetched">True while somebody is on the way to it or carries it; only its own Team learns the first.</param>
public sealed record WoundedView(EntityId Id, SideId Side, DefinitionId Definition, Vector3 Position, float Yaw, int SecondsLeft, EntityId Carrier, bool IsFetched);

using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;

namespace NexusClash.Simulation.Research;

/// <summary>A strange place of a match (<see cref="StrangePlaceRecord"/>).</summary>
/// <param name="Number">Counts up from 1 in the order they came to be.</param>
/// <param name="KnownBy">The Sides that have seen it since, a bit for each Seat.</param>
/// <param name="IsTaken">True once somebody has found its samples.</param>
/// <param name="TakenKnownBy">The Sides that have seen it since then.</param>
internal readonly record struct StrangePlace(int Number, StrangePlaceKind Kind, Vector3 Position, int KnownBy, bool IsTaken, int TakenKnownBy)
{
    public bool IsKnownTo(SideId side) => (KnownBy & (1 << (int)side)) != 0;

    public bool IsKnownTakenTo(SideId side) => IsTaken && (TakenKnownBy & (1 << (int)side)) != 0;

    public static StrangePlace Walk(IStateWalker walker, StrangePlace place)
    {
        (int number, int kind, Vector3 position, int knownBy, bool isTaken, int takenKnownBy) = (place.Number, (int)place.Kind, place.Position, place.KnownBy, place.IsTaken, place.TakenKnownBy);
        walker.Walk(ref number);
        walker.Walk(ref kind);
        walker.Walk(ref position);
        walker.Walk(ref knownBy);
        walker.Walk(ref isTaken);
        walker.Walk(ref takenKnownBy);
        return new StrangePlace(number, (StrangePlaceKind)kind, position, knownBy, isTaken, takenKnownBy);
    }
}

/// <summary>A packed Field Laboratory between the two who carry it.</summary>
/// <param name="First">Who leads the way, with the samples in hand.</param>
/// <param name="Second">Who goes behind.</param>
/// <param name="Laboratory">Which building it is.</param>
/// <param name="To">Where they set it up.</param>
/// <param name="Hp">What it has left.</param>
/// <param name="IsDown">True when one of them let go, so that it is set up where they are.</param>
internal readonly record struct LaboratoryOnTheWay(EntityId First, EntityId Second, SideId Side, DefinitionId Laboratory, BuildPlacement To, int Hp, Vector3 At, bool IsDown)
{
    public bool IsCarriedBy(EntityId unit) => First == unit || Second == unit;

    public static LaboratoryOnTheWay Walk(IStateWalker walker, LaboratoryOnTheWay carried)
    {
        (int first, int second, int side, int x, int z, int rotation, int hp, Vector3 at, bool isDown) = (carried.First.Value, carried.Second.Value, (int)carried.Side, carried.To.GridX, carried.To.GridZ, (int)carried.To.Rotation, carried.Hp, carried.At, carried.IsDown);
        DefinitionId? laboratory = walker.IsReading ? null : carried.Laboratory;
        walker.Walk(ref first);
        walker.Walk(ref second);
        walker.Walk(ref side);
        walker.Walk(ref laboratory);
        walker.Walk(ref x);
        walker.Walk(ref z);
        walker.Walk(ref rotation);
        walker.Walk(ref hp);
        walker.Walk(ref at);
        walker.Walk(ref isDown);
        return new LaboratoryOnTheWay(new EntityId(first), new EntityId(second), (SideId)side, laboratory!.Value, new BuildPlacement(x, z, (BuildRotation)rotation), hp, at, isDown);
    }
}

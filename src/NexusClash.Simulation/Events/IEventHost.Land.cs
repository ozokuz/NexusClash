using System.Collections.Generic;
using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;

namespace NexusClash.Simulation.Events;

/// <summary>What events do to the ground and to what stands on it (Match.EventLand.cs). None of it touches an HQ.</summary>
internal partial interface IEventHost
{
    /// <summary>Damages every building of any Side within <paramref name="radius"/> of <paramref name="at"/>, but no HQ.</summary>
    void StrikeBuildings(Vector3 at, float radius, int damage);

    /// <summary>Puts a Deposit of <paramref name="good"/> as near <paramref name="near"/> as one fits; with a yield of 0 it holds as much as those of the Map. False when there is no room for one.</summary>
    bool PutDeposit(DefinitionId good, Vector3 near, int yield = 0);

    /// <summary>Gives every Deposit of <paramref name="good"/> within <paramref name="radius"/> of <paramref name="at"/> back <paramref name="perMille"/> of what it held at first, and returns how many there are.</summary>
    int RefillDeposits(DefinitionId good, Vector3 at, float radius, int perMille);

    /// <summary>Up to <paramref name="cells"/> joined cells of the road that most Carts drive on now, in one line; empty where no Cart drives.</summary>
    IReadOnlyList<Vector3> BusiestRoad(int cells);

    /// <summary>Takes away the road at each of <paramref name="cells"/>, and every Cart there with what is on it.</summary>
    /// <returns>How many Carts there were.</returns>
    int EatRoad(IReadOnlyList<Vector3> cells);

    /// <summary>Water comes over <paramref name="points"/>, <paramref name="radius"/> metres round each: it washes away roads and what lies on the ground, nothing grows on the fields there for <paramref name="seconds"/>, and every
    /// building but an HQ takes <paramref name="damage"/> once, though none falls.</summary>
    void Flood(IReadOnlyList<Vector3> points, float radius, int damage, int seconds);

    /// <summary>Nothing grows on field <paramref name="building"/> for <paramref name="seconds"/>.</summary>
    void SpoilField(EntityId building, int seconds);

    /// <summary>The finished fields that can be spoiled now, with the place of each, in entity id order.</summary>
    IReadOnlyList<(EntityId Building, SideId Side, Vector3 Place)> FieldsThatGrow { get; }

    /// <summary>The Deposits of <paramref name="good"/> that hold something, in entity id order.</summary>
    IReadOnlyList<(EntityId Deposit, Vector3 Place)> DepositsOf(DefinitionId good);

    /// <summary>Takes everything out of <paramref name="deposit"/>: some beast ate it. It grows again where such a Deposit does.</summary>
    void StripDeposit(EntityId deposit);

    /// <summary>Everybody on foot within <paramref name="radius"/> of the line through <paramref name="way"/> goes at <paramref name="factor"/> of their pace for <paramref name="seconds"/>.</summary>
    void SlowPeople(IReadOnlyList<Vector3> way, float radius, float factor, float seconds);

    /// <summary>True when <paramref name="point"/> lies on the Map.</summary>
    bool IsOnMap(Vector3 point);

    /// <summary><paramref name="point"/> at the height of the ground there.</summary>
    Vector3 OnGround(Vector3 point);
}

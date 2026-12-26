using System.Collections.Generic;
using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;

namespace NexusClash.Simulation.Events;

/// <summary>What events do to the ground and to what stands on it (Match.EventLand.cs). None of it touches an HQ.</summary>
internal partial interface IEventHost
{
    /// <summary>Damages every building of any Side within <paramref name="radius"/> of <paramref name="at"/>, but no HQ.</summary>
    /// <param name="canFell">False to leave each at least 1 HP.</param>
    void StrikeBuildings(Vector3 at, float radius, int damage, bool canFell);

    /// <summary>Puts a Deposit of <paramref name="good"/> as near <paramref name="near"/> as one fits; with a yield of 0 it holds as much as those of the Map. False when there is no room for one.</summary>
    bool PutDeposit(DefinitionId good, Vector3 near, int yield = 0);

    /// <summary>Gives every Deposit of <paramref name="good"/> within <paramref name="radius"/> of <paramref name="at"/> back <paramref name="perMille"/> of what it held at first, and returns how many there are.</summary>
    int RefillDeposits(DefinitionId good, Vector3 at, float radius, int perMille);

    /// <summary>Up to <paramref name="cells"/> joined cells of the road that most Carts drive on now, in one line; empty where no Cart drives.</summary>
    IReadOnlyList<Vector3> BusiestRoad(int cells);

    /// <summary>Takes away the road at each of <paramref name="cells"/>, and every Cart there with what is on it.</summary>
    /// <returns>How many Carts there were.</returns>
    int EatRoad(IReadOnlyList<Vector3> cells);

    /// <summary>Washes away all roads and everything that lies on the ground within <paramref name="radius"/> of <paramref name="at"/>.</summary>
    void WashAway(Vector3 at, float radius);

    /// <summary>Nothing grows for <paramref name="seconds"/> on the fields (<see cref="BuildingRecord.Field"/>) within <paramref name="radius"/> of <paramref name="at"/>. Returns how many there are.</summary>
    int SpoilFields(Vector3 at, float radius, int seconds);

    /// <summary>The finished fields that can be spoiled now, with the place of each, in entity id order.</summary>
    IReadOnlyList<(EntityId Building, SideId Side, Vector3 Place)> FieldsThatGrow { get; }

    /// <summary>The Deposits of <paramref name="good"/> that hold something, in entity id order.</summary>
    IReadOnlyList<(EntityId Deposit, Vector3 Place)> DepositsOf(DefinitionId good);

    /// <summary>Takes everything out of <paramref name="deposit"/>: some beast ate it. It grows again where such a Deposit does.</summary>
    void StripDeposit(EntityId deposit);

    /// <summary>Everybody on foot within <paramref name="radius"/> of <paramref name="at"/> goes at <paramref name="factor"/> of their pace for <paramref name="seconds"/>.</summary>
    void SlowPeople(Vector3 at, float radius, float factor, float seconds);

    /// <summary>True when <paramref name="point"/> lies on the Map.</summary>
    bool IsOnMap(Vector3 point);

    /// <summary><paramref name="point"/> at the height of the ground there.</summary>
    Vector3 OnGround(Vector3 point);
}

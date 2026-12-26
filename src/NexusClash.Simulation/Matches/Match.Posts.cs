using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Units;

namespace NexusClash.Simulation.Matches;

/// <summary>
/// Whether somebody minds a building: a Watchtower, a Road Gate, a Weather Vane, an Infirmary, an Air Post. One with a single place would be empty at each meal, so its keeper
/// counts for a while (<see cref="PeopleRecord.KeeperAwaySeconds"/>) when it is only out for that, and when it starts late. What a crew makes takes its hands
/// (<see cref="WorkSpeedOf"/>), and stops meanwhile.
/// </summary>
public sealed partial class Match
{
    /// <summary>True while somebody works in <paramref name="building"/> or is about to be back, or it runs without anybody and has the power it needs for that.</summary>
    internal bool IsManned(BuildingState building) => building.IsOperational && (CrewSpeedOf(building) > 0f || HasKeeper(building)) && !StandsWithoutPower(building);

    /// <summary>True for a post with one place whose keeper is in there but doesn't start yet, or out and on its way back in time. One that died, is hurt or was sent elsewhere isn't.</summary>
    private bool HasKeeper(BuildingState building)
    {
        if (Mode.People == null || PlacesOf(building) != 1)
        {
            return false;
        }

        if (_tick < building.Post.KeptUntil && _unitsById.TryGetValue(building.Post.KeeperOut, out UnitState? keeper) && keeper.Side == building.Side
            && keeper is { IsAlive: true, Hurt: null } && (keeper.NeedTrip?.Crew == building.Id || keeper.Crewing == building.Id))
        {
            return true;
        }

        foreach (UnitState unit in _unitsInside)
        {
            if (unit.Inside == building.Id && unit.IsAlive && unit.IsOfCrew && !IsRestingIn(building, unit) && StartsLate(unit) && CrewMemberOf(building, unit.Definition) != null)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary><paramref name="keeper"/> goes out of <paramref name="building"/> for a moment and comes back.</summary>
    private void NoteKeeperOut(BuildingState building, UnitState keeper) =>
        (building.Post.KeeperOut, building.Post.KeptUntil) = (keeper.Id, _tick + (Mode.People!.KeeperAwaySeconds * TickRate.TicksPerSecond));
}

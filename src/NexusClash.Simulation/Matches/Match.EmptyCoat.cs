using System.Linq;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Glades;
using NexusClash.Simulation.Glades.Relics;

namespace NexusClash.Simulation.Matches;

/// <summary>The Empty Coat, a Relic that is a whole crew and chooses its own work (<see cref="WorkAlone"/>).</summary>
public sealed partial class Match
{
    /// <summary>What a full crew gives <paramref name="building"/> while the Coat works there; 0 while it doesn't.</summary>
    private float CoatSpeedOf(BuildingState building, CrewRecord crew)
    {
        foreach (GladeBurden burden in _burdens)
        {
            if (burden.To == building.Id && IsAtWork(burden) && RelicOf(burden)!.PowerOf<WorkAlone>() != null)
            {
                float best = 0f;
                foreach (CrewMemberRecord member in crew.Members)
                {
                    best = SimMath.Max(best, member.Speed);
                }

                return crew.EmptySpeed + (Definitions.GetBuilding(building.Definition).Places * best);
            }
        }

        return 0f;
    }

    /// <summary>The Storm is over, and the Coat goes where most people are missing. While nobody works beside it that may well be where it is.</summary>
    private void MoveCoats()
    {
        foreach (GladeBurden burden in _burdens.Where(burden => burden.IsThere && RelicOf(burden)?.PowerOf<WorkAlone>() != null).ToArray())
        {
            BuildingState? next = _buildings
                .Where(building => building.IsOperational && building.Side != SideId.Neutral && !IsCamp(building.Definition) && CrewOf(building) != null && EmptyPlacesOf(building) > 0)
                .OrderByDescending(EmptyPlacesOf).ThenBy(building => building.Id.Value).FirstOrDefault();
            if (next == null || next.Id == burden.To)
            {
                continue;
            }

            SideId before = HostOf(burden);
            Arrive(burden with { Carrier = EntityId.None, Position = next.Position }, next);
            TellEverybody(ForbiddenNewsKind.CoatMoved, next.Side, null, before, next.Definition);
        }
    }

    /// <summary>How many more could work in <paramref name="building"/>.</summary>
    internal int EmptyPlacesOf(BuildingState building) => PlacesOf(building) - _places.CrewOf(building.Id);
}

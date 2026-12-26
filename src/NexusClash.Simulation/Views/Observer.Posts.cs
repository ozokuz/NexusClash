using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Units;

namespace NexusClash.Simulation.Views;

/// <summary>What a viewer may know of beds, watches and gates.</summary>
public static partial class Observer
{
    private static PostView? PostOf(Match match, BuildingState building)
    {
        BuildingRecord record = match.Definitions.GetBuilding(building.Definition);
        return building.IsUnderConstruction || (record.Watch == null && record.Gate == null && (record.Care == null || match.Mode.Hurt == null)) ? null
            : new PostView(match.IsManned(building), match.IsLampLit(building), WatchRange: match.WatchRangeOf(building) ?? 0f);
    }

    private static CareView? CareOf(Match match, BuildingState building)
    {
        int beds = building.IsUnderConstruction ? 0 : match.BedsIn(building);
        return beds == 0 ? null : new CareView(
            beds == int.MaxValue ? 0 : beds,
            match.BedsTakenIn(building.Id),
            match.Definitions.GetBuilding(building.Definition).Care?.Remedy != null ? building.Works.TreatsWorkersFirst : null);
    }

    private static UnitActivity? HurtActivityOf(Match match, UnitState unit, SideId? viewer) =>
        unit.Hurt is not HurtState hurt ? null
            : hurt.Bed.IsNone ? unit.Mover.IsMoving || unit.IsWorking || unit.Weapon is { Order: not Combat.CombatOrder.Idle } ? null : new UnitActivity(UnitActivityKind.RestingHurt)
            : new UnitActivity(UnitActivityKind.MovingToBed, TryLocate(match, hurt.Bed, viewer, out _) ? DefinitionOf(match, hurt.Bed) : null);
}

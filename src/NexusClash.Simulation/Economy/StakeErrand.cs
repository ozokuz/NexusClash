using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;

namespace NexusClash.Simulation.Economy;

/// <summary>
/// A Worker's Order about a stake: to set one for <see cref="Building"/> at <see cref="Placement"/>, or to pull out <see cref="Stake"/>
/// when it names one. It ends with the Order, so a Worker sent elsewhere first does neither.
/// </summary>
internal readonly record struct StakeErrand(EntityId Unit, DefinitionId Building, BuildPlacement Placement, EntityId Stake)
{
    public bool IsPull => !Stake.IsNone;

    internal static StakeErrand Walk(IStateWalker walker, StakeErrand errand)
    {
        int unit = errand.Unit.Value;
        string building = errand.Building.Value ?? string.Empty;
        int gridX = errand.Placement.GridX;
        int gridZ = errand.Placement.GridZ;
        int rotation = (int)errand.Placement.Rotation;
        int stake = errand.Stake.Value;
        walker.Walk(ref unit);
        walker.Walk(ref building);
        walker.Walk(ref gridX);
        walker.Walk(ref gridZ);
        walker.Walk(ref rotation);
        walker.Walk(ref stake);
        return new StakeErrand(
            new EntityId(unit),
            building.Length == 0 ? default : new DefinitionId(building),
            new BuildPlacement(gridX, gridZ, (BuildRotation)rotation),
            new EntityId(stake));
    }
}

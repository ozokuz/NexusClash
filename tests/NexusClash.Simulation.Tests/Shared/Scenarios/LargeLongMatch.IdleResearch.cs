using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Units;

namespace NexusClash.Simulation.Tests.Shared.Scenarios;

/// <summary>The Capitals of a match with research, where nobody knows or studies anything: what tells the cost of the rules from that of the buildings and people.</summary>
internal static partial class LargeLongMatch
{
    /// <summary>Stands what <paramref name="side"/> has only through research in <paramref name="atWork"/> on the same places. It is copied, as most of it may not be placed without its technology.</summary>
    private static void AddIdleResearch(Match match, SideId side, Match? atWork)
    {
        if (atWork == null)
        {
            return;
        }

        // All that comes before research is staged alike, so what is left over is what research adds.
        List<BuildingState> buildings = [.. atWork.Buildings.Where(building => building.Side == side).Skip(match.Buildings.Count(building => building.Side == side))];
        List<UnitState> units = [.. atWork.Units.Where(unit => unit.Side == side).Skip(match.Units.Count(unit => unit.Side == side))];
        foreach (BuildingState building in buildings)
        {
            // A hoist brings its foot along.
            if (match.Buildings.Any(here => here.Definition == building.Definition && here.Placement == building.Placement))
            {
                continue;
            }

            if (building.Definition == _pit)
            {
                DepositState under = match.Deposits.MinBy(deposit => Vector3.DistanceSquared(deposit.Position, building.Position))!;
                match.ExtractFromDeposit(under.Id, under.RemainingYield);
            }

            EntityId added = match.AddBuilding(side, building.Definition, building.Placement, building.IsUnderConstruction);
            if (building.Definition == new DefinitionId("generator"))
            {
                match.StageGoods(added, StoreRole.InTray, match.ActiveRecipeOf(match.GetBuilding(added))!.Inputs.Times(50));
            }
        }

        foreach (UnitState unit in units)
        {
            match.SpawnUnit(side, unit.Definition, unit.Position);
        }
    }
}

using System.Linq;
using NexusClash.Simulation;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Views;

namespace NexusClash.Match;

/// <summary>What a building costs a Side as things are now, for the build bar and the placement.</summary>
public sealed partial class MatchController
{
    /// <summary>What <paramref name="side"/> pays in Goods for its next <paramref name="type"/>, as far as the viewer knows it.</summary>
    public GoodAmounts BillFor(SideId side, DefinitionId type)
    {
        GoodAmounts cost = Config.GetBuildingCost(type);
        return cost.IsEmpty || Definitions?.Buildings.FirstOrDefault(building => building.Id == type) is not BuildingRecord record || LastView is not MatchView view
            ? cost : BuildBill.AsSeen(view, Definitions, Config.PlayedMode, side, record);
    }
}

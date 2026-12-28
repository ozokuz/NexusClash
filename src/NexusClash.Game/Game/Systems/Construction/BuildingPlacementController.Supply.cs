using NexusClash.Match;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Views;
using NexusClash.World;

namespace NexusClash.Systems.Construction;

/// <summary>For the placing hint: how much a Resource Station would have in its reach. Read from the view, so it counts only what the Team knows of, on a LAN Guest as well.</summary>
public sealed partial class BuildingPlacementController
{
    /// <summary>"630 Wood known in reach, in 21 Deposits"; empty for what is no Station.</summary>
    public string SupplyText { get; private set; } = string.Empty;

    private string SupplyTextOf(MatchController? match)
    {
        if (match is not { LastView: MatchView view, Definitions: MatchDefinitions definitions } || definitions.GetBuilding(_activeBuildingType) is not { StationGood: DefinitionId good } station)
        {
            return string.Empty;
        }

        var supply = StationSupply.At(view, definitions, match.StartSettings(), _activeBuildingType, _lastValidation.PlacementPosition.ToNumerics());
        return station.GathersAroundDeposits ? $"{supply.Deposits} known {Deposits(supply)} in reach"
            : supply.Deposits == 0 ? $"No {match.Config.Goods.GetDisplayName(good)} known in reach"
            : $"{supply.Amount} {match.Config.Goods.GetDisplayName(good)} known in reach, in {supply.Deposits} {Deposits(supply)}";

        static string Deposits(StationSupply supply) => supply.Deposits == 1 ? "Deposit" : "Deposits";
    }

    /// <summary>How far the ring round the ghost of a Station reaches: as far as its Workers go for anything they gather there.</summary>
    private float StationReachOf(MatchController? match) => match is { Definitions: MatchDefinitions definitions }
        ? definitions.Rules.StationReachOf(definitions.GetBuilding(_activeBuildingType), definitions.WorldOf(match.StartSettings()))
        : match?.Config?.ResourceStationDepositRange ?? 12f;
}

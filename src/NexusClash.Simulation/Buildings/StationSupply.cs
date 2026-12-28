using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Views;

namespace NexusClash.Simulation.Buildings;

/// <summary>What a Resource Station has in its reach, as far as a viewer knows: Deposits its Team found, with what was left in them when it last looked.</summary>
/// <param name="Deposits">How many its Workers would gather at.</param>
/// <param name="Amount">How much of its Good they hold together; 0 for a Station that leaves them as they are (<see cref="BuildingRecord.GathersAroundDeposits"/>).</param>
public readonly record struct StationSupply(int Deposits, int Amount)
{
    /// <summary>The supply of a <paramref name="station"/> with its middle at <paramref name="position"/>, whether it stands there or is only planned.</summary>
    public static StationSupply At(MatchView view, MatchDefinitions definitions, MatchStartSettings settings, DefinitionId station, Vector3 position)
    {
        System.ArgumentNullException.ThrowIfNull(view);
        System.ArgumentNullException.ThrowIfNull(definitions);
        System.ArgumentNullException.ThrowIfNull(settings);
        BuildingRecord record = definitions.GetBuilding(station);
        MatchModeRecord mode = definitions.ModeOrDefault(settings.Mode);
        EnvironmentRecord environment = definitions.WorldOf(settings);
        int deposits = 0;
        int amount = 0;
        foreach (DepositView deposit in view.Deposits)
        {
            FillRecord? fill = environment.FindFill(deposit.Fill);
            float reach = definitions.Rules.StationReachTo(fill);
            Vector2 way = new(deposit.Position.X - position.X, deposit.Position.Z - position.Z);
            bool isGathered = SimMath.LengthSquared(way) <= reach * reach && record.GathersAt(deposit.Good) && deposit is { IsDepleted: false, IsForStations: true, Youth: DepositYouth.None }
                && (fill != null ? deposit.MaxYield > 0 : environment.GatherSpeedOf(deposit.Good) > 0f) && !(mode.Economy != null && IsTaken(view, deposit));
            if (isGathered)
            {
                deposits++;
                amount += record.GathersAroundDeposits ? 0 : deposit.Yield;
            }
        }

        return new StationSupply(deposits, amount);
    }

    /// <summary>True for a Deposit under a building, which in a mode with an economy has it to itself.</summary>
    private static bool IsTaken(MatchView view, DepositView deposit)
    {
        Vector2 half = deposit.Footprint * 0.5f;
        foreach (BuildingView building in view.Buildings)
        {
            if (PlacementPreview.FootprintsOverlap(deposit.Position, half.X, half.Y, building.Position, building.Footprint))
            {
                return true;
            }
        }

        return false;
    }
}

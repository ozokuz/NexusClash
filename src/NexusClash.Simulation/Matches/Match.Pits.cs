using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;

namespace NexusClash.Simulation.Matches;

/// <summary>Pits under Deposits that are used up (<see cref="PitRecord"/>): what holds them up, and how they fall in.</summary>
public sealed partial class Match
{
    /// <summary>How many seconds are left until <paramref name="building"/> falls in; null while its roof is held up.</summary>
    internal int? SecondsToFallIn(BuildingState building) =>
        building.KnowHow.TicksWithoutProps > 0 && PitOf(building) is PitRecord pit
            ? (int)SimMath.Ceiling(TickRate.SecondsOf(SimMath.Max(0, (int)TicksOf(pit.FallsInAfterSeconds) - building.KnowHow.TicksWithoutProps))) : null;

    private PitRecord? PitOf(BuildingState building) => Definitions.GetBuilding(building.Definition).KnowHow?.Pit;

    /// <summary>One tick of a pit: it counts how long nothing has held it up, once it has had its first props, and falls in when that is too long.</summary>
    private void TickPit(BuildingState building, PitRecord pit)
    {
        if (!building.IsStanding || _stores?.At(building.Id)?.InTray is not GoodsStore tray)
        {
            return;
        }

        KnowHowState state = building.KnowHow;
        if (building.AutomaticFactory is { IsProducing: true } || tray.Held(_stores.IndexOf(pit.Props)) > 0)
        {
            state.HadProps = true;
            state.TicksWithoutProps = 0;
        }
        else if (state.HadProps && ++state.TicksWithoutProps >= TicksOf(pit.FallsInAfterSeconds))
        {
            FallIn(building);
        }
    }

    /// <summary>Everybody gets out, what was in it lies around, and the Deposit under it is lost for good.</summary>
    private void FallIn(BuildingState pit)
    {
        Evacuate(pit);
        foreach (DepositState deposit in _deposits)
        {
            if (deposit.IsDepleted && DepositSites.StandsOver(pit.Position, pit.Footprint, deposit.Position))
            {
                deposit.Youth = DepositYouth.FallenIn;
            }
        }

        _tickEvents.Add(new PitFellIn(_tick, pit.Side, pit.Position, pit.Id));
        Remove(pit);
    }

    /// <summary>True when a building at <paramref name="position"/> has a used-up Deposit all under itself that one of its recipes is for, and that <paramref name="side"/> knows of: nobody finds one by trying.</summary>
    private bool StandsOnUsedUp(SideId side, DefinitionId building, System.Numerics.Vector3 position, System.Numerics.Vector2 footprint)
    {
        foreach (FactoryRecipeRecord recipe in Definitions.RecipesOf(building))
        {
            if (CanRunAt(building, position, footprint, recipe, deposit => KnowsUsedUp(side, deposit)))
            {
                return true;
            }
        }

        return false;
    }
}

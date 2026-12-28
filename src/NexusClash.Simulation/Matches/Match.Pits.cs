using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;

namespace NexusClash.Simulation.Matches;

/// <summary>
/// Pits under Deposits that are used up (<see cref="PitRecord"/>) and furnaces that may not go cold (<see cref="FurnaceRecord"/>): what keeps them, and how they are lost without it.
/// </summary>
public sealed partial class Match
{
    /// <summary>How many seconds are left until <paramref name="building"/> falls in or cracks; null while it has what it needs.</summary>
    internal int? SecondsToFallIn(BuildingState building) =>
        building.KnowHow.TicksWithoutProps > 0 && Definitions.GetBuilding(building.Definition).KnowHow is KnowHowRecord record
            ? (int)SimMath.Ceiling(TickRate.SecondsOf(SimMath.Max(0, (int)TicksOf(record.Pit?.FallsInAfterSeconds ?? record.Furnace!.CracksAfterSeconds) - building.KnowHow.TicksWithoutProps))) : null;

    /// <summary>The Good without which <paramref name="building"/> is lost: the props of a pit, or the fuel of a furnace. Null for any other building.</summary>
    internal DefinitionId? KeptBy(BuildingState building) => Definitions.GetBuilding(building.Definition).KnowHow switch
    {
        { Pit: PitRecord pit } => pit.Props,
        { Furnace: not null } => building.AutomaticFactory?.Recipe is DefinitionId id && Definitions.TryGetRecipe(id, out FactoryRecipeRecord? recipe) ? recipe.Fuel : null,
        _ => null,
    };

    /// <summary>One tick of a pit or a furnace: it counts how long it has gone without <paramref name="props"/>, once it has had its first, and is lost when that is too long.</summary>
    private void TickUpkeep(BuildingState building, DefinitionId? props, int patience)
    {
        if (!building.IsStanding || _stores?.At(building.Id)?.InTray is not GoodsStore tray)
        {
            return;
        }

        KnowHowState state = building.KnowHow;
        if (building.AutomaticFactory is { IsProducing: true } || (props is DefinitionId good && tray.Held(_stores.IndexOf(good)) > 0))
        {
            state.HadProps = true;
            state.TicksWithoutProps = 0;
        }
        else if (state.HadProps && ++state.TicksWithoutProps >= TicksOf(patience))
        {
            LoseUnkept(building);
        }
    }

    /// <summary>Everybody gets out, what was in it lies around, and the Deposit under a pit is lost for good.</summary>
    private void LoseUnkept(BuildingState building)
    {
        Evacuate(building);
        foreach (DepositState deposit in _deposits.Near(building.Position, building.Footprint.X * 0.5f, building.Footprint.Y * 0.5f))
        {
            if (deposit.IsDepleted && DepositSites.StandsOver(building.Position, building.Footprint, deposit.Position))
            {
                deposit.Youth = DepositYouth.FallenIn;
            }
        }

        _tickEvents.Add(new PitFellIn(_tick, building.Side, building.Position, building.Id, Definitions.GetBuilding(building.Definition).KnowHow?.Furnace != null));
        Remove(building);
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

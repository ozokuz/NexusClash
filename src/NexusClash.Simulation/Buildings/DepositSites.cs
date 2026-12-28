using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Navigation;
using NexusClash.Simulation.Views;

namespace NexusClash.Simulation.Buildings;

/// <summary>
/// Buildings that stand on a Deposit, such as a Smelter on a gas vent. A building may when one of its recipes is for that
/// (<see cref="FactoryRecipeRecord.OnDeposit"/>), and then all of the Deposit has to lie under it. Any other Deposit
/// keeps buildings away. The match and a viewer's preview both ask here.
/// </summary>
public static class DepositSites
{
    /// <summary>How far a Deposit may reach past the building over it: float slack, far below a cell.</summary>
    private const float CoverTolerance = 0.01f;

    /// <summary>
    /// The recipe <paramref name="building"/> would start with at <paramref name="placement"/>, its middle at
    /// <paramref name="position"/>, as far as <paramref name="view"/> tells (<see cref="MatchDefinitions.FirstRecipeOf"/>). Null for a building without recipes.
    /// </summary>
    public static FactoryRecipeRecord? RecipeAt(
        MatchView view, MatchDefinitions definitions, MatchStartSettings settings, DefinitionId building, Vector3 position, BuildPlacement placement)
    {
        System.ArgumentNullException.ThrowIfNull(view);
        System.ArgumentNullException.ThrowIfNull(definitions);
        System.ArgumentNullException.ThrowIfNull(settings);
        Vector2 half = BuildGrid.FootprintOf(definitions.GetBuilding(building), placement.Rotation) * 0.5f;
        EnvironmentRecord environment = definitions.EnvironmentOrDefault(settings.Environment).PlayedIn(definitions.ModeOrDefault(settings.Mode).Id);
        return definitions.FirstRecipeOf(building, environment, recipe => recipe.OnDeposit is not DefinitionId good || CoversOne(good));

        bool CoversOne(DefinitionId good)
        {
            foreach (DepositView deposit in view.Deposits)
            {
                if (Offers(definitions.GetBuilding(building), deposit.IsDepleted, deposit.Youth) && deposit.PlaceGood == good && Covers(position, half, deposit.Position, deposit.Footprint))
                {
                    return true;
                }
            }

            return false;
        }
    }

    /// <summary>Whether a Deposit has anything for a <paramref name="building"/> over it: most need one with something in it, and a pit (<see cref="PitRecord"/>) an empty one where none has fallen in yet.</summary>
    internal static bool Offers(BuildingRecord building, bool isDepleted, DepositYouth youth) =>
        building.KnowHow?.Pit == null ? !isDepleted : isDepleted && youth != DepositYouth.FallenIn;

    /// <summary>True when <paramref name="view"/> shows a building that stands on the Deposit of <paramref name="good"/> at <paramref name="deposit"/>, or a site for one.</summary>
    public static bool IsBuiltOver(MatchView view, MatchDefinitions definitions, DefinitionId good, Vector3 deposit)
    {
        System.ArgumentNullException.ThrowIfNull(view);
        System.ArgumentNullException.ThrowIfNull(definitions);
        foreach (BuildingView building in view.Buildings)
        {
            if (StandsOver(building.Position, building.Footprint, deposit) && definitions.StandsOn(building.Definition, good))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>True when a building at <paramref name="building"/> stands over the middle of <paramref name="deposit"/>.</summary>
    internal static bool StandsOver(Vector3 building, Vector2 footprint, Vector3 deposit) => Covers(building, footprint * 0.5f, deposit, Vector2.Zero);

    /// <summary>
    /// What a <paramref name="deposit"/> that is a place of <paramref name="good"/>, or of none (<see cref="DepositState.PlaceGood"/>), says to a <paramref name="building"/> on <paramref name="place"/>
    /// that keeps <paramref name="padding"/> clear of the others. A place that <paramref name="isCell"/> is one cell of
    /// such a building, which alone can't cover the Deposit and needn't.
    /// </summary>
    internal static PlacementRejection Check(
        MatchDefinitions definitions, DefinitionId building, bool isCell, NavFootprint place, DefinitionId? good, NavFootprint deposit, float padding)
    {
        bool isClear = SimMath.Abs(place.Center.X - deposit.Center.X) >= (place.Size.X + deposit.Size.X) * 0.5f + padding
            || SimMath.Abs(place.Center.Z - deposit.Center.Z) >= (place.Size.Y + deposit.Size.Y) * 0.5f + padding;
        if (isClear)
        {
            return PlacementRejection.None;
        }

        if (good is not DefinitionId known || !definitions.StandsOn(building, known))
        {
            return PlacementRejection.BlockedByDeposit;
        }

        return isCell || Covers(place.Center, place.Size * 0.5f, deposit.Center, deposit.Size) ? PlacementRejection.None : PlacementRejection.DepositNotCovered;
    }

    /// <summary>True when all of a Deposit at <paramref name="deposit"/> lies under a building around <paramref name="center"/>, <paramref name="half"/> its size.</summary>
    internal static bool Covers(Vector3 center, Vector2 half, Vector3 deposit, Vector2 depositFootprint) =>
        SimMath.Abs(center.X - deposit.X) <= half.X - depositFootprint.X * 0.5f + CoverTolerance
        && SimMath.Abs(center.Z - deposit.Z) <= half.Y - depositFootprint.Y * 0.5f + CoverTolerance;
}

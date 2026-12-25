using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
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
                if (!deposit.IsDepleted && deposit.Good == good && Covers(position, half, deposit.Position, settings.DepositFootprint))
                {
                    return true;
                }
            }

            return false;
        }
    }

    /// <summary>True when <paramref name="view"/> shows a building that stands on the Deposit of <paramref name="good"/> at <paramref name="deposit"/>, or a site for one.</summary>
    public static bool IsBuiltOver(MatchView view, MatchDefinitions definitions, DefinitionId good, Vector3 deposit)
    {
        System.ArgumentNullException.ThrowIfNull(view);
        System.ArgumentNullException.ThrowIfNull(definitions);
        foreach (BuildingView building in view.Buildings)
        {
            if (definitions.StandsOn(building.Definition, good) && Covers(building.Position, building.Footprint * 0.5f, deposit, Vector2.Zero))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// What a Deposit of <paramref name="good"/> at <paramref name="deposit"/> says to a footprint of
    /// <paramref name="building"/> around <paramref name="center"/>, <paramref name="half"/> its size, that keeps
    /// <paramref name="padding"/> clear of the others. With <paramref name="partOf"/> the footprint is one cell of
    /// such a building, which alone can't cover the Deposit and needn't.
    /// </summary>
    internal static PlacementRejection Check(
        MatchDefinitions definitions, DefinitionId building, DefinitionId? partOf, Vector3 center, Vector2 half, DefinitionId good, Vector3 deposit, Vector2 depositFootprint, float padding)
    {
        bool isClear = SimMath.Abs(center.X - deposit.X) >= half.X + depositFootprint.X * 0.5f + padding
            || SimMath.Abs(center.Z - deposit.Z) >= half.Y + depositFootprint.Y * 0.5f + padding;
        if (isClear)
        {
            return PlacementRejection.None;
        }

        if (!definitions.StandsOn(partOf ?? building, good))
        {
            return PlacementRejection.BlockedByDeposit;
        }

        return partOf != null || Covers(center, half, deposit, depositFootprint) ? PlacementRejection.None : PlacementRejection.DepositNotCovered;
    }

    /// <summary>True when all of a Deposit at <paramref name="deposit"/> lies under a building around <paramref name="center"/>, <paramref name="half"/> its size.</summary>
    internal static bool Covers(Vector3 center, Vector2 half, Vector3 deposit, Vector2 depositFootprint) =>
        SimMath.Abs(center.X - deposit.X) <= half.X - depositFootprint.X * 0.5f + CoverTolerance
        && SimMath.Abs(center.Z - deposit.Z) <= half.Y - depositFootprint.Y * 0.5f + CoverTolerance;
}

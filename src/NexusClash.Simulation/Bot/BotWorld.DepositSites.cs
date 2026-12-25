using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;

namespace NexusClash.Simulation.Bot;

/// <summary>What the match's Environment changes for the Bot: how fast each Raw resource gathers, and which Deposits it can build on.</summary>
internal sealed partial class BotWorld
{
    /// <summary>How fast a Station for <paramref name="good"/> gathers here, as a share of the usual speed: one that leaves the Deposits alone always at its usual one.</summary>
    public float GatherSpeedOf(DefinitionId good) => Roster.GathersAroundDeposits(good) ? 1f : Match.Environment.GatherSpeedOf(good);

    /// <summary>
    /// When a Bot goes all in whose plan doesn't say (<see cref="BotPlanRecord.AllInAfterSeconds"/>): never, unless its Faction
    /// gathers something slowly here. Equal Sides then wear each other down no faster than they recover.
    /// </summary>
    public float? SlowAllInAfterSeconds => Roster.StationGoods.Any(good => GatherSpeedOf(good) < 1f) ? Tuning.SlowAllInAfterSeconds : null;

    /// <summary>True when <paramref name="building"/> has recipes and every one is for a Deposit: elsewhere it would stand still.</summary>
    public bool RunsOnlyOnDeposits(DefinitionId building)
    {
        ValueList<FactoryRecipeRecord> recipes = Match.Definitions.RecipesOf(building);
        return recipes.Count > 0 && recipes.All(recipe => recipe.OnDeposit != null);
    }

    /// <summary>
    /// The Deposits of <paramref name="good"/> near enough to its HQ for the Bot to build on, without those it knows a building
    /// on, in the order its Workers reach them.
    /// </summary>
    public List<DepositState> DepositsToBuildOn(DefinitionId good)
    {
        if (Hq is not BuildingState hq)
        {
            return [];
        }

        List<(float Meters, DepositState Deposit)> found = [];
        foreach (DepositState deposit in Match.Deposits)
        {
            if (deposit.IsDepleted || deposit.Good != good || HorizontalDistance(hq.Position, deposit.Position) > Tuning.DepositSiteMaxDistance || IsKnownBuiltOver(deposit))
            {
                continue;
            }

            float meters = ApproachFromHq(hq, deposit.Position, Match.Settings.DepositFootprint);
            if (meters <= Tuning.DepositSiteMaxDistance)
            {
                found.Add((meters, deposit));
            }
        }

        return [.. found.OrderBy(entry => entry.Meters).Select(entry => entry.Deposit)];
    }

    /// <summary>True when the Side has a factory running <paramref name="recipe"/>, or could still build one where it runs.</summary>
    private bool CanRunSomewhere(FactoryRecipeRecord recipe, int depth) =>
        recipe.OnDeposit is not DefinitionId good
        || _buildings.Exists(building => building.IsAlive && Match.ActiveRecipeOf(building) == recipe)
        || (DepositsToBuildOn(good).Count > 0 && CanEverGet(BuildingCost(recipe.Factory), 1, depth + 1));

    private bool IsKnownBuiltOver(DepositState deposit)
    {
        foreach (BuildingState building in Match.Buildings)
        {
            if (building.IsAlive && (building.Side == Side || Match.Fog.HasDiscovered(Side, building.Id))
                && DepositSites.Covers(building.Position, building.Footprint * 0.5f, deposit.Position, Vector2.Zero))
            {
                return true;
            }
        }

        return false;
    }
}

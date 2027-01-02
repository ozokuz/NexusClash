using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Simulation.Bot;

/// <summary>Where Goods lie in stores, haulers serve only what stands within the circle of an HQ or a Depot, and only there can a building pay for what it trains. There is little room in one.</summary>
internal sealed partial class BotPlacementPlanner
{
    /// <summary>True for a building that Goods have to come to as long as it stands. A home or a Shelter needs them only while it is built.</summary>
    private static bool NeedsHaulers(BotWorld w, DefinitionId type)
    {
        BuildingRecord building = w.Match.Definitions.GetBuilding(type);
        return w.Match.Stores != null && ((building.Housing == 0 && building.Shelter == null) || w.Match.Definitions.RecipesOf(type).Count > 0);
    }

    /// <summary>Places what needs haulers within the circle of <paramref name="ownHq"/>, and anything else just outside it. False where neither matters, and when there is no site.</summary>
    private bool TryPlaceByCircle(BotWorld w, DefinitionId type, BuildingState ownHq, float baseAngle) =>
        w.Match.Stores is { Rules.DepotReach: float reach }
        && (NeedsHaulers(w, type)
            ? TryPlaceOnRings(w, type, ownHq, baseAngle, _nearHqRadii, RingAngleSteps, maxDistance: reach)
            : TryPlaceOnRings(w, type, ownHq, baseAngle, _nearHqRadii, RingAngleSteps, minDistance: reach));

    /// <summary>True when no hauler would bring what <paramref name="recipe"/> takes to <paramref name="deposit"/>, while its building could run elsewhere on what one more building at most brings in.</summary>
    private static bool IsCutOffAt(BotWorld w, FactoryRecipeRecord recipe, Vector3 deposit, BuildingState hq)
    {
        if (w.Match.Stores is not { Rules.DepotReach: float reach } || recipe.Inputs.Count == 0 || BotWorld.HorizontalDistance(deposit, hq.Position) <= reach)
        {
            return false;
        }

        SupplyChains chains = new(w);
        return w.Match.Definitions.RecipesOf(recipe.Factory).Any(other => other is { OnDeposit: null, NeedsPower: false } && w.Match.MayMake(w.Side, other.Id).IsAllowed
            && other.Inputs.All(input => chains.StepsTo(input.Good, []) is { Count: <= 1 }));
    }
}

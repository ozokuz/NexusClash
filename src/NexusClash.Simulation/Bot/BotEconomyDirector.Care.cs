using System.Linq;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;

namespace NexusClash.Simulation.Bot;

/// <summary>
/// Keeps the Units of a Faction that wants Goods used on them, such as Maintenance Kits, from being without for good: the Bot has one building where that is done,
/// lets a factory that can make them do so while it has too few, and joins both to its HQ with a road where its Faction carries on roads only.
/// </summary>
internal sealed partial class BotEconomyDirector
{
    /// <summary>The building to place next for what is used on its Units; null when nothing is, or there is one.</summary>
    private static BuildingRecord? CareBuildingDue(BotWorld w)
    {
        if (w.Match.CareOf(w.Side) == null)
        {
            return null;
        }

        BuildingRecord? due = null;
        foreach (DefinitionId id in w.Match.FactionOf(w.Side).Buildings)
        {
            BuildingRecord record = w.Match.Definitions.GetBuilding(id);
            if (record.CareBatch > 0 && w.CountBuildings(id) > 0)
            {
                return null;
            }

            due ??= record is { CareBatch: > 0, Buildable: true } && w.MayPlace(id) ? record : null;
        }

        return due;
    }

    public static void TickCare(BotWorld w)
    {
        if (w.Match.CareOf(w.Side) is not NeedRecord need || w.Hq is not BuildingState hq)
        {
            return;
        }

        BuildingState? place = w.Buildings.FirstOrDefault(building => IsReady(building) && w.Match.Definitions.GetBuilding(building.Definition).CareBatch > 0);
        if (place != null)
        {
            JoinByRoad(w, hq, place);
        }

        // It keeps on until there is some for everybody, and then makes again what it made before. That stops at a share of its HQ:
        // an HQ full of Ammo takes nothing else in, and its Metal would be gone.
        int units = w.Match.UnitCountOf(w.Side);
        int most = w.Match.Stores?.At(hq.Id)?.Depot is GoodsStore depot ? (int)(depot.Room * w.Tuning.CareHqShare) : int.MaxValue;
        int have = need.Choices.Sum(choice => w.Stockpile[choice.Good] / choice.Amount);
        foreach (BuildingState factory in w.Buildings)
        {
            if (!IsReady(factory) || factory.AutomaticFactory is not { Recipe: DefinitionId runs }
                || w.Match.Definitions.RecipesOf(factory.Definition).FirstOrDefault(recipe => need.Choices.Any(choice => choice.Good == recipe.MainGood) && w.Match.MayMake(w.Side, recipe.Id).IsAllowed) is not FactoryRecipeRecord wanted)
            {
                continue;
            }

            JoinByRoad(w, hq, factory);
            if (place != null)
            {
                // Straight there as well: a full HQ takes nothing in to hand on.
                JoinByRoad(w, factory, place);
            }

            FactoryRecipeRecord usual = w.Match.Definitions.RecipesOf(factory.Definition).First();
            DefinitionId next = have < units * w.Tuning.CareLowShare ? wanted.Id : have >= units ? usual.Id : runs;
            if (next != runs)
            {
                w.Submit(MatchOrder.SwitchRecipe(w.Side, factory.Id, next));
            }

            bool isEnough = next == usual.Id && w.Stockpile[usual.MainGood] >= most;
            if (factory.AutomaticFactory.IsPaused != isEnough)
            {
                w.Submit(MatchOrder.ForBuilding(MatchOrderKind.PauseAutomaticFactory, w.Side, factory.Id, isEnough ? 1 : 0));
            }

            return;
        }
    }

    private static bool IsReady(BuildingState building) => building is { IsAlive: true, IsUnderConstruction: false, IsDeconstructing: false };
}

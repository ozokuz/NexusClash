using System;
using Godot;
using NexusClash.Data;
using NexusClash.Entities.Buildings;
using NexusClash.Entities.Units;
using NexusClash.Factions;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Systems.Construction;
using NexusClash.Systems.Goods;
using NexusClash.Tools;

namespace NexusClash.Tests.Shared;

/// <summary>
/// Clankers whose buildings help those they touch, in the default match rules for as long as the returned token lives:
/// their Ore Station gathers Honey around any Deposit, and their HQ brings Workers, sooner for 4 Honey. The Turret
/// fits the HQ and the Ore Station.
/// </summary>
internal static class KeepersRules
{
    public static readonly DefinitionId Honey = new("test_honey");

    public static IDisposable Install()
    {
        MatchRulesResource rules = MatchConfig.LoadDefaultRules();
        var restore = new Restore(rules, rules.GoodCatalog, rules.FactionCatalog, rules.BuildingCatalog, rules.UnitCatalog);
        rules.GoodCatalog = new GoodCatalogResource
        {
            Goods =
            [
                .. Array.ConvertAll<DefinitionId, GoodDefinition>([.. MatchGoods.Shipped.All], good => GoodCatalog.GetDefinition(good)!),
                new GoodDefinition { Id = Honey.Value, DisplayName = "Honey", Use = "Test Good", BarColor = new Color(0.95f, 0.7f, 0.15f) },
            ],
        };
        MatchRulesResource changed = TestCatalogs.RulesWithChanged(
            [
                TestCatalogs.CopyBuilding(BuildingIds.Hq, hq =>
                {
                    hq.Housing = 20;
                    hq.ArrivingUnit = UnitIds.Worker.Value;
                    hq.ArrivalSeconds = 40f;
                    hq.ArrivalPrice = new ArrivalPriceDefinition { Good = Honey.Value, Amount = 4, TimeCut = 0.5f };
                }),
                TestCatalogs.CopyBuilding(BuildingIds.OreStation, press =>
                {
                    press.DisplayName = "Honey Press";
                    press.StationGood = Honey.Value;
                    press.GathersAroundDeposits = true;
                }),
            ],
            [TestCatalogs.CopyUnit(UnitIds.Worker, unit => unit.GatherGoods = [.. unit.GatherGoods, Honey.Value])]);
        rules.BuildingCatalog = changed.BuildingCatalog;
        rules.UnitCatalog = changed.UnitCatalog;
        var clankers = (FactionDefinition)rules.FactionCatalog!.Factions[0].Duplicate();
        clankers.Neighbours = new NeighboursDefinition
        {
            Share = 0.08f,
            FittingShare = 0.16f,
            MostCounted = 6,
            LeastDamageTaken = 0.04f,
            Fitting =
            [
                new FittingPairDefinition { One = BuildingIds.Turret.Value, Other = BuildingIds.Hq.Value },
                new FittingPairDefinition { One = BuildingIds.Turret.Value, Other = BuildingIds.OreStation.Value },
            ],
        };
        rules.FactionCatalog = new FactionCatalogResource { Factions = [clankers] };
        return restore;
    }

    /// <summary>Moves the preview around <paramref name="side"/>'s HQ to the first spot where it can stand and touches a neighbour.</summary>
    public static Vector3 FindTouchingSpot(MatchController match, BuildingPlacementController placement, SideId side)
    {
        Vector3 hq = (side == SideId.Cyan ? match.PlayerHq! : match.OrangeHq!).GlobalPosition;
        for (int x = -6; x <= 6; x++)
        {
            for (int z = -6; z <= 6; z++)
            {
                placement.UpdatePreviewAt(hq + new Vector3(x, 0f, z), new Vector2(400f, 300f));
                if (placement.Neighbours != null)
                {
                    return hq + new Vector3(x, 0f, z);
                }
            }
        }

        throw new InvalidOperationException("No free spot touches the HQ.");
    }

    private sealed class Restore(
        MatchRulesResource rules, GoodCatalogResource? goods, FactionCatalogResource? factions, BuildingCatalogResource? buildings, UnitCatalogResource? units) : IDisposable
    {
        public void Dispose()
        {
            rules.GoodCatalog = goods;
            rules.FactionCatalog = factions;
            rules.BuildingCatalog = buildings;
            rules.UnitCatalog = units;
        }
    }
}

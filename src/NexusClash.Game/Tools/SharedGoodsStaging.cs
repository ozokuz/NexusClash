using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using NexusClash.Data;
using NexusClash.Entities.Buildings;
using NexusClash.Entities.Deposits;
using NexusClash.Factions;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Fog;
using NexusClash.Simulation.Goods;
using NexusClash.Systems.Goods;
using NexusClash.World;

namespace NexusClash.Tools;

/// <summary>
/// Shots of the Goods no Faction uses by itself: the Stockpile bar with 25 of them, and every Deposit, Resource
/// Station and shared production building side by side, to see that they can be told apart. Part of <see cref="ParityShotStaging"/>.
/// </summary>
public static class SharedGoodsStaging
{
    public const string ManyGoodsShot = "hud_many_goods";
    public const string DepositsShot = "entity_deposits_all";
    public const string StationsShot = "entity_stations_all";
    public const string ProductionShot = "entity_production_all";
    public const string ProductionSitesShot = "entity_production_sites";

    /// <summary>A long match's Goods beside the five of the Clankers, some from every <see cref="GoodStep"/>.</summary>
    private static readonly string[] _manyGoods =
    [
        "stone", "clay", "coal", "berries", "herbs", "water", "grain", "planks", "bricks", "cloth",
        "rations", "tools", "glass", "bread", "medicine", "steel", "clothes", "nexus_cores", "slag", "jewels",
    ];

    /// <summary>The shipped rules with Clankers who open with all of <see cref="_manyGoods"/>, or null for any other shot.</summary>
    public static MatchRulesResource? RulesFor(string shotId)
    {
        if (shotId != ManyGoodsShot)
        {
            return null;
        }

        var rules = (MatchRulesResource)MatchConfig.LoadDefaultRules().Duplicate();
        FactionDefinition[] shipped = rules.FactionCatalog!.Factions;
        var clankers = (FactionDefinition)shipped[0].Duplicate();
        clankers.OpeningGoods = clankers.OpeningGoods.Duplicate();
        for (int i = 0; i < _manyGoods.Length; i++)
        {
            clankers.OpeningGoods[_manyGoods[i]] = 7 + i * i * 3;
        }

        rules.FactionCatalog = new FactionCatalogResource { Factions = [clankers, .. shipped.Skip(1)] };
        return rules;
    }

    /// <summary>Every Raw resource with a Deposit, in catalogue order, five to a row.</summary>
    public static void StageDeposits(Node3D container, Vector3 spot, Vector3 right)
    {
        DefinitionId[] goods = [.. GoodCatalog.All.Where(good => GoodCatalog.GetDepositDefinition(good) != null)];
        ForEachInRows(goods, 5, 2.7f, spot, right, (good, at, index) =>
        {
            Deposit deposit = DepositSpawner.CreateDeposit(good, Deposit.GetGoodDefinition(good), at, 0f, 1f, container, 900 + index);
            deposit.SetPlayerVisibility(VisibilityState.Visible, reveal: true);
        });
    }

    /// <summary>Every Resource Station that no Faction lists, in catalogue order, four to a row.</summary>
    public static void StageStations(ArenaBuildResult arena, Node3D container, Vector3 spot, Vector3 right)
    {
        HashSet<string> ofFactions = [.. MatchConfig.LoadDefaultRules().FactionCatalog!.Factions.SelectMany(faction => faction.Buildings)];
        DefinitionId[] stations =
        [
            .. BuildingCatalog.Default.All
                .Where(building => building.StationGoodId != null && !ofFactions.Contains(building.Id))
                .Select(building => new DefinitionId(building.Id)),
        ];
        ForEachInRows(stations, 4, 4.2f, spot, right, (station, at, index) => ArenaBuilder.CreateBuildingNode(
            $"Parity_{station}", at, index % 2 == 0 ? SideId.Cyan : SideId.Orange, station, arena.Config, container, startUnderConstruction: false));
    }

    /// <summary>
    /// Every production building that no Faction lists, in catalogue order, six to a row; half built when
    /// <paramref name="asSites"/>.
    /// </summary>
    public static void StageProduction(ArenaBuildResult arena, Node3D container, Vector3 spot, Vector3 right, bool asSites)
    {
        HashSet<string> ofFactions = [.. MatchConfig.LoadDefaultRules().FactionCatalog!.Factions.SelectMany(faction => faction.Buildings)];
        DefinitionId[] factories =
        [
            .. BuildingCatalog.Default.All
                .Where(building => building.IsAutomaticFactory && !ofFactions.Contains(building.Id))
                .Select(building => new DefinitionId(building.Id)),
        ];
        ForEachInRows(factories, 6, 6.6f, spot, right, (factory, at, index) =>
        {
            Building building = ArenaBuilder.CreateBuildingNode(
                $"Parity_{factory}", at, index % 2 == 0 ? SideId.Cyan : SideId.Orange, factory, arena.Config, container, startUnderConstruction: asSites);
            if (asSites)
            {
                building.StageConstruction(0.5f);
            }
        });
    }

    private static void ForEachInRows(
        DefinitionId[] ids, int perRow, float gap, Vector3 spot, Vector3 right, Action<DefinitionId, Vector3, int> place)
    {
        Vector3 back = right.Cross(Vector3.Up).Normalized();
        int rows = (ids.Length + perRow - 1) / perRow;
        for (int i = 0; i < ids.Length; i++)
        {
            float across = (i % perRow - (perRow - 1) / 2f) * gap;
            float down = (i / perRow - (rows - 1) / 2f) * gap;
            place(ids[i], spot + right * across - back * down, i);
        }
    }
}

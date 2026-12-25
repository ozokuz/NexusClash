using Godot;
using NexusClash.Simulation.Definitions;
using NexusClash.Tests.Shared;
using System;
using System.Linq;
using GdUnit4;
using NexusClash.Entities.Buildings;
using NexusClash.Tools;
using NexusClash.Match;
using NexusClash.Ui.Hud.BuildBar;
using NexusClash.Ui.Hud.TopStrip;
using NexusClash.Ui.Kit;
using NexusClash.Ui;
using NexusClash.Data;
using NexusClash.Simulation;
using NexusClash.Simulation.Goods;
using NexusClash.Systems.Goods;
using ShippedDefinitions = NexusClash.Simulation.Tests.Shared.ShippedDefinitions;
using static GdUnit4.Assertions;

namespace NexusClash.Tests.Data;

/// <summary>Tests for GoodCatalog display order, descriptions, and shortage formatting.</summary>
[TestSuite]
public sealed class GoodCatalogTests
{
    [TestCase]
    [RequireGodotRuntime]
    public void GoodCatalogProvidesDisplayOrderNamesUsesAndShortageFormatting()
    {
        AssertThat(GoodCatalog.All.ToArray()).IsEqual(ShippedDefinitions.Create().Goods.Select(good => good.Id).ToArray());

        foreach (DefinitionId good in GoodCatalog.All)
        {
            AssertThat(GoodCatalog.GetDisplayName(good).ToSnakeCase().Replace(' ', '_')).IsEqual(good.Value);
            AssertThat(MatchGoods.Shipped.GetUse(good)).IsNotEmpty();
        }

        GoodAmounts cost = ShippedGoods.Of(wood: 20, ore: 10, crystal: 4, metal: 8, ammo: 0);
        GoodAmounts full = ShippedGoods.Of(wood: 20, ore: 10, crystal: 4, metal: 8, ammo: 0);
        AssertThat(MatchGoods.Shipped.FormatMissing(cost, full)).IsEqual(string.Empty);

        GoodAmounts missingOne = ShippedGoods.Of(wood: 20, ore: 10, crystal: 4, metal: 5, ammo: 0);
        AssertThat(MatchGoods.Shipped.FormatMissing(cost, missingOne)).IsEqual("3 Metal");

        GoodAmounts missingTwo = ShippedGoods.Of(wood: 20, ore: 10, crystal: 2, metal: 5, ammo: 0);
        AssertThat(MatchGoods.Shipped.FormatMissing(cost, missingTwo)).IsEqual("2 Crystal and 3 Metal");

        GoodAmounts missingThree = ShippedGoods.Of(wood: 15, ore: 10, crystal: 2, metal: 5, ammo: 0);
        AssertThat(MatchGoods.Shipped.FormatMissing(cost, missingThree, "more "))
            .IsEqual("5 more Wood, 2 more Crystal and 3 more Metal");
    }

    [TestCase]
    [RequireGodotRuntime]
    public void TheHudShowsTheGoodsAMatchBringsThroughItsRules()
    {
        DefinitionId alloy = new("alloy");
        Texture2D icon = GoodCatalog.GetIcon(ShippedGoods.Crystal)!;
        var wood = (GoodDefinition)GoodCatalog.GetDefinition(ShippedGoods.Wood)!.Duplicate();
        wood.DisplayName = "Timber";
        wood.Icon = icon;
        var rules = (MatchRulesResource)MatchConfig.LoadDefaultRules().Duplicate();
        rules.GoodCatalog = new GoodCatalogResource
        {
            Goods = [new GoodDefinition { Id = "alloy", DisplayName = "Alloy", Use = "Armours Units", Icon = icon }, wood],
        };
        rules.BuildingCatalog = new BuildingCatalogResource
        {
            Buildings = [TestCatalogs.CopyBuilding(BuildingIds.Turret, turret => turret.Cost = new() { ["alloy"] = 15, ["wood"] = 5 })],
        };
        Node3D? host = null;
        try
        {
            NavSceneRoot nav = UiTestHelper.CreateMatchScene(out host, rules);
            MatchController match = nav.Arena!.MatchController;
            match.SetGoods(SideId.Cyan, [new GoodAmount(alloy, 12)]);
            match.RunTicks(1);
            StockpileBarView bar = nav.Hud!.StockpileBar;
            bar.Refresh();
            AssertThat(bar.IsShown(alloy)).IsTrue();
            AssertThat(bar.AmountText(alloy)).IsEqual("12");
            AssertThat(bar.IconOf(alloy)!.Texture).IsEqual(icon);
            AssertThat(bar.GoodTooltip(alloy).Title).IsEqual("Alloy");
            AssertThat(bar.GoodTooltip(ShippedGoods.Wood).Title).IsEqual("Timber");
            AssertThat(bar.IconOf(ShippedGoods.Wood)!.Texture).IsEqual(icon);

            BuildBarView build = nav.Hud.BuildBar;
            build.Refresh(match.GoodsOf(SideId.Cyan), match.Config, null);
            BuildCard card = build.Cards.Single(each => each.Type == BuildingIds.Turret);
            AssertThat(card.CostRow.AmountText(alloy)).IsEqual("15");
            AssertThat(card.CostRow.IsShort(alloy)).IsTrue();
            AssertThat(card.CostRow.IconOf(ShippedGoods.Wood)!.Texture).IsEqual(icon);
            AssertThat(card.IsAffordable).IsFalse();
            TooltipContent tooltip = BuildBarView.TooltipFor(BuildingIds.Turret, match.GoodsOf(SideId.Cyan), build);
            AssertThat(tooltip.Warning).IsEqual("Need 3 more Alloy and 5 more Timber");
            AssertThat(tooltip.Goods).IsSame(match.Config!.Goods);
            AssertThat(GoodCatalog.GetDefinition(alloy)).IsNull();
        }
        finally
        {
            if (host != null)
            {
                UiTestHelper.CleanupUiSingletonsAndHost(host);
            }
        }
    }

    [TestCase]
    [RequireGodotRuntime]
    public void AGoodAddedToTheCatalogAppearsInTheHudAndTheMatch()
    {
        DefinitionId alloy = new("alloy");
        GoodCatalogResource catalog = ResourceLoader.Load<GoodCatalogResource>(GoodCatalog.DefaultCatalogPath);
        GoodDefinition[] shipped = catalog.Goods;
        Texture2D icon = shipped[0].Icon!;
        Node3D? host = null;
        CanvasLayer? canvas = null;
        try
        {
            catalog.Goods = [.. shipped, new GoodDefinition { Id = "alloy", DisplayName = "Alloy", Use = "Armours Units", Icon = icon }];
            GoodCatalog.Reload();
            // A match holds only the Goods its Factions can reach, so a building has to cost the new one.
            NavSceneRoot nav = UiTestHelper.CreateMatchScene(out host, TestCatalogs.RulesWithChanged(
                TestCatalogs.CopyBuilding(BuildingIds.Turret, turret => turret.Cost = new() { ["alloy"] = 15 })));
            MatchController match = nav.Arena!.MatchController;
            StockpileBarView bar = nav.Hud!.StockpileBar;

            AssertThat(bar.AmountText(alloy)).IsEqual("0");
            match.AddGoods(SideId.Cyan, alloy, 12);
            bar.Refresh();
            AssertThat(bar.AmountText(alloy)).IsEqual("12");
            AssertThat(bar.IconOf(alloy)!.Texture).IsEqual(icon);
            AssertThat(bar.GoodTooltip(alloy).Title).IsEqual("Alloy");

            canvas = UiKit.Canvas(((SceneTree)Engine.GetMainLoop()).Root, "AddedGoodCanvas", 0);
            UiCostRow row = UiKit.CostRow(canvas, "Row");
            GoodAmounts cost = [new GoodAmount(alloy, 15)];
            row.SetCost(cost, match.GoodsOf(SideId.Cyan));
            AssertThat(row.IsShown(alloy)).IsTrue();
            AssertThat(row.AmountText(alloy)).IsEqual("15");
            AssertThat(row.IsShort(alloy)).IsTrue();
            AssertThat(MatchGoods.Shipped.FormatMissing(cost, match.GoodsOf(SideId.Cyan))).IsEqual("3 Alloy");
        }
        finally
        {
            canvas?.GetParent()?.RemoveChild(canvas);
            canvas?.Free();
            if (host != null)
            {
                UiTestHelper.CleanupUiSingletonsAndHost(host);
            }

            catalog.Goods = shipped;
            GoodCatalog.Reload();
        }
    }

    [TestCase]
    [RequireGodotRuntime]
    public void TwoGoodsCannotShareAnId()
    {
        GoodCatalogResource catalog = ResourceLoader.Load<GoodCatalogResource>(GoodCatalog.DefaultCatalogPath);
        GoodDefinition[] shipped = catalog.Goods;
        try
        {
            catalog.Goods = [.. shipped, shipped[0]];
            GoodCatalog.Reload();

            AssertThrown(() => GoodCatalog.GetDefinition(ShippedGoods.Wood)).IsInstanceOf<InvalidOperationException>();
        }
        finally
        {
            catalog.Goods = shipped;
            GoodCatalog.Reload();
        }
    }
}

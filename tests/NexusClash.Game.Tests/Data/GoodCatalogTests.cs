using Godot;
using NexusClash.Simulation.Definitions;
using NexusClash.Tests.Shared;
using System;
using GdUnit4;
using NexusClash.Match;
using NexusClash.Ui.Hud.TopStrip;
using NexusClash.Ui.Kit;
using NexusClash.Ui;
using NexusClash.Data;
using NexusClash.Simulation;
using NexusClash.Simulation.Goods;
using NexusClash.Systems.Goods;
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
        AssertThat(GoodCatalog.All.Length).IsEqual(6);
        AssertThat(GoodCatalog.All[0]).IsEqual(ShippedGoods.Wood);
        AssertThat(GoodCatalog.All[4]).IsEqual(ShippedGoods.Ammo);
        AssertThat(GoodCatalog.All[5]).IsEqual(ShippedGoods.Mana);

        foreach (DefinitionId good in GoodCatalog.All)
        {
            AssertThat(GoodCatalog.GetDisplayName(good)).IsEqual(good.Value.ToPascalCase());
            AssertThat(GoodCatalog.GetUse(good)).IsNotEmpty();
        }

        GoodAmounts cost = ShippedGoods.Of(wood: 20, ore: 10, crystal: 4, metal: 8, ammo: 0);
        GoodAmounts full = ShippedGoods.Of(wood: 20, ore: 10, crystal: 4, metal: 8, ammo: 0);
        AssertThat(GoodCatalog.FormatMissing(cost, full)).IsEqual(string.Empty);

        GoodAmounts missingOne = ShippedGoods.Of(wood: 20, ore: 10, crystal: 4, metal: 5, ammo: 0);
        AssertThat(GoodCatalog.FormatMissing(cost, missingOne)).IsEqual("3 Metal");

        GoodAmounts missingTwo = ShippedGoods.Of(wood: 20, ore: 10, crystal: 2, metal: 5, ammo: 0);
        AssertThat(GoodCatalog.FormatMissing(cost, missingTwo)).IsEqual("2 Crystal and 3 Metal");

        GoodAmounts missingThree = ShippedGoods.Of(wood: 15, ore: 10, crystal: 2, metal: 5, ammo: 0);
        AssertThat(GoodCatalog.FormatMissing(cost, missingThree, "more "))
            .IsEqual("5 more Wood, 2 more Crystal and 3 more Metal");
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
            NavSceneRoot nav = UiTestHelper.CreateMatchScene(out host);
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
            AssertThat(GoodCatalog.FormatMissing(cost, match.GoodsOf(SideId.Cyan))).IsEqual("3 Alloy");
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

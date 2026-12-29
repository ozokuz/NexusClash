using NexusClash.Simulation.Definitions;
using System.IO;
using System;
using System.Linq;
using GdUnit4;
using Godot;
using NexusClash.App;
using NexusClash.Data;
using NexusClash.Entities.Buildings;
using NexusClash.Match;
using NexusClash.Player;
using NexusClash.Simulation;
using NexusClash.Tools;
using NexusClash.Simulation.Goods;
using NexusClash.Systems.Goods;
using NexusClash.Tests.Shared;
using NexusClash.Ui.Hud.Panels;
using NexusClash.Ui.Hud.TopStrip;
using NexusClash.Ui.Hud;
using NexusClash.Ui.Kit;
using NexusClash.Ui.Screens;
using static GdUnit4.Assertions;

namespace NexusClash.Tests.Ui.Hud.TopStrip;

/// <summary>
/// GdUnit4 port of Unity's StockpileBarVerifier: drawn good icons, reusable cost row,
/// opening Stockpile, Stockpile bar + Unit cap (amber at cap + tooltip), top-left
/// pause button, recipe cost row, and no abbreviated goods formats in scripts.
/// </summary>
[TestSuite]
public sealed class StockpileBarTests
{
    [TestCase]
    [RequireGodotRuntime]
    public void NoAbbreviatedGoodsFormatsOrGlossaryAvoidedTermsInScripts()
    {
        string gameDir = GameProjectFiles.GlobalizePath("res://Game");
        string[] banned = { "}W ", "}M ", "W:{", "}O)", "}C," };
        string[] avoided = { "Not enough resources", "Your base" };

        foreach (string path in Directory.GetFiles(gameDir, "*.cs", SearchOption.AllDirectories))
        {
            string source = File.ReadAllText(path);
            foreach (string pattern in banned)
            {
                AssertThat(source.Contains(pattern)).IsFalse();
            }

            foreach (string term in avoided)
            {
                AssertThat(source.Contains(term)).IsFalse();
            }
        }
    }

    [TestCase]
    [RequireGodotRuntime]
    public void EveryIconLoadsAsPngAndGoodIconLeavesThemUntinted()
    {
        foreach (UiIcon icon in Enum.GetValues<UiIcon>())
        {
            Texture2D? tex = UiIcons.Get(icon);
            AssertThat(tex).IsNotNull();
            string abs = GameProjectFiles.GlobalizePath(UiIcons.ResourcePathFor(icon));
            AssertThat(File.Exists(abs)).IsTrue();
        }

        var tree = (SceneTree)Engine.GetMainLoop();
        CanvasLayer canvas = UiKit.Canvas(tree.Root, "IconTestCanvas", 0);
        try
        {
            foreach (DefinitionId good in GoodCatalog.All)
            {
                TextureRect rect = UiKit.GoodIcon(canvas, good, 18f);
                AssertThat(rect.Texture).IsEqual(UiIcons.Good(good));
                AssertThat(rect.Modulate).IsEqual(Colors.White);
            }
        }
        finally
        {
            canvas.GetParent()?.RemoveChild(canvas);
            canvas.Free();
        }
    }

    [TestCase]
    [RequireGodotRuntime]
    public void CostRowShowsAmountsRedShortagesAndRecipes()
    {
        var tree = (SceneTree)Engine.GetMainLoop();
        CanvasLayer canvas = UiKit.Canvas(tree.Root, "CostRowTestCanvas", 0);
        try
        {
            UiCostRow row = UiKit.CostRow(canvas, "Row");

            row.SetCost(ShippedGoods.Of(20, 10));
            AssertThat(row.IsShown(ShippedGoods.Wood)).IsTrue();
            AssertThat(row.IsShown(ShippedGoods.Ore)).IsTrue();
            AssertThat(row.IsShown(ShippedGoods.Crystal)).IsFalse();
            AssertThat(row.IsShown(ShippedGoods.Metal)).IsFalse();
            AssertThat(row.IsShown(ShippedGoods.Ammo)).IsFalse();
            AssertThat(row.AmountText(ShippedGoods.Wood)).IsEqual("20");
            AssertThat(row.AmountText(ShippedGoods.Ore)).IsEqual("10");
            AssertThat(row.IsShort(ShippedGoods.Wood)).IsFalse();

            row.SetCost(ShippedGoods.Of(20, 10), ShippedGoods.Of(5, 40));
            AssertThat(row.IsShort(ShippedGoods.Wood)).IsTrue();
            AssertThat(row.IsShort(ShippedGoods.Ore)).IsFalse();
            AssertThat(row.AmountColor(ShippedGoods.Wood)).IsEqual(UiTheme.Alarm);
            AssertThat(row.AmountColor(ShippedGoods.Ore)).IsNotEqual(UiTheme.Alarm);
            AssertThat(row.HasOutput).IsFalse();

            row.SetRecipe(ShippedGoods.Of(1, 2), [new GoodAmount(ShippedGoods.Metal, 1), new GoodAmount(ShippedGoods.Crystal, 3)]);
            AssertThat(row.HasOutput).IsTrue();
            AssertThat(row.OutputGood).IsEqual(ShippedGoods.Metal);
            AssertThat(row.OutputAmountText).IsEqual("1");
            AssertThat(row.ByProducts.ToArray()).IsEqual(new[] { (ShippedGoods.Crystal, "3") });
            row.SetRecipe(ShippedGoods.Of(1, 2), ShippedGoods.Of(metal: 1));
            AssertThat(row.ByProducts.Any()).IsFalse();
            AssertThat(row.IsShown(ShippedGoods.Wood)).IsTrue();
            AssertThat(row.IsShown(ShippedGoods.Ore)).IsTrue();
            AssertThat(row.IsShown(ShippedGoods.Metal)).IsFalse();

            row.ShownAtZero = [ShippedGoods.Ammo];
            row.SetCost(ShippedGoods.Of(0, 3));
            AssertThat(row.IsShown(ShippedGoods.Ammo)).IsTrue();
            AssertThat(row.AmountText(ShippedGoods.Ammo)).IsEqual("0");
            AssertThat(row.HasOutput).IsFalse();
        }
        finally
        {
            canvas.GetParent()?.RemoveChild(canvas);
            canvas.Free();
        }
    }

    [TestCase]
    [RequireGodotRuntime]
    public void TheBarHasTheEightGoodsThatMostBuildingsCostAndThePanelHasAll()
    {
        // The Turret costs one Good of each kind: the Clankers use nine, with their own five.
        MatchRulesResource rules = TestCatalogs.RulesWithChanged(TestCatalogs.CopyBuilding(
            BuildingIds.Turret, turret => turret.Cost = new() { ["planks"] = 1, ["stone"] = 1, ["glass"] = 1, ["slag"] = 1 }));
        SceneRoutes.UseMatchSettings(MatchSettings.Default with { Factions = [SecondFaction.Clankers, new("elarans")] });
        NavSceneRoot nav = UiTestHelper.CreateMatchScene(out Node3D host, rules);
        try
        {
            MatchController match = nav.Arena!.MatchController;
            StockpileBarView bar = nav.Hud!.StockpileBar;
            string[] all = ["wood", "ore", "crystal", "stone", "metal", "planks", "ammo", "glass", "slag"];
            const string Row = "wood ore crystal metal stone planks glass slag";
            AssertThat(Shown(nav.Hud.Stock)).IsEqual(string.Join(' ', all));
            AssertThat(Shown(bar)).IsEqual(Row);

            // What is held for the first time comes into the list and pushes nothing out of the bar.
            match.AddGoods(SideId.Cyan, ShippedGoods.Mana, 5);
            nav.Hud._Process(0.0);
            nav.Hud.Stock.Refresh();
            AssertThat(nav.Hud.Stock.IsShown(ShippedGoods.Mana)).IsTrue();
            AssertThat(Shown(bar)).IsEqual(Row);
            AssertThat(UiTestHelper.OpenPanel(nav, HudPanelTable.Stock)).IsTrue();

            // Longer numbers leave Goods out, not the room of the rest of the top strip.
            float height = bar.Panel.GetCombinedMinimumSize().Y;
            match.SetGoods(SideId.Cyan, [.. all.Select(good => new GoodAmount(new DefinitionId(good), 99999))]);
            bar.Room = 480f;
            bar.Refresh();
            AssertThat(bar.Panel.GetCombinedMinimumSize().X).IsLessEqual(480f);
            AssertThat(bar.Panel.GetCombinedMinimumSize().Y).IsEqual(height);
            AssertThat(bar.IsShown(ShippedGoods.Wood)).IsTrue();
        }
        finally
        {
            UiTestHelper.CleanupUiSingletonsAndHost(host);
        }

        static string Shown(StockpileBarView goods) => string.Join(' ', goods.ShownGoods);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void StockpileBarUnitCapPauseButtonAndRecipeRowWork()
    {
        NavSceneRoot nav = UiTestHelper.CreateMatchScene(out Node3D host);
        try
        {
            MatchController match = nav.Arena!.MatchController;
            ArenaHudController? hud = nav.Hud;
            MatchFlowController? flow = nav.MatchFlow;
            HumanPlayerInput input = nav.Arena.PlayerInput;
            SideState side = match.GetSide(SideId.Cyan);

            // Opening Stockpile: 40 Wood, 20 Ore, 8 Crystal, 0 Metal, 24 Ammo
            GoodAmounts opening = ShippedGoods.Of(wood: 40, ore: 20, crystal: 8, metal: 0, ammo: 24);
            StockpileBarView bar = hud!.StockpileBar;
            AssertThat(bar).IsNotNull();
            foreach (DefinitionId good in GoodCatalog.All)
            {
                AssertThat(bar.AmountText(good)).IsEqual(opening[good].ToString());
                AssertThat(bar.IconOf(good)!.Texture).IsEqual(UiIcons.Good(good));
                TooltipContent tip = bar.GoodTooltip(good);
                AssertThat(tip.Title).IsEqual(GoodCatalog.GetDisplayName(good));
                AssertThat(tip.Body).IsEqual(MatchGoods.Shipped.GetUse(good));
            }

            // Live update
            int metalBefore = match.GoodsOf(side.Side).Metal;
            match.AddGoods(side.Side, ShippedGoods.Metal, 25);
            bar.Refresh();
            AssertThat(bar.AmountText(ShippedGoods.Metal)).IsEqual((metalBefore + 25).ToString());

            // Unit cap turns amber at cap with alive/being-built tooltip
            int cap = match.Config!.DefaultFaction.UnitCap;
            AssertThat(bar.UnitCapText).IsEqual($"{side.UsedUnitCap}/{cap}");
            AssertThat(bar.IsAtUnitCap).IsFalse();

            match.AddGoods(side.Side, ShippedGoods.Metal, 100);
            match.AddGoods(side.Side, ShippedGoods.Crystal, 100);
            match.AddGoods(side.Side, ShippedGoods.Wood, 500);
            match.AddGoods(side.Side, ShippedGoods.Ore, 500);
            Building robotFactory = UiTestHelper.PlacePlayerBuilding(match, BuildingIds.RobotFactory);
            MatchStaging.FinishConstruction(robotFactory);
            AssertThat(robotFactory.ProductionBuilding!.EnqueueUnit(UnitIds.Worker, match)).IsTrue();
            match.RunTicks(1);
            AssertThat(side.ReservedUnitSlots).IsEqual(1);
            Vector3 pos = match.PlayerHq!.GlobalPosition + new Vector3(8f, 0f, 8f);
            while (side.UsedUnitCap < cap)
            {
                match.SpawnUnit(SideId.Cyan, UnitIds.Worker, pos);
            }

            AssertThat(bar.UnitCapText).IsEqual($"{cap}/{cap}");
            AssertThat(bar.IsAtUnitCap).IsTrue();
            AssertThat(bar.UnitCapColor).IsEqual(UiTheme.Attention);
            TooltipContent capTip = bar.UnitCapTooltip();
            AssertThat(capTip.Body).Contains($"{side.LiveUnitCount} alive, {side.ReservedUnitSlots} being built");
            AssertThat(capTip.Warning).IsEqual("Unit cap reached");

            // Top-left pause button opens pause menu
            UiButton pause = hud.PauseButton;
            AssertThat(pause).IsNotNull();
            AssertThat(pause.IconRect!.Texture).IsEqual(UiIcons.Get(UiIcon.Pause));
            pause.InvokeClick();
            match.RunTicks(1);
            AssertThat(flow!.IsPauseScreenVisible).IsTrue();
            flow.ResumeMatch();

            // Metal Factory recipe renders as cost row
            match.AddGoods(side.Side, ShippedGoods.Wood, 500);
            match.AddGoods(side.Side, ShippedGoods.Ore, 500);
            Building metalFactory = UiTestHelper.PlacePlayerBuilding(match, BuildingIds.MetalFactory);
            MatchStaging.FinishConstruction(metalFactory);
            input.Selection.SelectSingleBuilding(metalFactory);
            hud.SelectionView.Refresh(input.Selection, side, match);

            UiCostRow? recipe = hud.SelectionRecipeRow;
            AssertThat(recipe!.IsVisibleInTree()).IsTrue();
            FactoryRecipeRecord tuning = metalFactory.AutomaticFactory!.ActiveRecipe(match)!;
            AssertThat(recipe.HasOutput).IsTrue();
            AssertThat(recipe.OutputGood).IsEqual(ShippedGoods.Metal);
            AssertThat(recipe.OutputAmountText).IsEqual(tuning.Outputs[ShippedGoods.Metal].ToString());
            AssertThat(recipe.AmountText(ShippedGoods.Ore)).IsEqual(tuning.Inputs.Ore.ToString());
        }
        finally
        {
            UiTestHelper.CleanupUiSingletonsAndHost(host);
        }
    }
}

using NexusClash.Simulation.Definitions;
using System.IO;
using System;
using GdUnit4;
using Godot;
using NexusClash.Data;
using NexusClash.Entities.Buildings;
using NexusClash.Match;
using NexusClash.Player;
using NexusClash.Simulation;
using NexusClash.Tools;
using NexusClash.Simulation.Goods;
using NexusClash.Systems.Goods;
using NexusClash.Tests.Shared;
using NexusClash.Ui.Hud.TopStrip;
using NexusClash.Ui.Hud;
using NexusClash.Ui.Kit;
using NexusClash.Ui.Screens;
using static GdUnit4.Assertions;

namespace NexusClash.Tests.Ui.Hud.TopStrip;

/// <summary>
/// GdUnit4 port of Unity's StockpileBarVerifier: drawn good icons, reusable cost row,
/// opening Stockpile, Stockpile bar + Robot cap (amber at cap + tooltip), top-left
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
            AssertThat(row.AmountColor(ShippedGoods.Wood)).IsEqual(UiTheme.Red);
            AssertThat(row.AmountColor(ShippedGoods.Ore)).IsNotEqual(UiTheme.Red);
            AssertThat(row.HasOutput).IsFalse();

            row.SetRecipe(ShippedGoods.Of(1, 2), ShippedGoods.Metal, 1);
            AssertThat(row.HasOutput).IsTrue();
            AssertThat(row.OutputGood).IsEqual(ShippedGoods.Metal);
            AssertThat(row.OutputAmountText).IsEqual("1");
            AssertThat(row.IsShown(ShippedGoods.Wood)).IsTrue();
            AssertThat(row.IsShown(ShippedGoods.Ore)).IsTrue();
            AssertThat(row.IsShown(ShippedGoods.Metal)).IsFalse();

            row.ShowZeros = true;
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
    public void StockpileBarRobotCapPauseButtonAndRecipeRowWork()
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
                AssertThat(tip.Body).IsEqual(GoodCatalog.GetUse(good));
            }

            // Live update
            int metalBefore = match.GoodsOf(side.Side).Metal;
            match.AddGoods(side.Side, ShippedGoods.Metal, 25);
            bar.Refresh();
            AssertThat(bar.AmountText(ShippedGoods.Metal)).IsEqual((metalBefore + 25).ToString());

            // Robot cap turns amber at cap with alive/being-built tooltip
            int cap = match.Config!.DefaultFaction.RobotCap;
            AssertThat(bar.RobotCapText).IsEqual($"{side.UsedRobotCap}/{cap}");
            AssertThat(bar.IsAtRobotCap).IsFalse();

            match.AddGoods(side.Side, ShippedGoods.Metal, 100);
            match.AddGoods(side.Side, ShippedGoods.Crystal, 100);
            match.AddGoods(side.Side, ShippedGoods.Wood, 500);
            match.AddGoods(side.Side, ShippedGoods.Ore, 500);
            Building robotFactory = UiTestHelper.PlacePlayerBuilding(match, BuildingIds.RobotFactory);
            MatchStaging.FinishConstruction(robotFactory);
            AssertThat(robotFactory.RobotFactory!.EnqueueRobot(RobotIds.Worker, match)).IsTrue();
            match.RunTicks(1);
            AssertThat(side.ReservedRobotSlots).IsEqual(1);
            Vector3 pos = match.PlayerHq!.GlobalPosition + new Vector3(8f, 0f, 8f);
            while (side.UsedRobotCap < cap)
            {
                match.SpawnRobot(SideId.Cyan, RobotIds.Worker, pos);
            }

            AssertThat(bar.RobotCapText).IsEqual($"{cap}/{cap}");
            AssertThat(bar.IsAtRobotCap).IsTrue();
            AssertThat(bar.RobotCapColor).IsEqual(UiTheme.Amber);
            TooltipContent capTip = bar.RobotCapTooltip();
            AssertThat(capTip.Body).Contains($"{side.LiveRobotCount} alive, {side.ReservedRobotSlots} being built");
            AssertThat(capTip.Warning).IsEqual("Robot cap reached");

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
            AssertThat(metalFactory.AutomaticFactory!.TryGetRecipe(out FactoryRecipeTuning tuning)).IsTrue();
            AssertThat(recipe.HasOutput).IsTrue();
            AssertThat(recipe.OutputGood).IsEqual(ShippedGoods.Metal);
            AssertThat(recipe.OutputAmountText).IsEqual(tuning.OutputAmount.ToString());
            AssertThat(recipe.AmountText(ShippedGoods.Ore)).IsEqual(tuning.InputCost.Ore.ToString());
        }
        finally
        {
            UiTestHelper.CleanupUiSingletonsAndHost(host);
        }
    }
}

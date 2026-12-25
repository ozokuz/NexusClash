using System.Linq;
using GdUnit4;
using Godot;
using NexusClash.App;
using NexusClash.Data;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Economy;
using NexusClash.Simulation.Goods;
using NexusClash.Tests.Shared;
using NexusClash.Tools;
using NexusClash.Ui.Hud.Market;
using NexusClash.Ui.Kit;
using static GdUnit4.Assertions;

namespace NexusClash.Tests.Ui.Hud.Market;

/// <summary>The Market panel trades for the player in a match that has a Market, whose HUD offers nothing for fighting, and stays away from any other.</summary>
[TestSuite]
[RequireGodotRuntime]
public sealed class MarketPanelTests
{
    private Node3D? _host;

    [AfterTest]
    public void TearDown()
    {
        if (_host != null)
        {
            UiTestHelper.CleanupUiSingletonsAndHost(_host);
        }

        _host = null;
        TestSceneRoutes.Reset();
    }

    [TestCase]
    public void ItsButtonsTradeAtTheExchange()
    {
        NavSceneRoot nav = Start(new DefinitionId("short_economy"));
        MatchController match = nav.MatchController;
        MarketPanelView market = nav.Hud!.Market;
        DefinitionId wood = new("wood");
        int row = match.LastView!.Market!.Goods.ToList().FindIndex(good => good.Good == wood);
        int before = WoodOf(match);
        string price = market.Rows[row].PriceLabel.Text;

        AssertThat(market.Panel.Visible).IsTrue();
        market.Rows[row].BuyManyButton.InvokeClick();
        market.Rows[row].SellFewButton.InvokeClick();
        match.RunTicks(1);
        market.Refresh();

        AssertThat(WoodOf(match)).IsEqual(before + 9);
        AssertThat(match.Simulation!.BooksOf(match.LocalSide)!.Credits < Credits.Of(500)).IsTrue();
        AssertThat(market.Rows[row].PriceLabel.Text).IsNotEqual(price);
        AssertThat(market.CreditsLabel.Text).IsEqual($"{match.Simulation.BooksOf(match.LocalSide)!.Credits.Whole} Credits");
        AssertThat(match.Simulation.Exchange).IsNotNull();
        AssertThat(match.FindChild("Exchange", recursive: true, owned: false) ?? nav.FindChild("Exchange", recursive: true, owned: false)).IsNotNull();
    }

    [TestCase]
    public void ThereIsNothingToFightWithInAModeWithoutCombat()
    {
        NavSceneRoot nav = Start(new DefinitionId("short_economy"));
        MatchConfig config = nav.MatchController.Config;

        AssertThat(nav.Hud!.BuildBar.CardFor(new DefinitionId("turret"))).IsNull();
        AssertThat(nav.Hud.BuildBar.CardFor(new DefinitionId("robot_factory"))).IsNotNull();
        AssertThat(config.UnitsOf(SideId.Cyan).Any(unit => unit.IsCombatUnit)).IsFalse();
        AssertThat(config.AbilityOf(config.Units.Find(new DefinitionId("foreman_01"))!, AbilitySlot.FirstCombat)).IsNull();
        AssertThat(config.AbilityOf(config.Units.Find(new DefinitionId("foreman_01"))!, AbilitySlot.Support)).IsNotNull();
    }

    [TestCase]
    public void ThereIsNoMarketPanelInAnotherMode()
    {
        NavSceneRoot nav = Start(null);

        AssertThat(nav.Hud!.Market.Panel.Visible).IsFalse();
        AssertThat(nav.Hud.BuildBar.CardFor(new DefinitionId("turret"))).IsNotNull();
    }

    private NavSceneRoot Start(DefinitionId? mode)
    {
        MatchSettings settings = MatchSettings.Default with { MapSeed = 4242 };
        SceneRoutes.UseMatchSettings(mode is DefinitionId named ? settings with { Mode = named } : settings);
        NavSceneRoot nav = UiTestHelper.CreateMatchScene(out Node3D created);
        _host = created;
        nav.MatchController.SetBotEnabled(false);
        nav.MatchController.RunTicks(1);
        nav.Hud!.Market.Refresh();
        nav.Hud.RefreshBuildMenuVisuals();
        return nav;
    }

    private static int WoodOf(MatchController match) => match.Simulation!.Goods.Available(match.LocalSide, GoodsContext.SideWide, new DefinitionId("wood"));
}

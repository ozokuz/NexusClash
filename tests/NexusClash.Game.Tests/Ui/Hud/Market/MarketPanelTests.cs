using System.Linq;
using GdUnit4;
using Godot;
using NexusClash.App;
using NexusClash.Data;
using NexusClash.Entities.Units;
using NexusClash.Heroes;
using NexusClash.Match;
using NexusClash.Player;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Economy;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Tests.Shared;
using NexusClash.Tools;
using NexusClash.Ui.Hud.BuildBar;
using NexusClash.Ui.Hud.Market;
using NexusClash.Ui.Hud.Panels;
using NexusClash.Ui.Kit;
using NexusClash.Ui.Screens;
using static GdUnit4.Assertions;

namespace NexusClash.Tests.Ui.Hud.Market;

/// <summary>The Market panel trades for the player in a match that has a Market, whose HUD offers nothing for fighting, and stays away from any other.</summary>
[TestSuite]
[RequireGodotRuntime]
public sealed class MarketPanelTests
{
    private static readonly DefinitionId _shortEconomy = new("short_economy");
    private static readonly DefinitionId _wood = new("wood");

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
    public void AGoodsPanelTradesItAtTheExchange()
    {
        NavSceneRoot nav = Start(_shortEconomy);
        MatchController match = nav.MatchController;
        MarketPanelView market = nav.Hud!.Market;
        MarketRow row = RowOf(market.Small, _wood);
        int before = WoodOf(match);
        string price = row.PriceLabel.Text;

        AssertThat(market.Small.Panel.Visible).IsTrue();
        AssertThat(market.GoodPanel.Panel.Visible).IsFalse();
        row.EmitSignal(BaseButton.SignalName.Pressed);
        AssertThat(market.GoodPanel.Panel.Visible).IsTrue();
        long credits = match.Simulation!.BooksOf(match.LocalSide)!.Credits.Hundredths;
        market.GoodPanel.BuyManyButton.InvokeClick();
        Play(nav, 1);
        AssertThat(market.GoodPanel.SlipText).IsEqual($"Bought 10 Wood for {CreditsText.Exact(new Credits(credits - match.Simulation.BooksOf(match.LocalSide)!.Credits.Hundredths))}");
        market.GoodPanel.SellFewButton.InvokeClick();
        Play(nav, 1);

        AssertThat(WoodOf(match)).IsEqual(before + 9);
        AssertThat(row.PriceLabel.Text).IsNotEqual(price);
        AssertThat(nav.Hud.StockpileBar.CreditsText).IsEqual($"{match.Simulation!.BooksOf(match.LocalSide)!.Credits.Whole} Credits");
        AssertThat(nav.Hud.StockpileBar.IsShown(_wood)).IsFalse();
        AssertThat(nav.Hud.Ticker.Entries[0].Text).Contains("you buy 10 Wood");
        AssertThat(match.FindChild("Exchange", recursive: true, owned: false) ?? nav.FindChild("Exchange", recursive: true, owned: false)).IsNotNull();
    }

    /// <summary>A Scheme or a shock can move a price a lot between a click and the trade, so only a match with either refuses one that isn't what was shown any more.</summary>
    [TestCase(true, 0)]
    [TestCase(false, 10)]
    public void ATradeAtAPriceThatMovedIsRefusedOnlyWhereACardCanMoveIt(bool hasCards, int bought)
    {
        NavSceneRoot nav = Start(_shortEconomy, economy: hasCards ? null : economy => economy with { HasSchemes = false, HasShocks = false });
        MatchController match = nav.MatchController;
        nav.Hud!.Market.Pick(_wood);
        int before = WoodOf(match);

        match.Simulation!.Goods.TryCharge(SideId.Orange, GoodsContext.SideWide, _wood, 40);
        match.Submit(MatchOrder.BuyGood(SideId.Orange, _wood, 30));
        match.RunTicks(1);
        nav.Hud.Market.GoodPanel.Trade(10);
        Play(nav, 1);

        AssertThat(WoodOf(match)).IsEqual(before + bought);
    }

    [TestCase]
    public void TheKeyboardAloneTradesAndSetsALine()
    {
        NavSceneRoot nav = Start(_shortEconomy);
        MatchController match = nav.MatchController;
        MarketPanelView market = nav.Hud!.Market;
        int before = WoodOf(match);

        Press(nav, Key.Right);
        AssertThat(market.HasKeys).IsFalse();
        Press(nav, Key.M);
        while (market.Picked != _wood)
        {
            Press(nav, Key.Down);
        }

        AssertThat(market.Full.Panel.IsVisibleInTree()).IsTrue();
        AssertThat(market.IsInGroup(UiGroups.KeyboardHolder)).IsTrue();
        Press(nav, Key.Right, shift: true);
        Press(nav, Key.Left);
        Play(nav, 1);
        AssertThat(WoodOf(match)).IsEqual(before + 9);

        Press(nav, Key.Enter);
        MarketLineRow line = market.GoodPanel.SellLine;
        AssertThat(line.AmountField.HasFocus()).IsTrue();
        Press(nav, Key.Key7);
        Press(nav, Key.M);
        Press(nav, Key.Tab);
        foreach (Key key in new[] { Key.Key9, Key.Key0, Key.Key0, Key.Period, Key.Key5, Key.Enter })
        {
            Press(nav, key);
        }

        AssertThat(market.GoodPanel.IsTyping).IsFalse();
        Play(nav, 1);
        AssertThat(LinesOnWood(match)!.Sell).IsEqual(new SellLine(7, new Credits(90050)));
        AssertThat(line.ToggleButton.Text).IsEqual("Stop");

        // What was typed for one Good stays with it when another is picked.
        line.AmountField.GrabFocus();
        line.AmountField.Text = "8";
        market.Pick(match.LastView!.Market!.Goods.First(good => good.Good != _wood).Good);
        Play(nav, 1);
        AssertThat(LinesOnWood(match)!.Sell!.Keep).IsEqual(8);
        AssertThat(match.LastView.SideOf(match.LocalSide)!.MarketLines!.Count).IsEqual(1);

        market.Pick(_wood);
        line.ToggleButton.InvokeClick();
        Play(nav, 1);
        AssertThat(LinesOnWood(match)).IsNull();

        // Esc is for the pause menu, also out of a field, which then hears no more letters. The keys are still the Market's after it.
        Press(nav, Key.Enter);
        Press(nav, Key.Escape);
        AssertThat(nav.MatchFlow!.IsPaused).IsTrue();
        AssertThat(market.GoodPanel.IsTyping).IsFalse();
        Press(nav, Key.Escape);
        AssertThat(nav.MatchFlow.IsPaused).IsFalse();
        AssertThat(market.HasKeys && market.GoodPanel.Panel.Visible).IsTrue();

        // Their own key leaves the field first, and then the Market.
        Press(nav, Key.Enter);
        Press(nav, Key.F4);
        AssertThat(market.GoodPanel.IsTyping).IsFalse();
        AssertThat(market.HasKeys).IsTrue();
        Press(nav, Key.F4);
        AssertThat(market.GoodPanel.Panel.Visible).IsFalse();
        AssertThat(market.IsInGroup(UiGroups.KeyboardHolder)).IsFalse();
    }

    [TestCase]
    public void ASpectatorReadsEverySidesStockCreditsAndLines()
    {
        NavSceneRoot nav = Start(_shortEconomy, MatchSeats.BotVsBot);
        MatchController match = nav.MatchController;
        MarketPanelView market = nav.Hud!.Market;
        match.Submit(MatchOrder.SetBuyLine(SideId.Orange, _wood, 12, Credits.Of(1)));
        Play(nav, 1);

        market.Pick(_wood);

        AssertThat(RowOf(market.Full, _wood).StockLabels.Select(label => label.Text))
            .ContainsExactly(match.LastView!.Sides.Select(side => side.Goods!.Value[_wood].ToString()));
        AssertThat(market.GoodPanel.SideLinesLabel.Text).IsEqual("Cyan: no lines\nOrange: buys up to 12 below 1");
        AssertThat(market.GoodPanel.BuyFewButton.IsVisibleInTree()).IsFalse();
        foreach (SideId side in new[] { SideId.Cyan, SideId.Orange })
        {
            nav.Hud.WatchedSide.Toggle(side);
            AssertThat(nav.Hud.WatchedSide.Stockpile.CreditsText).EndsWith("Credits");
        }
    }

    [TestCase]
    public void ThereIsNothingToFightWithInAModeWithoutCombat()
    {
        NavSceneRoot nav = Start(_shortEconomy);
        MatchConfig config = nav.MatchController.Config;

        AssertThat(nav.Hud!.BuildBar.CardFor(new DefinitionId("turret"))).IsNull();
        AssertThat(nav.Hud.BuildBar.CardFor(new DefinitionId("munitions_factory"))).IsNull();
        AssertThat(nav.Hud.StockpileBar.IsShown(new DefinitionId("ammo"))).IsFalse();
        AssertThat(nav.Hud.BuildBar.CardFor(new DefinitionId("robot_factory"))).IsNotNull();
        AssertThat(config.UnitsOf(SideId.Cyan).Any(unit => unit.IsCombatUnit)).IsFalse();
        AssertThat(config.AbilityOf(config.Units.Find(new DefinitionId("foreman_01"))!, AbilitySlot.FirstCombat)).IsNull();
        AssertThat(config.AbilityOf(config.Units.Find(new DefinitionId("foreman_01"))!, AbilitySlot.Support)).IsNotNull();
    }

    [TestCase]
    public void AHeroIsPaidForInCreditsAndItsAbilitiesReadAsTheyAreHere()
    {
        NavSceneRoot nav = Start(_shortEconomy);
        MatchConfig config = nav.MatchController.Config;
        HeroRulesDefinition rules = config.HeroRules!;
        BuildCard card = nav.Hud!.BuildBar.CardFor(new DefinitionId("switch_room"))!;
        Play(nav, 1);

        AssertThat(card.CreditsText).IsEqual($"{rules.HomeCredits} Credits");
        AssertThat(card.IsAvailable).IsFalse();
        AssertThat(BuildBarView.TooltipFor(card.Type, null, card).Warning).IsEqual($"Heroes come at {TickerText.Span(rules.FromSeconds)}");

        AbilityDefinition cast = config.AbilityOf(config.Units.Find(new DefinitionId("bulwark"))!, AbilitySlot.Support)!;
        AssertThat(cast.Id).IsEqual("hold_the_door_in_trade");
        AssertThat(cast.CooldownSeconds).IsEqual(rules.SupportCooldownSeconds);
        AssertThat(config.Units.FindAbility(new DefinitionId(cast.Id))).IsNotNull();

        config.Mode = null;
        AssertThat(config.AbilityOf(config.Units.Find(new DefinitionId("bulwark"))!, AbilitySlot.Support)!.Id).IsEqual("hold_the_door");
        AssertThat(config.GetBuildingCost(card.Type).IsEmpty).IsFalse();
    }

    /// <summary>The match knows the Hero's abilities only by what they are here, and a cast on an enemy may be one without a target.</summary>
    [TestCase]
    public void ASelectedHeroShowsAndCastsWhatItsAbilitiesAreHere()
    {
        NavSceneRoot nav = Start(_shortEconomy, factions: [ShippedBlackquill.Id, new DefinitionId("clankers")]);
        MatchController match = nav.MatchController;
        Unit corvina = match.SpawnUnit(SideId.Cyan, ShippedHeroes.Corvina, match.PlayerHq!.GlobalPosition + new Vector3(0f, 0f, 8f));
        Play(nav, 1);
        HumanPlayerInput input = nav.Arena!.PlayerInput;
        input.Selection.SelectSingleUnit(corvina);
        nav.Hud!.SelectionView.Refresh(input.Selection, match.GetSide(SideId.Cyan), match);

        AssertThat(nav.Hud.SelectionView.AbilityButtons.Select(button => button.Slot)).ContainsExactly(AbilitySlot.SupportPassive, AbilitySlot.Support);
        string? refusal = null;
        input.OrderRefused += reason => refusal = reason;
        input.OrderRefusedAtCursor += (reason, _) => refusal = reason;
        AssertThat(input.UseAbility(AbilitySlot.Support)).IsTrue();
        AssertThat(input.AimedAbility).IsNull();
        Play(nav, 2);
        AssertThat(refusal).IsNotNull(); // It has no contract to put off.
    }

    [TestCase]
    public void ThereIsNoMarketPanelInAnotherMode()
    {
        NavSceneRoot nav = Start(null);

        AssertThat(nav.Hud!.Market.Full.Panel.Visible || nav.Hud.Market.Small.Panel.Visible).IsFalse();
        AssertThat(nav.Hud.Panels.ButtonOf(HudPanelTable.Market).Visible).IsFalse();
        AssertThat(nav.Hud.Ticker.Panel.Visible).IsFalse();
        AssertThat(nav.Hud.BuildBar.CardFor(new DefinitionId("turret"))).IsNotNull();
    }

    private NavSceneRoot Start(DefinitionId? mode, MatchSeats? seats = null, DefinitionId[]? factions = null, System.Func<EconomySettings, EconomySettings>? economy = null)
    {
        MatchSettings settings = MatchSettings.Default with { MapSeed = 4242, Seats = seats ?? MatchSeats.HostVsBot };
        settings = factions == null ? settings : settings with { Factions = [.. factions] };
        settings = mode is DefinitionId named ? PresetLibrary.BuiltIn.ApplyMode(settings, named) : settings;
        SceneRoutes.UseMatchSettings(economy == null ? settings : settings with { Economy = economy(settings.Economy) });
        NavSceneRoot nav = UiTestHelper.CreateMatchScene(out Node3D created);
        _host = created;
        nav.MatchController.SetBotEnabled(false);
        Play(nav, 1);
        nav.Hud!.RefreshBuildMenuVisuals();
        return nav;
    }

    private static void Press(NavSceneRoot nav, Key key, bool shift = false)
    {
        long unicode = key is Key.Period or Key.M or (>= Key.Key0 and <= Key.Key9) ? (long)key : 0;
        nav.GetViewport().PushInput(new InputEventKey { Keycode = key, PhysicalKeycode = key, Unicode = unicode, Pressed = true, ShiftPressed = shift });
        nav.GetViewport().PushInput(new InputEventKey { Keycode = key, PhysicalKeycode = key, ShiftPressed = shift });
    }

    private static void Play(NavSceneRoot nav, int ticks)
    {
        nav.MatchController.RunTicks(ticks);
        nav.Hud!.Market.Refresh();
        nav.Hud.Ticker.Refresh();
    }

    private static MarketRow RowOf(MarketList list, DefinitionId good) => list.Rows.Single(row => row.Good == good);

    private static GoodLines? LinesOnWood(MatchController match) =>
        match.LastView!.SideOf(match.LocalSide)!.MarketLines!.FirstOrDefault(lines => lines.Good == _wood);

    private static int WoodOf(MatchController match) => match.Simulation!.Goods.Available(match.LocalSide, GoodsContext.SideWide, _wood);
}

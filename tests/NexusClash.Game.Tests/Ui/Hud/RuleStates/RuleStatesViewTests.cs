using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using GdUnit4;
using Godot;
using NexusClash.App;
using NexusClash.Data;
using NexusClash.Entities.Buildings;
using NexusClash.Entities.Units;
using NexusClash.Match;
using NexusClash.Player;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Tests.Shared;
using NexusClash.Tools;
using NexusClash.Ui.Hud.Panels;
using NexusClash.Ui.Hud.RuleStates;
using NexusClash.Ui.Kit;
using static GdUnit4.Assertions;
using Orcs = NexusClash.Simulation.Tests.Shared.ShippedGorrakai;

namespace NexusClash.Tests.Ui.Hud.RuleStates;

/// <summary>The HUD shows one's own Rule state with its choices, what is public about others, and everything to a Spectator.</summary>
[TestSuite]
[RequireGodotRuntime]
public sealed class RuleStatesViewTests
{
    private static readonly MatchSeats _fourBots =
        MatchSeats.DefaultFor(MatchFormat.FreeForAllFour).With(SideId.Cyan, SeatOccupant.Bot);

    private IDisposable _rules = null!;
    private Node3D? _host;
    private NavSceneRoot _nav = null!;
    private MatchController _match = null!;
    private RuleStatesView _view = null!;

    private static Window Root => ((SceneTree)Engine.GetMainLoop()).Root;

    [BeforeTest]
    public void SetUp() => _rules = OathRules.Install();

    [AfterTest]
    public void TearDown()
    {
        Root.ContentScaleFactor = 1f;
        if (_host != null)
        {
            UiTestHelper.CleanupUiSingletonsAndHost(_host);
        }

        _host = null;
        TestSceneRoutes.Reset();
        _rules.Dispose();
    }

    private void Start(MatchSettings settings)
    {
        SceneRoutes.UseMatchSettings(settings);
        _nav = UiTestHelper.CreateMatchScene(out Node3D created);
        _host = created;
        _match = _nav.MatchController;
        _match.SetBotEnabled(false);
        _view = _nav.Hud!.RuleStates;
        Run(1);
    }

    private void Run(int ticks)
    {
        _match.RunTicks(ticks);
        _view.Refresh();
    }

    private static async Task LayOut()
    {
        for (int i = 0; i < 4; i++)
        {
            await Root.ToSignal(Root.GetTree(), SceneTree.SignalName.ProcessFrame);
        }
    }

    private void PlaceStone(SideId side)
    {
        MatchStaging.SetGoods(_match, side, ShippedGoods.Of(500, 500, 500, 500, 500));
        LanTestHelper.PlaceOperational(_match, side, OathRules.Stone, _match.GetHq(side)!.GlobalPosition + new Vector3(0f, 0f, 9f));
        Run(1);
        UiTestHelper.OpenPanel(_nav, HudPanelTable.RuleStates);
    }

    private void SwearTearItDown()
    {
        _view.Own[0].ChooseButton.InvokeClick();
        _view.Choices.Single(choice => choice.Choice == OathRules.TearItDown).Button.InvokeClick();
        Run(1);
    }

    [TestCase]
    public void AFactionWithoutSuchARuleShowsNothing()
    {
        Start(MatchSettings.Default);

        AssertThat(_view.HasStates).IsFalse();
        AssertThat(UiTestHelper.OpenPanel(_nav, HudPanelTable.RuleStates)).IsFalse();
    }

    /// <summary>In Short Combat, where the choices are the player's own.</summary>
    [TestCase]
    public void ItStartsOpenAndPinnedForThePlayerAndClosedForAWatcher()
    {
        using IDisposable settings = UiTestHelper.UseIsolatedSettings("user://test_settings_rule_states_281.cfg");
        Start(OathRules.Settings());
        _nav.Hud!._Process(0.0);
        AssertThat(_nav.Hud.Panels.IsOpen(HudPanelTable.RuleStates) && _nav.Hud.Panels.IsPinned(HudPanelTable.RuleStates)).IsTrue();

        UiTestHelper.CleanupUiSingletonsAndHost(_host!);
        Start(OathRules.Settings() with { Seats = MatchSeats.BotVsBot });
        _nav.Hud!._Process(0.0);
        AssertThat(_nav.Hud.Panels[HudPanelTable.RuleStates].IsAvailable).IsTrue();
        AssertThat(_nav.Hud.Panels.IsOpen(HudPanelTable.RuleStates)).IsFalse();
    }

    [TestCase]
    public void ThePlayerOpensTheOffersAndSwearsOne()
    {
        Start(OathRules.Settings());
        AssertThat(_view.Own.Single().TitleText).IsEqual("Build a Stone to swear Oaths");
        AssertThat(_view.Own[0].ChooseButton.Visible).IsFalse();

        PlaceStone(SideId.Cyan);
        AssertThat(_view.Own.Single().TitleText).IsEqual("Oaths on offer");
        AssertThat(_view.Own[0].ChooseButton.Text).IsEqual("Swear an Oath");
        AssertThat(_view.Choices.Count).IsEqual(0);

        _view.Own[0].ChooseButton.InvokeClick();
        AssertThat(_view.Choices.Count).IsEqual(3);
        AssertThat(_view.Choices.Single(choice => choice.Choice == OathRules.TearItDown).DescriptionText).IsEqual("Destroy an enemy building within 120 s. Pays 20 Honour.");
        _view.Own[0].ChooseButton.InvokeClick();
        AssertThat(_view.Choices.Count).IsEqual(0);

        SwearTearItDown();
        RuleStateEntry sworn = _view.Own.Single();
        AssertThat(sworn.TitleText).IsEqual("Tear It Down");
        AssertThat(sworn.TimeText).IsEqual("2:00");
        AssertThat(sworn.DetailText).IsEqual("0/1 buildings destroyed");
        AssertThat(sworn.Icon).IsNotNull();
        AssertThat(sworn.Tooltip().Body).IsEqual("A sworn Oath. Everyone sees it.\nDestroy an enemy building within 120 s. Pays 20 Honour.");
        AssertThat(_view.Choices).IsEmpty();
        AssertThat(_view.Others).IsEmpty();
    }

    [TestCase]
    public void AKeptOathPaysIntoTheStockpileBar()
    {
        Start(OathRules.Settings());
        PlaceStone(SideId.Cyan);
        MatchStaging.SetGoods(_match, SideId.Orange, ShippedGoods.Of(500, 500, 500, 500, 500));
        EntityId turret = LanTestHelper.PlaceOperational(_match, SideId.Orange, BuildingIds.Turret, _match.OrangeHq!.GlobalPosition + new Vector3(0f, 0f, -9f));
        SwearTearItDown();

        int damage = UnitCatalog.Default.Find(UnitIds.CombatRobot)!.WeaponDamage;
        MatchStaging.Damage(_match, turret, (_match.Simulation!.GetBuilding(turret).MaxHp + damage - 1) / damage * damage);
        Run(1);

        AssertThat(_view.Own[0].TitleText).IsEqual("Kept: Tear It Down");
        AssertThat(_nav.Hud!.StockpileBar.AmountText(OathRules.Honour)).IsEqual("20");
        AssertThat(_match.Goods.Available(SideId.Cyan, GoodsContext.SideWide)[OathRules.Honour]).IsEqual(20);
    }

    [TestCase]
    public void AnEnemysOathIsShownWithItsSideButNotItsOffers()
    {
        Start(OathRules.Settings());
        PlaceStone(SideId.Orange);
        AssertThat(_view.Others).IsEmpty();

        LanTestHelper.SubmitAsGuest(_match, SideId.Orange, MatchOrder.Choose(SideId.Orange, OathRules.TearItDown));
        Run(1);

        RuleStateEntry sworn = _view.Others.Single();
        AssertThat(sworn.SideText).IsEqual("Orange");
        AssertThat(sworn.TitleText).IsEqual("Tear It Down");
        AssertThat(sworn.TimeText).IsNotEmpty();
        AssertThat(sworn.ChooseButton.Visible).IsFalse();
    }

    [TestCase]
    public async Task ASpectatorSeesEverySidesStateAndOffersButCantChoose()
    {
        Start(OathRules.Settings() with { Seats = MatchSeats.BotVsBot });
        AssertThat(_match.IsSpectating).IsTrue();
        PlaceStone(SideId.Orange);

        AssertThat(_view.Own).IsEmpty();
        AssertThat(_view.Others.Select(entry => entry.SideText)).ContainsExactly("Cyan", "Orange");
        AssertThat(_view.Others[1].DetailText).Contains("Tear It Down");
        AssertThat(_view.Others[1].ChooseButton.Visible).IsFalse();
        await LayOut();
        AssertClearOfTheRest();
    }

    [TestCase]
    public void TheCombatUnitKeySelectsAUnitThatOnlyHelps()
    {
        Start(OathRules.Settings());
        Vector3 at = _match.PlayerHq!.GlobalPosition + new Vector3(6f, 0f, 6f);
        Unit piper = _match.SpawnUnit(SideId.Cyan, OathRules.Piper, at);
        Unit robot = _match.SpawnUnit(SideId.Cyan, UnitIds.CombatRobot, at + new Vector3(2f, 0f, 0f));

        AssertThat(_nav.PlayerInput.HandleHotkey(GameActions.SelectCombatUnits, addHeld: false, _match)).IsTrue();

        AssertThat(_nav.PlayerInput.Selection.SelectedUnits).ContainsExactlyInAnyOrder(piper, robot);
    }

    [TestCase(1f, false)]
    [TestCase(1.5f, false)]
    [TestCase(1f, true)]
    [TestCase(1.5f, true)]
    public async Task FourSidesWithSwornOathsFitOnScreenClearOfTheRest(float uiScale, bool isSpectator)
    {
        // With the words and icons that ship, not the test Faction's.
        _rules.Dispose();
        Vector2I before = Root.Size;
        Root.Size = new Vector2I(1280, 720);
        try
        {
            Start(MatchSettings.Default with
            {
                Format = MatchFormat.FreeForAllFour,
                Seats = isSpectator ? _fourBots : MatchSeats.DefaultFor(MatchFormat.FreeForAllFour),
                Factions = [.. Enumerable.Repeat(Orcs.Id, 4)],
            });
            Root.ContentScaleFactor = uiScale;
            foreach (SideId side in SideIds.All)
            {
                MatchStaging.SetGoods(_match, side, ShippedGoods.Of(wood: 500, ore: 500));
                LanTestHelper.PlaceOperational(_match, side, Orcs.MootStone, _match.GetHq(side)!.GlobalPosition + new Vector3(0f, 0f, 9f));
            }

            Run(1);
            foreach (SideId side in SideIds.All)
            {
                LanTestHelper.SubmitAsGuest(_match, side, MatchOrder.Choose(side, LongestOf(_match.Simulation!.OathsOf(side)!.Offers)));
            }

            Run(1);
            UiTestHelper.OpenPanel(_nav, HudPanelTable.RuleStates);
            await LayOut();

            AssertThat(_view.Others.Count).IsEqual(isSpectator ? 4 : 3);
            AssertThat(_view.Others.All(entry => entry.TimeText.Length > 0)).IsTrue();
            AssertClearOfTheRest();
        }
        finally
        {
            Root.Size = before;
        }
    }

    /// <summary>The offer that takes the most room once sworn.</summary>
    private static DefinitionId LongestOf(IReadOnlyList<DefinitionId> offers) =>
        offers.Contains(Orcs.HoldTheGround) ? Orcs.HoldTheGround : offers[0];

    private void AssertClearOfTheRest(params Control[] beside)
    {
        Control[] rest = [_nav.Hud!.StockpileBar.Panel, _nav.Hud.BuildBar.Panel, _nav.Hud.Minimap.GetParent().GetParent<Control>(), _nav.Hud.TopLeftButtons, _nav.Hud.SideLines.Panel, _nav.Hud.PlaybackBar.Panel];
        foreach (Control panel in beside.Prepend(_nav.Hud.Panels[HudPanelTable.RuleStates]))
        {
            AssertThat(panel.IsVisibleInTree()).IsTrue();
            AssertThat(Root.GetVisibleRect().Encloses(panel.GetGlobalRect())).OverrideFailureMessage($"{panel.Name} {panel.GetGlobalRect()} leaves the screen.").IsTrue();
            foreach (Control other in rest.Where(control => control.IsVisibleInTree()))
            {
                AssertThat(panel.GetGlobalRect().Intersects(other.GetGlobalRect()))
                    .OverrideFailureMessage($"{panel.Name} {panel.GetGlobalRect()} covers {other.Name} {other.GetGlobalRect()}.").IsFalse();
            }
        }
    }

    [TestCase(1f)]
    [TestCase(1.5f)]
    public async Task TheStatesAndTheOpenChoicesFitOnScreenClearOfTheRest(float uiScale)
    {
        Vector2I before = Root.Size;
        Root.Size = new Vector2I(1280, 720);
        try
        {
            Start(OathRules.Settings());
            Root.ContentScaleFactor = uiScale;
            PlaceStone(SideId.Orange);
            LanTestHelper.SubmitAsGuest(_match, SideId.Orange, MatchOrder.Choose(SideId.Orange, OathRules.TearItDown));
            PlaceStone(SideId.Cyan);
            _view.Own[0].ChooseButton.InvokeClick();
            await LayOut();

            AssertClearOfTheRest(_nav.Hud!.RuleChoices.Panel);
        }
        finally
        {
            Root.Size = before;
        }
    }
}

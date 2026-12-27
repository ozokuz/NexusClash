using System.Collections.Generic;
using System.Linq;
using GdUnit4;
using Godot;
using NexusClash.App;
using NexusClash.Entities.Buildings;
using NexusClash.Entities.Units;
using NexusClash.Heroes.Visuals;
using NexusClash.Match;
using NexusClash.Player;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Tests.Shared;
using NexusClash.Tools;
using NexusClash.Ui.Hud.SelectionPanel;
using NexusClash.Ui.Hud.TopStrip;
using NexusClash.World;
using Crows = NexusClash.Simulation.Tests.Shared.ShippedBlackquill;
using HeroIds = NexusClash.Simulation.Tests.Shared.ShippedHeroes;
using static GdUnit4.Assertions;

namespace NexusClash.Tests.Player;

/// <summary>The player aims Madam Corvina's abilities with a hotkey and a click, and sees what they do and what she knows.</summary>
[TestSuite]
[RequireGodotRuntime]
public sealed class CorvinaInputTests
{
    private readonly List<string> _refusals = [];
    private Node3D? _host;
    private NavSceneRoot _nav = null!;
    private MatchController _match = null!;
    private HumanPlayerInput _input = null!;
    private SelectionPanelView _panel = null!;
    private Unit _corvina = null!;
    private Vector3 _spot;

    [BeforeTest]
    public void SetUp()
    {
        SceneRoutes.UseMatchSettings(MatchSettings.Default with { Seats = MatchSeats.HostVsBot, Factions = [Crows.Id, new DefinitionId("clankers")] });
        _nav = UiTestHelper.CreateMatchScene(out _host);
        SceneRoutes.SceneChanger = _ => { };
        _match = _nav.Arena!.MatchController;
        _match.SetBotEnabled(false);
        _input = _nav.Arena.PlayerInput;
        _refusals.Clear();
        _input.OrderRefused += _refusals.Add;
        _input.OrderRefusedAtCursor += (reason, _) => _refusals.Add(reason);
        _panel = _nav.Hud!.SelectionView;
        _spot = OpenGround.Near(_match, _match.PlayerHq!.GlobalPosition + new Vector3(0f, 0f, 14f), 7f);
        _corvina = _match.SpawnUnit(SideId.Cyan, HeroIds.Corvina, _spot);
        _match.RunTicks(1);
        Select();
    }

    [AfterTest]
    public void TearDown()
    {
        UiTestHelper.CleanupUiSingletonsAndHost(_host!);
        TestSceneRoutes.Reset();
    }

    [TestCase]
    public void HerCrowsCircleAndAnotherCastSendsThemOnWhileTheirCooldownRuns()
    {
        CastAt(GameActions.HeroSecondCombat, AbilitySlot.SecondCombat, _spot + new Vector3(3f, 0f, 0f));
        AbilityAreaVisual flock = _nav.GetNode<AbilityAreas>("MatchSystems/AbilityAreas").Visuals.Values.Single();
        float angle = flock.GetNode<Node3D>("Flock").Rotation.Y;
        flock._Process(0.1);
        AssertThat(flock.GetNode<Node3D>("Flock").Rotation.Y).IsNotEqual(angle);
        Select();
        AssertThat(CrowsButton().CooldownText).IsEmpty();

        CastAt(GameActions.HeroSecondCombat, AbilitySlot.SecondCombat, _spot + new Vector3(-3f, 0f, 0f));
        _match.RunTicks(TickRate.TicksPerSecond);
        AssertThat(_match.Simulation!.AbilityAreas.Single().Position.X).IsEqualApprox(_spot.X - 3f, 0.1f);

        _match.RunTicks(10 * TickRate.TicksPerSecond);
        Select();
        AssertThat(CrowsButton().CooldownText).IsNotEmpty();
        _input.HandleHotkey(GameActions.HeroSecondCombat, addHeld: false, _match);
        AssertThat(_input.AimedAbility).IsNull();
        AssertThat(_refusals.Single()).StartsWith("Murder of Crows is ready in ");
    }

    [TestCase]
    public void SheReadsAStockpileAndMarksTheFactorySheSpoiled()
    {
        AssertThat(_panel.DetailsLabel.Text).Contains("No building of another side in sight");
        _match.SetGoods(SideId.Orange, ShippedGoods.Of(wood: 70, ore: 30));
        Building factory = Factory(SideId.Orange, _spot + new Vector3(6f, 0f, 0f), finished: true);
        Building site = Factory(SideId.Orange, _spot + new Vector3(0f, 0f, 6f), finished: false);
        _match.RunTicks(2);
        Select();
        AssertThat(_panel.DetailsLabel.Text).Contains("Orange has ").Contains(" Wood");

        _input.HandleHotkey(GameActions.HeroSupport, addHeld: false, _match);
        _input.ConfirmAim(site, Vector3.Zero, Vector2.Zero);
        AssertThat(_refusals.Single()).IsEqual("Pick a finished building");
        AssertThat(factory.ConditionIcon!.Visible).IsFalse();
        _input.ConfirmAim(factory, Vector3.Zero, Vector2.Zero);
        _match.RunTicks(2);

        AssertThat(factory.ConditionIcon!.Visible).IsTrue();
        _input.Selection.SelectSingleBuilding(factory);
        Refresh();
        AssertThat(_panel.DetailsLabel.Text).Contains("Its next batch is counterfeit").Contains("Stockpile: ");
    }

    [TestCase]
    public void TheVictimReadsOfTheCounterfeitOnlyOnceTheBatchIsDone()
    {
        _match.SetGoods(SideId.Cyan, ShippedGoods.Of(wood: 100, ore: 100));
        Building factory = Factory(SideId.Cyan, _spot + new Vector3(6f, 0f, 0f), finished: true);
        Unit rival = _match.SpawnUnit(SideId.Orange, HeroIds.Corvina, _spot + new Vector3(2f, 0f, 3f));
        _match.RunTicks(1);
        _match.Simulation!.Submit(SideId.Orange, MatchOrder.CastAbility(SideId.Orange, rival.Id, AbilitySlot.Support, default, factory.Id));
        _match.RunTicks(2);
        AssertThat(_match.Simulation.GetUnit(rival.Id).Hero!.CooldownOf(AbilitySlot.Support)).IsGreater(0f);
        TheftNotice notice = _nav.Hud!.TheftNotice;
        _input.Selection.SelectSingleBuilding(factory);
        Refresh();
        AssertThat(notice.IsVisible).IsFalse();
        AssertThat(factory.ConditionIcon!.Visible).IsFalse();
        AssertThat(_panel.DetailsLabel.Text.Contains("counterfeit")).IsFalse();

        for (int tick = 0; tick < 30 * TickRate.TicksPerSecond && !notice.IsVisible; tick++)
        {
            _match.RunTicks(1);
        }

        AssertThat(notice.Button.Text).StartsWith("Counterfeit: ").Contains(factory.DisplayName);
    }

    /// <summary>A Metal Factory of <paramref name="side"/>, which needs no crew.</summary>
    private Building Factory(SideId side, Vector3 at, bool finished)
    {
        EntityId id = _match.Simulation!.AddBuilding(side, BuildingIds.MetalFactory, at.ToNumerics(), underConstruction: !finished);
        _match.RunTicks(1);
        AssertThat(_match.TryGetBuilding(id, out Building? building)).IsTrue();
        return building!;
    }

    private AbilityButton CrowsButton() => _panel.AbilityButtons.Single(button => button.Slot == AbilitySlot.SecondCombat);

    private void CastAt(GameAction hotkey, AbilitySlot slot, Vector3 point)
    {
        _input.HandleHotkey(hotkey, addHeld: false, _match);
        AssertThat(_input.AimedAbility).IsEqual(slot);
        _input.ConfirmAim(null, point, Vector2.Zero);
        _match.RunTicks(2);
        AssertThat(_refusals).IsEmpty();
    }

    private void Select()
    {
        _input.Selection.SelectSingleUnit(_corvina);
        Refresh();
    }

    private void Refresh() => _panel.Refresh(_input.Selection, _match.GetSide(SideId.Cyan), _match);
}

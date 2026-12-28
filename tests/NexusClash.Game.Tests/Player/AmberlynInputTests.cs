using System.Linq;
using GdUnit4;
using Godot;
using NexusClash.App;
using NexusClash.Entities;
using NexusClash.Entities.Buildings;
using NexusClash.Entities.Units;
using NexusClash.Heroes.Visuals;
using NexusClash.Match;
using NexusClash.Player;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
using NexusClash.Tests.Shared;
using NexusClash.Tools;
using NexusClash.Ui.Hud.SelectionPanel;
using NexusClash.World;
using Bees = NexusClash.Simulation.Tests.Shared.ShippedCombhold;
using HeroIds = NexusClash.Simulation.Tests.Shared.ShippedHeroes;
using static GdUnit4.Assertions;

namespace NexusClash.Tests.Player;

/// <summary>The player aims Queen Amberlyn IV's abilities with a hotkey and a click, and sees what they do.</summary>
[TestSuite]
[RequireGodotRuntime]
public sealed class AmberlynInputTests
{
    private Node3D? _host;
    private NavSceneRoot _nav = null!;
    private MatchController _match = null!;
    private HumanPlayerInput _input = null!;
    private SelectionPanelView _panel = null!;
    private Unit _queen = null!;
    private Vector3 _spot;

    [BeforeTest]
    public void SetUp()
    {
        SceneRoutes.UseMatchSettings(MatchSettings.Default with { Seats = MatchSeats.HostVsBot, Factions = [Bees.Id, new DefinitionId("clankers")] });
        _nav = UiTestHelper.CreateMatchScene(out _host);
        SceneRoutes.SceneChanger = _ => { };
        _match = _nav.Arena!.MatchController;
        _match.SetBotEnabled(false);
        _input = _nav.Arena.PlayerInput;
        _panel = _nav.Hud!.SelectionView;
        _spot = OpenGround.Near(_match, _match.PlayerHq!.GlobalPosition + new Vector3(0f, 0f, 14f), 7f);
        _queen = _match.SpawnUnit(SideId.Cyan, HeroIds.Amberlyn, _spot);
        _match.RunTicks(1);
        _input.Selection.SelectSingleUnit(_queen);
        Refresh();
    }

    [AfterTest]
    public void TearDown()
    {
        UiTestHelper.CleanupUiSingletonsAndHost(_host!);
        TestSceneRoutes.Reset();
    }

    [TestCase]
    public void AJelliedStingerGrowsAndASwarmFollowsAnEnemyUntilItEnds()
    {
        Unit stinger = _match.SpawnUnit(SideId.Cyan, Bees.Stinger, _spot + new Vector3(-3f, 0f, 0f));
        Unit enemy = _match.SpawnUnit(SideId.Orange, UnitIds.Worker, _spot + new Vector3(3f, 0f, 0f));
        float barHeight = stinger.HealthBarHeight;
        _match.RunTicks(1);

        CastOn(GameActions.HeroFirstCombat, AbilitySlot.FirstCombat, stinger);
        CastOn(GameActions.HeroSecondCombat, AbilitySlot.SecondCombat, enemy);

        // Every frame is drawn between two ticks: that keeps the size.
        stinger.Mover!.InterpolateDrawing(0.5f);
        AssertThat(stinger.IsShownEnlarged).IsTrue();
        AssertThat(stinger.HealthBarHeight).IsGreater(barHeight);
        AssertThat(_queen.IsShownEnlarged).IsFalse();
        AbilityAreas areas = _nav.GetNode<AbilityAreas>("MatchSystems/AbilityAreas");
        AssertThat(areas.Visuals.Count).IsEqual(1);
        _input.Selection.SelectSingleUnit(stinger);
        Refresh();
        AssertThat(_panel.DetailsLabel.Text).Contains("Survives its next strike");

        _match.RunTicks(11 * TickRate.TicksPerSecond);
        AssertThat(stinger.IsShownEnlarged).IsFalse();
        AssertThat(areas.Visuals.Count).IsEqual(0);
    }

    [TestCase]
    public void ADecreedBuildingSaysItCountsMoreNeighbours()
    {
        _match.SetGoods(SideId.Cyan, ShippedGoods.Of(wood: 500, ore: 500));
        Building yard = UiTestHelper.PlacePlayerBuilding(_match, Bees.RoyalYard);
        MatchStaging.FinishConstruction(yard);
        _match.Simulation!.GetUnit(_queen.Id).Position = (yard.GlobalPosition + new Vector3(5f, 0f, 0f)).ToNumerics();
        _match.RunTicks(1);

        CastOn(GameActions.HeroSupport, AbilitySlot.Support, yard);

        AssertThat(yard.ConditionIcon!.Visible).IsTrue();
        _input.Selection.SelectSingleBuilding(yard);
        Refresh();
        AssertThat(_panel.DetailsLabel.Text).Contains("+2 for a while");
    }

    private void CastOn(GameAction hotkey, AbilitySlot slot, ICastTarget target)
    {
        _input.HandleHotkey(hotkey, addHeld: false, _match);
        AssertThat(_input.AimedAbility).IsEqual(slot);
        _input.ConfirmAim(target, Vector3.Zero, Vector2.Zero);
        _match.RunTicks(2);
    }

    private void Refresh() => _panel.Refresh(_input.Selection, _match.GetSide(SideId.Cyan), _match);
}

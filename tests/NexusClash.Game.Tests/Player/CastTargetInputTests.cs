using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using GdUnit4;
using Godot;
using NexusClash.App;
using NexusClash.Entities.Buildings;
using NexusClash.Entities.Units;
using NexusClash.Match;
using NexusClash.Player;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Views;
using NexusClash.Tests.Shared;
using NexusClash.Tools;
using NexusClash.Ui.Hud.SelectionPanel;
using NexusClash.World;
using HeroIds = NexusClash.Simulation.Tests.Shared.ShippedHeroes;
using static GdUnit4.Assertions;

namespace NexusClash.Tests.Player;

/// <summary>The player aims abilities at Units and enemy buildings, sees what would do, and makes the choice an ability asks for.</summary>
[TestSuite]
[RequireGodotRuntime]
public sealed class CastTargetInputTests
{
    private Node3D? _host;
    private IDisposable? _caster;
    private NavSceneRoot _nav = null!;
    private MatchController _match = null!;
    private HumanPlayerInput _input = null!;
    private SelectionPanelView _panel = null!;
    private Unit _hero = null!;
    private readonly List<string> _refusals = [];

    [AfterTest]
    public void TearDown()
    {
        UiTestHelper.CleanupUiSingletonsAndHost(_host!);
        TestSceneRoutes.Reset();
        _caster?.Dispose();
    }

    [TestCase]
    public void AnAbilityForAFriendlyUnitTakesAnOrdinaryOneInRangeOnly()
    {
        Start();
        Unit near = Spawn(SideId.Cyan, new Vector3(3f, 0f, 0f));
        Unit far = Spawn(SideId.Cyan, new Vector3(0f, 0f, 11f));
        Unit enemy = Spawn(SideId.Orange, new Vector3(3f, 0f, 3f));
        Press(GameActions.HeroFirstCombat);
        AssertThat(Targets()).Contains(near).NotContains(far, enemy, _hero);

        foreach (Node3D? wrong in new Node3D?[] { null, enemy, _match.PlayerHq, _hero, far })
        {
            _input.ConfirmAim(wrong, Vector3.Zero, Vector2.Zero);
        }

        AssertThat(_refusals.ToArray()).IsEqual(new[]
        {
            "Pick a friendly Unit", "Pick a friendly Unit", "Pick a friendly Unit", "That ability doesn't work on a Hero", "Out of range",
        });
        AssertThat(_input.AimedAbility).IsEqual(AbilitySlot.FirstCombat);

        _input.ConfirmAim(near, Vector3.Zero, Vector2.Zero);
        _match.RunTicks(1);
        AssertThat(_input.AimedAbility).IsNull();
        AssertThat(ViewOf(near).Conditions.HasFlag(UnitConditionFlags.MovesFaster)).IsTrue();
    }

    [TestCase]
    public async Task TheCursorTellsATargetFromWhatIsNone()
    {
        Start();
        Unit enemy = Spawn(SideId.Orange, new Vector3(4f, 0f, 0f));
        Press(GameActions.HeroSecondCombat);
        await enemy.ToSignal(enemy.GetTree(), SceneTree.SignalName.PhysicsFrame);
        await enemy.ToSignal(enemy.GetTree(), SceneTree.SignalName.PhysicsFrame);
        Camera3D camera = _host!.GetViewport().GetCamera3D();
        camera.LookAtFromPosition(enemy.GlobalPosition + new Vector3(0f, 20f, 12f), enemy.GlobalPosition);
        Vector2 onEnemy = camera.UnprojectPosition(enemy.GlobalPosition + new Vector3(0f, 0.5f, 0f));
        Vector2 onGround = camera.UnprojectPosition(enemy.GlobalPosition + new Vector3(0f, 0f, 3f));

        AssertThat(_input.CursorAt(onEnemy)).IsEqual(Input.CursorShape.Cross);
        AssertThat(_input.AimHintAt(onEnemy)).IsEqual("Left-click to cast Drag");
        AssertThat(_input.CursorAt(onGround)).IsEqual(Input.CursorShape.Forbidden);
        AssertThat(_input.AimHintAt(onGround)).IsEqual("Drag: pick an enemy Unit");

        _input.ConfirmAimAt(onEnemy);
        _match.RunTicks(1);
        AssertThat(ViewOf(enemy).Conditions.HasFlag(UnitConditionFlags.Pulled)).IsTrue();
        AssertThat(_input.CursorAt(onGround)).IsEqual(Input.CursorShape.Arrow);
    }

    [TestCase]
    public void AnAbilityForAnEnemyBuildingTakesNoneOfTheTeamAndNoHq()
    {
        Start(AbilityTargeting.EnemyBuilding);
        Unit robot = Spawn(SideId.Orange, new Vector3(4f, 0f, 3f));
        Vector3 spot = LanTestHelper.FindValidBuildSpot(_match, SideId.Cyan, BuildingIds.MetalFactory, _hero.GlobalPosition + new Vector3(4f, 0f, 0f));
        EntityId id = _match.Simulation!.AddBuilding(SideId.Orange, BuildingIds.MetalFactory, spot.ToNumerics());
        _match.RunTicks(1);
        AssertThat(_match.TryGetBuilding(id, out Building? factory)).IsTrue();
        Press(GameActions.HeroSecondCombat);
        AssertThat(Targets()).IsEqual(new Node3D[] { factory! });

        _input.ConfirmAim(robot, Vector3.Zero, Vector2.Zero);
        _input.ConfirmAim(_match.PlayerHq, Vector3.Zero, Vector2.Zero);
        AssertThat(_refusals.ToArray()).IsEqual(new[] { "Pick an enemy building in sight", "Pick an enemy building in sight" });

        _input.ConfirmAim(factory, Vector3.Zero, Vector2.Zero);
        _match.RunTicks(1);
        AssertThat(_match.Simulation!.GetBuilding(id).Conditions.IsBraced).IsTrue();
    }

    [TestCase]
    public void AChoiceIsMadeByDigitBeforeTheAimAndGoesWithTheCast()
    {
        Start();
        Press(GameActions.HeroSupport);
        Refresh();
        AssertThat(_input.AimedAbility).IsNull();
        AssertThat(_panel.ChoiceButtons.Select(button => button.Text).ToArray()).IsEqual(new[] { "A quarter", "Half", "All" });
        AssertThat(_panel.ChoiceButtons.Select(button => button.Badge!.Key).ToArray()).IsEqual(new[] { "1", "2", "3" });

        Press(GameActions.OfChoice(2)!);
        Refresh();
        AssertThat(_input.AimedAbility).IsEqual(AbilitySlot.Support);
        AssertThat(_panel.ChoiceButtons).IsEmpty();
        _input.ConfirmAim(null, _hero.GlobalPosition + new Vector3(4f, 0f, 0f), Vector2.Zero);
        int before = Metal();
        _match.RunTicks(1);

        AssertThat(before - Metal()).IsEqual(6);
        AssertThat(_refusals).IsEmpty();
    }

    [TestCase]
    public void AChoiceIsMadeByButtonAndPutBackByEscOrItsKey()
    {
        Start();
        Press(GameActions.HeroSupport);
        Refresh();
        _nav.MatchFlow!.HandleEscapePressed();
        AssertThat(_input.ChoosingAbility).IsNull();
        AssertThat(_nav.MatchFlow.CurrentScreen).IsEqual(NexusClash.Ui.Screens.MatchFlowScreen.Playing);

        Press(GameActions.HeroSupport);
        Press(GameActions.HeroSupport);
        AssertThat(_input.ChoosingAbility).IsNull();

        Press(GameActions.HeroSupport);
        Refresh();
        _panel.ChoiceButtons[2].InvokeClick();
        AssertThat(_input.AimedAbility).IsEqual(AbilitySlot.Support);
        _input.ConfirmAim(null, _hero.GlobalPosition + new Vector3(4f, 0f, 0f), Vector2.Zero);
        int before = Metal();
        _match.RunTicks(1);
        AssertThat(before - Metal()).IsEqual(12);
    }

    [TestCase]
    public void AnAbilityKeepsAskingAfterADigitPastItsChoices()
    {
        Start();
        Press(GameActions.HeroSupport);
        Press(GameActions.OfChoice(4)!);
        Press(GameActions.CommandGroups[0]);
        AssertThat(_input.ChoosingAbility).IsEqual(AbilitySlot.Support);
        AssertThat(_input.OfferedChoice!.DisplayName).IsEqual("Spend");

        // Not the build bar's either, until the choice is made or put back.
        _input.ToggleBuildingMode();
        Press(GameActions.OfChoice(4)!);
        AssertThat(_input.ChoosingAbility).IsEqual(AbilitySlot.Support);
        AssertThat(_nav.PlacementController.IsPlacing || _input.LiveBuildKeys.IsBuilding).IsFalse();
    }

    /// <summary>A match against a Bot that does nothing, with the test Hero out on open ground and selected.</summary>
    private void Start(AbilityTargeting second = AbilityTargeting.EnemyUnit)
    {
        _caster = TestCasterHero.Install(second);
        SceneRoutes.UseMatchSettings(MatchSettings.Default with { Seats = MatchSeats.HostVsBot });
        _nav = UiTestHelper.CreateMatchScene(out _host);
        SceneRoutes.SceneChanger = _ => { };
        _match = _nav.Arena!.MatchController;
        _match.SetBotEnabled(false);
        _input = _nav.Arena.PlayerInput;
        _panel = _nav.Hud!.SelectionView;
        _refusals.Clear();
        _input.OrderRefusedAtCursor += (reason, _) => _refusals.Add(reason);
        _input.OrderRefused += _refusals.Add;
        _match.SetGoods(SideId.Cyan, ShippedGoods.Of(500, 500, 500, 500, 500));
        MatchStaging.FinishConstruction(UiTestHelper.PlacePlayerBuilding(_match, HeroIds.SwitchRoom));
        for (int tick = 0; tick < 5 * TickRate.TicksPerSecond && Hero() == null; tick++)
        {
            _match.RunTicks(1);
        }

        _hero = Hero()!;
        MatchStaging.WalkUnit(_hero, _match.PlayerHq!.GlobalPosition + new Vector3(9f, 0f, 6f));
        _match.RunTicks(1);
        _input.Selection.SelectSingleUnit(_hero);
        Refresh();
    }

    private Unit? Hero() => _match.GetUnits(SideId.Cyan).FirstOrDefault(unit => unit.Definition is { IsHero: true });

    private Unit Spawn(SideId side, Vector3 fromHero)
    {
        Unit unit = _match.SpawnUnit(side, UnitIds.CombatRobot, _hero.GlobalPosition + fromHero);
        _match.RunTicks(1);
        return unit;
    }

    private UnitView ViewOf(Unit unit) => _match.LastView!.Units.Single(view => view.Id == unit.Id);

    private int Metal() => _match.LastView!.SideOf(SideId.Cyan)!.Goods!.Value[ShippedGoods.Metal];

    private Node3D[] Targets() => _input.Aim is var (hero, ability) ? [.. _input.TargetsOf(hero, ability)] : [];

    private void Press(GameAction key) => _input.HandleHotkey(key, addHeld: false, _match);

    private void Refresh() => _panel.Refresh(_input.Selection, _match.GetSide(SideId.Cyan), _match);
}

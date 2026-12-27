using System;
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
using NexusClash.Simulation.Units;
using NexusClash.Tests.Shared;
using NexusClash.Tools;
using NexusClash.Ui.Hud.SelectionPanel;
using NexusClash.World;
using Goblins = NexusClash.Simulation.Tests.Shared.ShippedSnaggletooths;
using HeroIds = NexusClash.Simulation.Tests.Shared.ShippedHeroes;
using static GdUnit4.Assertions;

namespace NexusClash.Tests.Player;

/// <summary>The player throws Auntie Fizz's bomb, rolls her barrel and has her take a site apart, and sees each of them at work.</summary>
[TestSuite]
[RequireGodotRuntime]
public sealed class FizzInputTests
{
    private Node3D? _host;
    private NavSceneRoot _nav = null!;
    private MatchController _match = null!;
    private HumanPlayerInput _input = null!;
    private SelectionPanelView _panel = null!;
    private AbilityAreas _areas = null!;
    private Unit _fizz = null!;
    private Vector3 _spot;
    private readonly List<string> _refusals = [];

    [BeforeTest]
    public void SetUp()
    {
        SceneRoutes.UseMatchSettings(MatchSettings.Default with { Seats = MatchSeats.HostVsBot, Factions = [Goblins.Id, new DefinitionId("clankers")] });
        _nav = UiTestHelper.CreateMatchScene(out _host);
        SceneRoutes.SceneChanger = _ => { };
        _match = _nav.Arena!.MatchController;
        _match.SetBotEnabled(false);
        _input = _nav.Arena.PlayerInput;
        _panel = _nav.Hud!.SelectionView;
        _areas = _nav.GetNode<AbilityAreas>("MatchSystems/AbilityAreas");
        _refusals.Clear();
        _input.OrderRefusedAtCursor += (reason, _) => _refusals.Add(reason);
        _input.OrderRefused += _refusals.Add;
        _spot = OpenGround.Near(_match, _match.PlayerHq!.GlobalPosition + new Vector3(0f, 0f, 14f), 7f);
        _fizz = _match.SpawnUnit(SideId.Cyan, HeroIds.Fizz, _spot);
        _match.RunTicks(1);
        _input.Selection.SelectSingleUnit(_fizz);
        Refresh();
    }

    [AfterTest]
    public void TearDown()
    {
        UiTestHelper.CleanupUiSingletonsAndHost(_host!);
        TestSceneRoutes.Reset();
    }

    [TestCase]
    public void TheBombStaysOnTheEnemyItWasThrownAtAndGoesWhenItBlowsUp()
    {
        Unit enemy = Enemy(new Vector3(5f, 0f, 0f));
        AssertThat(_panel.AbilityButtons.Count(button => button.IconTexture != null)).IsEqual(5);

        Press(GameActions.HeroFirstCombat);
        AssertThat(_input.AimedAbility).IsEqual(AbilitySlot.FirstCombat);
        _input.ConfirmAim(null, enemy.GlobalPosition + new Vector3(3f, 0f, 0f), Vector2.Zero);
        _input.ConfirmAim(_fizz, Vector3.Zero, Vector2.Zero);
        AssertThat(_refusals.ToArray()).IsEqual(new[] { "Pick an enemy Unit", "Pick an enemy Unit" });
        _input.ConfirmAim(enemy, Vector3.Zero, Vector2.Zero);
        _match.RunTicks(2);
        Refresh();

        AssertThat(_input.AimedAbility).IsNull();
        AssertThat(ButtonOf(AbilitySlot.FirstCombat).CooldownText).IsEqual(ShippedAbilities.Cooldown(HeroIds.Fizz, AbilitySlot.FirstCombat));
        AbilityAreaVisual bomb = _areas.Visuals.Values.Single();
        MatchStaging.WalkUnit(enemy, _spot + new Vector3(5f, 0f, 3f));
        _match.RunTicks(1);
        _areas._Process(0.1);
        AssertThat(bomb.Position.DistanceTo(enemy.Position)).IsLess(0.01f);

        int hp = HpOf(enemy);
        _match.RunTicks(3 * TickRate.TicksPerSecond);
        AssertThat(_areas.Visuals.Count).IsEqual(0);
        AssertThat(HpOf(enemy)).IsLess(hp);
    }

    [TestCase]
    public void ABombOutOfRangeIsRefusedAndStaysAimed()
    {
        Unit enemy = Enemy(new Vector3(0f, 0f, 11f));

        Press(GameActions.HeroFirstCombat);
        _input.ConfirmAim(enemy, Vector3.Zero, Vector2.Zero);

        AssertThat(_refusals.Single()).IsEqual("Out of range");
        AssertThat(_input.AimedAbility).IsEqual(AbilitySlot.FirstCombat);
    }

    [TestCase]
    public void TheBarrelGlidesTowardsTheClickUntilItMeetsAnEnemy()
    {
        Unit enemy = Enemy(new Vector3(6f, 0f, 0f));

        Press(GameActions.HeroSecondCombat);
        _input.ConfirmAim(null, enemy.GlobalPosition, Vector2.Zero);
        _match.RunTicks(2);
        Refresh();
        AssertThat(ButtonOf(AbilitySlot.SecondCombat).CooldownText).IsEqual(ShippedAbilities.Cooldown(HeroIds.Fizz, AbilitySlot.SecondCombat));
        AbilityAreaVisual barrel = _areas.Visuals.Values.Single();
        float start = barrel.Position.X;
        _areas._Process(0.1);
        _match.RunTicks(3);
        barrel._Process(0.05);
        float halfway = barrel.Position.X;
        barrel._Process(0.05);

        AssertThat(halfway).IsGreater(start);
        AssertThat(barrel.Position.X).IsGreater(halfway);
        int hp = HpOf(enemy);
        _match.RunTicks(2 * TickRate.TicksPerSecond);
        AssertThat(_areas.Visuals.Count).IsEqual(0);
        AssertThat(HpOf(enemy)).IsLess(hp);
    }

    [TestCase]
    public void FindersKeepersTakesOnlyAConstructionSiteAndBothSidesOfItAreShown()
    {
        Building finished = EnemyBuilding(new Vector3(-3f, 0f, 0f), isSite: false);
        Building site = EnemyBuilding(new Vector3(3f, 0f, 0f), isSite: true);

        Press(GameActions.HeroSupport);
        _input.ConfirmAim(null, Vector3.Zero, Vector2.Zero);
        _input.ConfirmAim(finished, Vector3.Zero, Vector2.Zero);
        AssertThat(_refusals.ToArray()).IsEqual(new[] { "Pick an enemy building in sight", "Pick a Construction site" });
        _input.ConfirmAim(site, Vector3.Zero, Vector2.Zero);
        _match.RunTicks(TickRate.TicksPerSecond);
        Refresh();

        AssertThat(_panel.DetailsLabel.Text).Contains($"Taking {site.Definition!.DisplayName} apart");
        AssertThat(site.ConditionIcon!.Visible).IsTrue();
        _input.Selection.SelectSingleBuilding(site);
        Refresh();
        AssertThat(StatusText.Conditions(_match.LastView!.Buildings.Single(building => building.Id == site.Id).Conditions)).IsEqual("A Hero is taking it apart");

        MatchStaging.WalkUnit(_fizz, _spot + new Vector3(0f, 0f, -5f));
        _match.RunTicks(2);
        AssertThat(site.ConditionIcon.Visible).IsFalse();
    }

    /// <summary>What it has left, 0 once it is gone.</summary>
    private int HpOf(Unit unit) => _match.Simulation!.TryGetUnit(unit.Id, out UnitState state) ? state.Hp : 0;

    private Unit Enemy(Vector3 from)
    {
        Unit enemy = _match.SpawnUnit(SideId.Orange, UnitIds.CombatRobot, _spot + from);
        MatchStaging.SetAmmo(enemy, 0);
        _match.RunTicks(1);
        return enemy;
    }

    private Building EnemyBuilding(Vector3 from, bool isSite)
    {
        EntityId id = _match.Simulation!.AddBuilding(SideId.Orange, BuildingIds.Turret, _match.OnGround(_spot + from).ToNumerics(), underConstruction: isSite);
        _match.RunTicks(2);
        AssertThat(_match.TryGetBuilding(id, out Building? building)).IsTrue();
        return building!;
    }

    private void Press(GameAction key) => _input.HandleHotkey(key, addHeld: false, _match);

    private AbilityButton ButtonOf(AbilitySlot slot) => _panel.AbilityButtons.Single(button => button.Slot == slot);

    private void Refresh()
    {
        _panel.AimedAbility = _input.AimedAbility;
        _panel.Refresh(_input.Selection, _match.GetSide(SideId.Cyan), _match);
    }
}

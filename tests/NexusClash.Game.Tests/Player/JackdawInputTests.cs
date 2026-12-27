using System.Collections.Generic;
using System.Linq;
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
using NexusClash.Tests.Shared;
using NexusClash.Tools;
using NexusClash.Ui.Hud.SelectionPanel;
using NexusClash.World;
using Crows = NexusClash.Simulation.Tests.Shared.ShippedBlackquill;
using HeroIds = NexusClash.Simulation.Tests.Shared.ShippedHeroes;
using static GdUnit4.Assertions;

namespace NexusClash.Tests.Player;

/// <summary>The player has Captain Jackdaw Finch swing to an edge, and break a building of the enemy.</summary>
[TestSuite]
[RequireGodotRuntime]
public sealed class JackdawInputTests
{
    private Node3D? _host;
    private MatchController _match = null!;
    private HumanPlayerInput _input = null!;
    private SelectionPanelView _panel = null!;
    private Unit _jackdaw = null!;
    private Vector3 _spot;
    private readonly List<string> _refusals = [];

    [BeforeTest]
    public void SetUp()
    {
        SceneRoutes.UseMatchSettings(MatchSettings.Default with { Seats = MatchSeats.HostVsBot, Factions = [Crows.Id, new DefinitionId("clankers")] });
        NavSceneRoot nav = UiTestHelper.CreateMatchScene(out _host);
        SceneRoutes.SceneChanger = _ => { };
        _match = nav.Arena!.MatchController;
        _match.SetBotEnabled(false);
        _input = nav.Arena.PlayerInput;
        _panel = nav.Hud!.SelectionView;
        _refusals.Clear();
        _input.OrderRefusedAtCursor += (text, _) => _refusals.Add(text);
        _spot = OpenGround.Near(_match, _match.PlayerHq!.GlobalPosition + new Vector3(0f, 0f, 14f), 7f);
        _jackdaw = _match.SpawnUnit(SideId.Cyan, HeroIds.JackdawFinch, _spot);
        _match.RunTicks(1);
        _input.Selection.SelectSingleUnit(_jackdaw);
        Refresh();
    }

    [AfterTest]
    public void TearDown()
    {
        UiTestHelper.CleanupUiSingletonsAndHost(_host!);
        TestSceneRoutes.Reset();
    }

    [TestCase]
    public void HeSwingsToABuildingButNotToOpenGround()
    {
        Building factory = AddEnemy(_spot + new Vector3(0f, 0f, 6f), isFinished: true);
        Press(GameActions.HeroFirstCombat);
        _input.ConfirmAim(null, _spot, Vector2.Zero);
        AssertThat(_refusals.Single()).IsEqual("Aim at a building in sight or a Cliff edge");
        AssertThat(_input.AimedAbility).IsEqual(AbilitySlot.FirstCombat);

        _input.ConfirmAim(null, factory.GetClosestEdgePoint(_jackdaw.GlobalPosition), Vector2.Zero);
        _match.RunTicks(2);
        AssertThat(_jackdaw.IsDrawnFlying).IsTrue();
        _match.RunTicks(TickRate.TicksPerSecond);
        AssertThat(_jackdaw.IsDrawnFlying).IsFalse();
        AssertThat(_jackdaw.GetHorizontalDistanceToEdge(factory.GetClosestEdgePoint(_jackdaw.GlobalPosition))).IsLess(1.5f);
    }

    [TestCase]
    public void WhatHeBreaksIsMarkedAndTheRestIsRefused()
    {
        Building factory = AddEnemy(_spot + new Vector3(0f, 0f, 3.5f), isFinished: true);
        Building site = AddEnemy(_spot + new Vector3(4.5f, 0f, 0f), isFinished: false);
        Refresh();
        AssertThat(_panel.DetailsLabel.Text).Contains("On guard");

        Press(GameActions.HeroSupport);
        _input.ConfirmAim(site, default, Vector2.Zero);
        AssertThat(_refusals.Single()).IsEqual("Pick a finished building");
        _input.ConfirmAim(factory, default, Vector2.Zero);
        _match.RunTicks(2);
        Refresh();
        AssertThat(_panel.DetailsLabel.Text).Contains("Taking Metal Factory apart");

        _match.RunTicks(6 * TickRate.TicksPerSecond);
        AssertThat(factory.ConditionIcon!.Visible).IsTrue();
        AssertThat(factory.IsOperational).IsFalse();
        _input.Selection.SelectSingleBuilding(factory);
        Refresh();
        AssertThat(_panel.DetailsLabel.Text).Contains("Broken: does no work until it is back at full HP");
    }

    private Building AddEnemy(Vector3 at, bool isFinished)
    {
        EntityId id = _match.Simulation!.AddBuilding(SideId.Orange, BuildingIds.MetalFactory, _match.OnGround(at).ToNumerics(), underConstruction: !isFinished);
        _match.RunTicks(1);
        return _match.GetBuildings(SideId.Orange).Single(building => building.Id == id);
    }

    private void Press(GameAction key)
    {
        _input.HandleHotkey(key, addHeld: false, _match);
        _match.RunTicks(2);
        Refresh();
    }

    private void Refresh() => _panel.Refresh(_input.Selection, _match.GetSide(SideId.Cyan), _match);
}

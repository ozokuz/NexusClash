using System.Collections.Generic;
using System.Linq;
using GdUnit4;
using Godot;
using NexusClash.App;
using NexusClash.Entities.Buildings;
using NexusClash.Entities.Deposits;
using NexusClash.Entities.Units;
using NexusClash.Heroes.Visuals;
using NexusClash.Match;
using NexusClash.Player;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Tests.Shared;
using NexusClash.Tools;
using NexusClash.Ui.Hud.SelectionPanel;
using NexusClash.World;
using HeroIds = NexusClash.Simulation.Tests.Shared.ShippedHeroes;
using Kobolds = NexusClash.Simulation.Tests.Shared.ShippedCinderhoard;
using static GdUnit4.Assertions;

namespace NexusClash.Tests.Player;

/// <summary>The player has Vexarra, the Waking Dream grow, breathe fire, fly, smell and fetch.</summary>
[TestSuite]
[RequireGodotRuntime]
public sealed class VexarraInputTests
{
    private Node3D? _host;
    private NavSceneRoot _nav = null!;
    private MatchController _match = null!;
    private HumanPlayerInput _input = null!;
    private SelectionPanelView _panel = null!;
    private Unit _vexarra = null!;
    private Vector3 _spot;
    private readonly List<string> _refusals = [];

    [BeforeTest]
    public void SetUp()
    {
        SceneRoutes.UseMatchSettings(MatchSettings.Default with { Seats = MatchSeats.HostVsBot, Factions = [Kobolds.Id, new DefinitionId("clankers")] });
        _nav = UiTestHelper.CreateMatchScene(out _host);
        SceneRoutes.SceneChanger = _ => { };
        _match = _nav.Arena!.MatchController;
        _match.SetBotEnabled(false);
        _input = _nav.Arena.PlayerInput;
        _panel = _nav.Hud!.SelectionView;
        _refusals.Clear();
        _input.OrderRefused += _refusals.Add;
        _spot = OpenGround.Near(_match, _match.PlayerHq!.GlobalPosition + new Vector3(0f, 0f, 14f), 7f);
        _vexarra = _match.SpawnUnit(SideId.Cyan, HeroIds.Vexarra, _spot);
        _match.RunTicks(1);
        _input.Selection.SelectSingleUnit(_vexarra);
        Refresh();
    }

    [AfterTest]
    public void TearDown()
    {
        UiTestHelper.CleanupUiSingletonsAndHost(_host!);
        TestSceneRoutes.Reset();
    }

    [TestCase]
    public void SheGrowsWithTheHoardAndIsDrawnInTheAirWhileSheFlies()
    {
        MatchStaging.SetGoods(_match, SideId.Cyan, []);
        _match.RunTicks(1);
        float small = _vexarra.DrawnSize;
        HoardRecord hoard = _match.Definitions!.GetFaction(Kobolds.Id).Hoard!;
        MatchStaging.SetGoods(_match, SideId.Cyan, [new(new DefinitionId("wood"), hoard.MaxLevel * hoard.WeightPerLevel)]);
        _match.RunTicks(1);
        AssertThat(small).IsLess(_vexarra.DrawnSize);
        AssertThat(_vexarra.DrawnSize).IsEqual(1f);

        Press(Key.X);
        AssertThat(_input.AimedAbility).IsEqual(AbilitySlot.SecondCombat);
        _input.ConfirmAim(null, _spot + new Vector3(6f, 0f, 0f), Vector2.Zero);
        _match.RunTicks(2);
        AssertThat(_vexarra.IsDrawnFlying).IsTrue();
        _match.RunTicks(TickRate.TicksPerSecond);
        AssertThat(_vexarra.IsDrawnFlying).IsFalse();
    }

    [TestCase]
    public void TakeWingIsRefusedOnGroundThePlayerDoesNotSee()
    {
        List<string> refusals = [];
        _input.OrderRefusedAtCursor += (text, _) => refusals.Add(text);
        MatchStaging.WalkUnit(_vexarra, _spot);
        Vector3 hidden = Enumerable.Range(0, 32).Select(i => _vexarra.GlobalPosition + (Vector3.Forward.Rotated(Vector3.Up, Mathf.Tau * i / 32f) * 13.5f))
            .First(point => !_match.FogOfWar!.IsVisibleToPlayer(point));

        Press(Key.X);
        _input.ConfirmAim(null, hidden, Vector2.Zero);

        AssertThat(refusals.Single()).IsEqual("Target not visible");
        AssertThat(_input.AimedAbility).IsEqual(AbilitySlot.SecondCombat);
    }

    [TestCase]
    public void DragonfireLiesTheWayItWasAimedAndAirliftSaysWhenSheIsBack()
    {
        MatchStaging.SetGoods(_match, SideId.Cyan, [.. new[] { "wood", "ore", "crystal", "metal" }.Select(good => new GoodAmount(new DefinitionId(good), 100))]);
        Building nest = UiTestHelper.PlacePlayerBuilding(_match, HeroIds.VolcanoNest);
        MatchStaging.FinishConstruction(nest);
        Press(Key.Z);
        _input.ConfirmAim(null, _spot + new Vector3(5f, 0f, 0f), Vector2.Zero);
        _match.RunTicks(2);
        AbilityAreaVisual fire = _nav.GetNode<AbilityAreas>("MatchSystems/AbilityAreas").Visuals.Values.Single();
        AssertThat(Mathf.Abs(fire.Rotation.Y - (Mathf.Pi * 0.5f))).IsLess(0.05f);

        Press(Key.C);
        Deposit deposit = _match.Deposits.First(each => _input.WhyNoTarget(_input.Aim!.Value.Hero, _input.Aim.Value.Ability, each, default) == null);
        _input.ConfirmAim(deposit, default, Vector2.Zero);
        _match.RunTicks(2);
        _input.Selection.SelectSingleBuilding(nest);
        Refresh();
        AssertThat(_panel.HeroHomeText).IsEqual($"Vexarra, the Waking Dream is back in {ShippedAbilities.WholeSeconds(ShippedAbilities.Effect<FetchFromDeposit>(HeroIds.Vexarra).AwaySeconds)} s");
        Press(Key.H);
        AssertThat(_refusals.Single()).IsEqual($"Your Hero is back in {ShippedAbilities.WholeSeconds(ShippedAbilities.Effect<FetchFromDeposit>(HeroIds.Vexarra).AwaySeconds)} s");
    }

    [TestCase]
    public void WhatSheSmellsIsMarkedInTheWorldAndNamedInThePanel()
    {
        VexarraStaging.StageDelivery(_match, SideId.Orange, _match.OrangeHq!.GlobalPosition + new Vector3(-8f, 0f, -8f));
        Refresh();

        AssertThat(_nav.GetNode<ScentMarkers>("MatchSystems/ScentMarkers").Markers.Single().Text).IsEqual("Smells Ore");
        AssertThat(_panel.DetailsLabel.Text).Contains("Smells Ore at Orange");
    }

    private void Press(Key key)
    {
        _input.HandleHotkey(key, shiftHeld: false, _match);
        _match.RunTicks(2);
        Refresh();
    }

    private void Refresh() => _panel.Refresh(_input.Selection, _match.GetSide(SideId.Cyan), _match);
}

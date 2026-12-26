using System;
using System.Collections.Generic;
using System.Linq;
using GdUnit4;
using Godot;
using NexusClash.App;
using NexusClash.Entities.Buildings;
using NexusClash.Entities.Piles;
using NexusClash.Entities.Units;
using NexusClash.Match;
using NexusClash.Player;
using NexusClash.Simulation;
using NexusClash.Simulation.Combat;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Tests.Shared;
using NexusClash.Tools;
using NexusClash.Ui.Hud.SelectionPanel;
using NexusClash.Ui.Hud.TopStrip;
using NexusClash.World;
using static GdUnit4.Assertions;

namespace NexusClash.Tests.Player;

/// <summary>In Long Combined Alt with a right-click sends fighters to rob, crates can be picked up, and whoever is robbed is warned.</summary>
[TestSuite]
[RequireGodotRuntime]
public sealed class RaidInputTests
{
    private static readonly DefinitionId _sawmill = new("sawmill");
    private static readonly DefinitionId _planks = new("planks");

    private Node3D? _host;
    private NavSceneRoot _nav = null!;
    private MatchController _match = null!;
    private HumanPlayerInput _input = null!;
    private readonly List<string> _refusals = [];

    [BeforeTest]
    public void SetUp()
    {
        SceneRoutes.UseMatchSettings(PresetLibrary.BuiltIn.ApplyMode(MatchSettings.Default with { MapSeed = 4242 }, new DefinitionId("long_combined")));
        _nav = UiTestHelper.CreateMatchScene(out _host);
        _match = _nav.MatchController;
        _input = _nav.PlayerInput;
        _match.SetBotEnabled(false);
        _match.RunTicks(1);
        _refusals.Clear();
        _input.OrderRefused += _refusals.Add;
        _input.OrderRefusedAtCursor += (reason, _) => _refusals.Add(reason);
    }

    [AfterTest]
    public void TearDown() => UiTestHelper.CleanupUiSingletonsAndHost(_host!);

    [TestCase]
    public void AltClickRobsWhileAPlainClickAttacksAndTheLoadShows()
    {
        Building hq = _match.OrangeHq!;
        Unit raider = Spawn(SideId.Cyan, hq, Inward(hq) * 12f); // Its Side sees the Sawmill then.
        Building mill = AddMill(SideId.Orange, hq);
        MatchStaging.SetAmmo(raider, 5);
        _input.Selection.SelectSingleUnit(raider);
        AssertThat(_input.RaidHintFor(mill, mill.GlobalPosition)).IsEqual($"Alt+right-click to rob the {mill.DisplayName}");

        _input.HandleRightClickTarget(mill, mill.GlobalPosition, shiftHeld: false);
        _match.RunTicks(1);
        AssertThat(_match.Simulation!.GetUnit(raider.Id).Weapon!.Order).IsEqual(CombatOrder.Attacking);

        _input.HandleRightClickTarget(mill, mill.GlobalPosition, shiftHeld: false, altHeld: true);
        AssertThat(RunUntil(() => _match.Simulation.GetUnit(raider.Id).Stolen != null)).IsTrue();
        _match.RunTicks(1);
        AssertThat(raider.CarriedLoad!.Good!.Value).IsEqual(_planks);
        SelectionPanelView panel = _nav.Hud!.SelectionView;
        panel.Refresh(_input.Selection, _match.GetSide(SideId.Cyan), _match);
        AssertThat(panel.DetailsLabel.Text).Contains($"Carrying stolen Planks to {_match.PlayerHq!.DisplayName}");
        AssertThat(_refusals).IsEmpty();
    }

    [TestCase]
    public void TheOwnerIsWarnedBeforeAnythingIsGoneAndThenToldWhatIs()
    {
        Building mill = AddMill(SideId.Cyan, _match.PlayerHq!);
        Unit raider = Spawn(SideId.Orange, mill, new Vector3(3f, 0f, 0f));
        MatchStaging.SetAmmo(raider, 0);
        TheftNotice notice = _nav.Hud!.TheftNotice;

        _match.Simulation!.Submit(SideId.Orange, MatchOrder.ForUnits(MatchOrderKind.Steal, SideId.Orange, [raider.Id], mill.Id));
        AssertThat(RunUntil(() => notice.IsVisible)).IsTrue();
        AssertThat(notice.Button.Text).IsEqual($"Your {mill.DisplayName} is being robbed");
        AssertThat(_match.Simulation.GetUnit(raider.Id).Stolen).IsNull();

        AssertThat(RunUntil(() => _match.Simulation.GetUnit(raider.Id).Stolen != null)).IsTrue();
        AssertThat(notice.Button.Text).IsEqual($"4 Planks stolen from your {mill.DisplayName}");
    }

    [TestCase]
    public void AFighterPicksUpACrate()
    {
        Unit fighter = Spawn(SideId.Cyan, _match.PlayerHq!, new Vector3(6f, 0f, 6f));
        _match.Simulation!.AddPile(_planks, (fighter.GlobalPosition + new Vector3(3f, 0f, 0f)).ToNumerics(), 3, 60f);
        _match.RunTicks(1);
        Pile crate = _nav.GetNode<PileViews>("MatchSystems/Piles").Visuals.Values.Single();
        _input.Selection.SelectSingleUnit(fighter);
        AssertThat(_input.PileHintFor(crate)).Contains("Right-click to pick up 3 Planks");

        _input.HandleRightClickTarget(crate.HitBody, crate.GlobalPosition, shiftHeld: false);
        AssertThat(RunUntil(() => _match.Simulation.GetUnit(fighter.Id).Stolen != null)).IsTrue();
        AssertThat(_refusals).IsEmpty();
    }

    private static Vector3 Inward(Building hq) => new(hq.GlobalPosition.X < 0f ? 1f : -1f, 0f, 0f);

    private Building AddMill(SideId side, Building hq)
    {
        EntityId mill = MatchStaging.AddFinished(_match, side, _sawmill, hq.GlobalPosition + (Inward(hq) * 9f));
        MatchStaging.AddGoods(_match, mill, StoreRole.OutTray, [new GoodAmount(_planks, 8)]);
        _match.Simulation!.Submit(side, MatchOrder.SetHaulers(side, hq.Id, 0));
        _match.RunTicks(1);
        AssertThat(_match.TryGetBuilding(mill, out Building? building)).IsTrue();
        return building!;
    }

    private Unit Spawn(SideId side, Building near, Vector3 offset)
    {
        EntityId id = MatchStaging.SpawnUnit(_match, side, UnitIds.CombatRobot, _match.OnGround(near.GlobalPosition + offset));
        _match.RunTicks(1);
        AssertThat(_match.TryGetUnit(id, out Unit? unit)).IsTrue();
        return unit!;
    }

    private bool RunUntil(Func<bool> condition)
    {
        for (int tick = 0; tick < 30 * TickRate.TicksPerSecond && !condition(); tick++)
        {
            _match.RunTicks(1);
        }

        return condition();
    }
}

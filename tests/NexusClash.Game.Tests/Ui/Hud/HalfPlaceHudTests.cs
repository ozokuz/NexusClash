using System;
using GdUnit4;
using Godot;
using NexusClash.Entities.Buildings;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Goods;
using NexusClash.Tests.Shared;
using NexusClash.Tools;
using NexusClash.Ui.Hud.TopStrip;
using static GdUnit4.Assertions;

namespace NexusClash.Tests.Ui.Hud;

/// <summary>Units that take half a place show in the Stockpile bar and hold up a factory exactly where the match does.</summary>
[TestSuite]
[RequireGodotRuntime]
public sealed class HalfPlaceHudTests
{
    private IDisposable _rules = null!;
    private Node3D? _host;
    private MatchController _match = null!;
    private StockpileBarView _bar = null!;

    [BeforeTest]
    public void SetUp()
    {
        _rules = WreckageRules.Install();
        NavSceneRoot nav = UiTestHelper.CreateMatchScene(out _host);
        _match = nav.MatchController;
        _bar = nav.Hud!.StockpileBar;
        _match.SetBotEnabled(false);
        _match.SetGoods(SideId.Cyan, ShippedGoods.Of(5000, 5000, 5000, 5000, 5000));
    }

    [AfterTest]
    public void TearDown()
    {
        UiTestHelper.CleanupUiSingletonsAndHost(_host!);
        _rules.Dispose();
    }

    [TestCase]
    public void TheBarCountsHalvesAndSaysHowManyUnitsThereAre()
    {
        int opening = _match.GetSide(SideId.Cyan).LiveUnitCount;
        int cap = _match.GetSide(SideId.Cyan).UnitCap;
        Spawn(WreckageRules.Sprocket);
        AssertThat(_bar.UnitCapText).IsEqual($"{opening}½/{cap}");
        AssertThat(_bar.UnitCapTooltip().Body).StartsWith($"{opening + 1} Units take {opening}½ of {cap} places: {opening + 1} alive");

        Spawn(WreckageRules.Sprocket);
        AssertThat(_bar.UnitCapText).IsEqual($"{opening + 1}/{cap}");
    }

    [TestCase]
    public void WithHalfAPlaceLeftASmallUnitFitsAndABigOneWaits()
    {
        SideState side = _match.GetSide(SideId.Cyan);
        Building factory = UiTestHelper.PlacePlayerBuilding(_match, BuildingIds.RobotFactory);
        MatchStaging.FinishConstruction(factory);
        while (side.LiveUnitCount < side.UnitCap - 1)
        {
            Spawn(UnitIds.Worker);
        }

        Spawn(WreckageRules.Sprocket);
        AssertThat(_bar.UnitCapText).IsEqual($"{side.UnitCap - 1}½/{side.UnitCap}");
        AssertThat(_bar.IsAtUnitCap).IsFalse();
        GoodAmounts goods = _match.LastView!.SideOf(SideId.Cyan)!.Goods!.Value;

        factory.ProductionBuilding!.EnqueueUnit(UnitIds.CombatRobot, _match);
        _match.RunTicks(2);
        AssertThat(factory.ProductionBuilding.GetWaitingReason(side, goods, _match.Config)).IsEqual("Unit cap reached");
        factory.ProductionBuilding.RemoveWaitingEntry(0, _match);
        factory.ProductionBuilding.EnqueueUnit(WreckageRules.Sprocket, _match);
        _match.RunTicks(2);

        AssertThat(factory.ProductionBuilding.HasActiveBuild).IsTrue();
        AssertThat(_bar.UnitCapText).IsEqual($"{side.UnitCap}/{side.UnitCap}");
        AssertThat(_bar.IsAtUnitCap).IsTrue();
    }

    private void Spawn(Simulation.Definitions.DefinitionId unit)
    {
        _match.SpawnUnit(SideId.Cyan, unit, _match.PlayerHq!.GlobalPosition + new Vector3(8f, 0f, 8f));
        _match.RunTicks(1);
    }
}

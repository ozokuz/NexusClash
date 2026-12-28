using System.Linq;
using GdUnit4;
using Godot;
using NexusClash.App;
using NexusClash.Entities.Deposits;
using NexusClash.Entities.Units;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Views;
using NexusClash.Tests.Shared;
using NexusClash.Tools;
using NexusClash.World;
using NexusClash.World.Growth;
using static GdUnit4.Assertions;

namespace NexusClash.Tests.World.Growth;

/// <summary>What the player sees of a felled tree that comes back.</summary>
[TestSuite]
[RequireGodotRuntime]
public sealed class TreeStumpTests
{
    private Node3D? _host;
    private NavSceneRoot _nav = null!;
    private MatchController _match = null!;

    [BeforeTest]
    public void SetUp()
    {
        FillSwitch.IsOn = true;
        MatchSettings settings = PresetLibrary.BuiltIn.ApplyMode(MatchSettings.Default, new DefinitionId("short_economy")) with { MapSeed = 42 };
        SceneRoutes.UseMatchSettings(settings with { Map = settings.Fit(settings.Map) });
        _nav = UiTestHelper.CreateMatchScene(out _host);
        _match = _nav.MatchController;
        _match.SetBotEnabled(false);
    }

    [AfterTest]
    public void TearDown()
    {
        UiTestHelper.CleanupUiSingletonsAndHost(_host!);
        FillSwitch.IsOn = false;
    }

    [TestCase]
    public void AShootShowsBesideTheStumpUntilSomebodyWalksBy()
    {
        TreeStumps stumps = _nav.GetNode<TreeStumps>("%TreeStumps");
        _match.RunTicks(2);
        Unit[] units = [.. _match.GetUnits(SideId.Cyan)];
        Vector3 hq = _match.GetHq(SideId.Cyan)!.GlobalPosition;
        Deposit tree = _match.Deposits
            .Where(deposit => deposit.IsPartOfFill && deposit.Good == ShippedGoods.Wood && units.All(unit => unit.GlobalPosition.DistanceTo(deposit.GlobalPosition) > 4f))
            .MinBy(deposit => deposit.GlobalPosition.DistanceTo(hq))!;
        _match.Simulation!.ExtractFromDeposit(tree.Id, 100000);
        _match.RunTicks(TickRate.TicksPerSecond);
        AssertThat(stumps.Shown.Count).IsEqual(1);
        AssertThat(stumps.ShownShoots.Count).IsEqual(0);
        AssertThat(CardOf(tree)).Contains("a stump: back within");

        for (int second = 0; second < 600 && stumps.ShownShoots.Count == 0; second++)
        {
            _match.RunTicks(TickRate.TicksPerSecond);
        }

        AssertThat(stumps.ShownShoots.Count).IsEqual(1);
        AssertThat(tree.RemainingYield).IsEqual(0);
        AssertThat(CardOf(tree)).Contains("a new shoot: back within");

        LanTestHelper.WarpUnit(units[0], tree.GlobalPosition);
        _match.RunTicks(TickRate.TicksPerSecond);
        AssertThat(stumps.ShownShoots.Count).IsEqual(0);
        AssertThat(CardOf(tree)).Contains("a stump: back within");
    }

    private string CardOf(Deposit tree)
    {
        AssertThat(_match.LastView!.TryGetDeposit(tree.Id, out DepositView? shown)).IsTrue();
        return _nav.PlayerInput.DepositHintFor(shown!);
    }
}

using System.Linq;
using System.Threading.Tasks;
using GdUnit4;
using Godot;
using NexusClash.Data;
using NexusClash.Entities.Deposits;
using NexusClash.Entities.Units;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Tests.Shared;
using NexusClash.Tools;
using static GdUnit4.Assertions;

namespace NexusClash.Tests.Entities.Deposits;

/// <summary>A Deposit that comes back, as the local player finds out about it.</summary>
[TestSuite]
[RequireGodotRuntime]
public sealed class RegrowingDepositTests
{
    private Node3D? _host;
    private NavSceneRoot _nav = null!;
    private MatchController _match = null!;
    private OpenCountry? _country;

    [BeforeTest]
    public void SetUp()
    {
        _country = new OpenCountry();
        var rules = (MatchRulesResource)MatchConfig.LoadDefaultRules().Duplicate();
        var mode = (MatchModeDefinition)rules.ModeCatalog!.Modes[0].Duplicate();
        mode.DepositGrowth = new DepositGrowthDefinition { HealthyShare = 0.5f, RefillSeconds = 1000f, SlowRefillSeconds = 1000f, ReturnSeconds = 12f, ReturnShare = 0.1f, SteadySeconds = 100f };
        rules.ModeCatalog = new MatchModeCatalogResource { Modes = [mode, .. rules.ModeCatalog.Modes[1..]] };
        _nav = UiTestHelper.CreateMatchScene(out _host, rules);
        _match = _nav.Arena!.MatchController;
    }

    [AfterTest]
    public void TearDown()
    {
        UiTestHelper.CleanupUiSingletonsAndHost(_host!);
        _country?.Dispose();
    }

    [TestCase]
    public async Task ADepositThatComesBackOutOfSightShowsOnlyOnceSomeoneLooks()
    {
        Unit scout = _match.GetUnits(SideId.Cyan)[0];
        Vector3 home = scout.GlobalPosition;
        Deposit deposit = _match.Deposits
            .Where(candidate => candidate.Good == ShippedGoods.Wood && !_match.FogOfWar!.IsDepositVisibleTo(SideId.Cyan, candidate))
            .MaxBy(candidate => candidate.GlobalPosition.DistanceTo(home))!;
        Vector3 lookout = deposit.GlobalPosition.MoveToward(Vector3.Zero, 5f);
        LanTestHelper.WarpUnit(scout, lookout);
        _match.RunTicks(1);
        _match.Simulation!.ExtractFromDeposit(deposit.Id, deposit.MaxYield);
        _match.RunTicks(1);
        AssertThat(deposit.IsRenderedForPlayer).IsFalse();
        string emptied = await HintOver(deposit);
        AssertThat(emptied).IsNotEmpty();

        LanTestHelper.WarpUnit(scout, home);
        _match.RunTicks(12 * TickRate.TicksPerSecond);
        AssertThat(deposit.RemainingYield).IsGreater(0);
        AssertThat(deposit.IsRenderedForPlayer).IsFalse();
        AssertThat(await HintOver(deposit)).StartsWith(emptied); // As last seen, and nothing of what is there now.

        LanTestHelper.WarpUnit(scout, lookout);
        _match.RunTicks(1);
        AssertThat(deposit.IsRenderedForPlayer).IsTrue();
        AssertThat(await HintOver(deposit)).Contains($"{deposit.RemainingYield}/{deposit.MaxYield}");
    }

    private async Task<string> HintOver(Deposit deposit)
    {
        await _host!.ToSignal(_host.GetTree(), SceneTree.SignalName.PhysicsFrame);
        await _host.ToSignal(_host.GetTree(), SceneTree.SignalName.PhysicsFrame);
        Camera3D camera = _host.GetViewport().GetCamera3D();
        camera.LookAtFromPosition(deposit.GlobalPosition + new Vector3(0f, 20f, 1f), deposit.GlobalPosition);
        return _nav.Arena!.PlayerInput.DepositHintAt(camera.UnprojectPosition(deposit.GlobalPosition));
    }
}

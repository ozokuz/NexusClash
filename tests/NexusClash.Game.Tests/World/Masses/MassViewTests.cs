using System.Linq;
using System.Threading.Tasks;
using GdUnit4;
using Godot;
using NexusClash.App;
using NexusClash.Entities.Deposits;
using NexusClash.Entities.Units;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Tests.Shared;
using NexusClash.World;
using NexusClash.World.Masses;
using static GdUnit4.Assertions;

namespace NexusClash.Tests.World.Masses;

[TestSuite]
[RequireGodotRuntime]
public sealed class MassViewTests
{
    private Node3D? _host;

    [AfterTest]
    public void TearDown() => UiTestHelper.CleanupUiSingletonsAndHost(_host!);

    /// <summary>Rock broken out of sight stands and is picked as before until somebody looks, and then only the squares beside it are built again.</summary>
    [TestCase]
    public async Task RockBrokenOutOfSightStandsUntilItsPlaceIsSeen()
    {
        SceneRoutes.UseMatchSettings(MatchSettings.Default with { Environment = new DefinitionId("mineral_planet"), MapSeed = 4242 });
        NavSceneRoot nav = UiTestHelper.CreateMatchScene(out _host);
        MatchController match = nav.MatchController;
        match.SetBotEnabled(false);
        match.RunTicks(1);
        var mass = (MassView)_host!.FindChild("Mass", owned: false);
        mass.BuildAll();
        Unit scout = match.GetUnits(SideId.Cyan)[0];
        Vector3 home = scout.GlobalPosition;
        Deposit[] pieces = [.. match.Deposits.Where(deposit => deposit.IsPartOfFill)];
        (Deposit piece, Vector3 lookout) = pieces
            .Where(one => !match.FogOfWar!.IsDepositVisibleTo(SideId.Cyan, one) && !pieces.Any(other => other != one && IsOver(other, one.GlobalPosition)))
            .SelectMany(one => new[] { Vector3.Left, Vector3.Right, Vector3.Forward, Vector3.Back }, (one, side) => (Piece: one, Beside: one.GlobalPosition + (side * 3f)))
            .Where(spot => match.IsAreaInsideMap(spot.Beside, 1f, 1f) && !match.Deposits.Any(other => IsOver(other, spot.Beside)))
            .MaxBy(spot => spot.Beside.DistanceTo(home));
        LanTestHelper.WarpUnit(scout, lookout);
        match.RunTicks(1);
        LanTestHelper.WarpUnit(scout, home);
        match.RunTicks(1);
        mass.BuildAll();
        string whole = await HintOver();
        AssertThat(whole).IsNotEmpty();
        int built = mass.Builds;

        match.Simulation!.ExtractFromDeposit(piece.Id, piece.MaxYield);
        match.RunTicks(1);
        mass.BuildAll();
        AssertThat(mass.Standing.Contains(piece)).IsTrue();
        AssertThat(mass.Builds).IsEqual(built);
        AssertThat(await HintOver()).IsEqual(whole);

        LanTestHelper.WarpUnit(scout, lookout);
        match.RunTicks(1);
        mass.BuildAll();
        AssertThat(mass.Standing.Contains(piece)).IsFalse();
        AssertThat(mass.Builds - built).IsBetween(1, 4);
        AssertThat(await HintOver()).IsNotEqual(whole);

        async Task<string> HintOver()
        {
            await _host!.ToSignal(_host.GetTree(), SceneTree.SignalName.PhysicsFrame);
            await _host.ToSignal(_host.GetTree(), SceneTree.SignalName.PhysicsFrame);
            Camera3D camera = _host.GetViewport().GetCamera3D();
            nav.Arena!.CameraController.SetProcess(false);
            camera.LookAtFromPosition(piece.GlobalPosition + new Vector3(0f, 20f, 0.1f), piece.GlobalPosition);
            return nav.Arena.PlayerInput.DepositHintAt(camera.UnprojectPosition(piece.GlobalPosition));
        }
    }

    /// <summary>Rock that runs on beyond the edge of the Map is no piece to pick, and stays when the piece it belongs to is taken out.</summary>
    [TestCase]
    public void RockBeyondTheEdgeCannotBePickedAndStays()
    {
        SceneRoutes.UseMatchSettings(MatchSettings.Default with { Environment = new DefinitionId("mineral_planet"), MapSeed = 4242 });
        NavSceneRoot nav = UiTestHelper.CreateMatchScene(out _host);
        MatchController match = nav.MatchController;
        match.SetBotEnabled(false);
        nav.FogOfWar.ToggleFullMapReveal();
        match.RunTicks(1);
        var mass = (MassView)_host!.FindChild("Mass", owned: false);
        float edge = -match.MapSize.Y * 0.5f;
        Deposit piece = match.Deposits.First(deposit => deposit.IsPartOfFill && deposit.GlobalPosition.Z < edge + 2f && Mathf.Abs(deposit.GlobalPosition.X) < (match.MapSize.X * 0.5f) - 6f);
        Vector3 beyond = piece.GlobalPosition with { Z = edge - 0.5f };
        AssertThat(mass.RunsOnOver(new Vector2(beyond.X, beyond.Z))).IsTrue();
        AssertThat(mass.FirstOn(piece.GlobalPosition + (Vector3.Up * 20f), Vector3.Down, 20f).HasValue).IsTrue();
        AssertThat(IsRockAt(beyond)).IsTrue();
        AssertThat(mass.FirstOn(beyond + (Vector3.Up * 20f), Vector3.Down, 20f).HasValue).IsFalse();

        match.Simulation!.ExtractFromDeposit(piece.Id, piece.MaxYield);
        match.RunTicks(1);
        AssertThat(mass.Standing.Contains(piece)).IsFalse();
        AssertThat(IsRockAt(beyond)).IsTrue();

        bool IsRockAt(Vector3 at) => mass.IsBetween(at + (Vector3.Up * 20f), at + (Vector3.Up * 0.1f));
    }

    private static bool IsOver(Deposit piece, Vector3 at)
    {
        Vector3 away = (piece.GlobalPosition - at).Abs();
        return away.X < 2f && away.Z < 2f;
    }
}

using System.Linq;
using System.Threading.Tasks;
using GdUnit4;
using Godot;
using NexusClash.Entities.Deposits;
using NexusClash.Entities.Units;
using NexusClash.Match;
using NexusClash.Player;
using NexusClash.Simulation;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Views;
using NexusClash.Tests.Shared;
using NexusClash.Tools;
using static GdUnit4.Assertions;

namespace NexusClash.Tests.Player;

[TestSuite]
[RequireGodotRuntime]
public sealed class PlayerWorldPickingTests
{
    private Node3D? _host;

    [AfterTest]
    public void TearDown() => UiTestHelper.CleanupUiSingletonsAndHost(_host!);

    [TestCase]
    public async Task TheCrownOfATreeIsFoundAtItsFootButHidesNoUnitFromAClickAndGoesWhenTheTreeIsYoung()
    {
        NavSceneRoot nav = UiTestHelper.CreateMatchScene(out _host);
        MatchController match = nav.Arena!.MatchController;
        HumanPlayerInput input = nav.Arena.PlayerInput;
        match.SetBotEnabled(false);
        match.RunTicks(1);
        DepositView seen = match.LastView!.Deposits.First(deposit => deposit.Good == ShippedGoods.Wood && deposit.IsVisible);
        AssertThat(match.TryGetDeposit(seen.Id, out Deposit? found)).IsTrue();
        Deposit tree = found!;
        Vector3 foot = tree.GlobalPosition;
        Camera3D camera = _host!.GetViewport().GetCamera3D();
        camera.LookAtFromPosition(foot + new Vector3(0f, 20f, 14f), foot);
        Vector2 onCrown = camera.UnprojectPosition(foot + (Vector3.Up * tree.DrawnHeight * 0.7f));
        AssertThat(PlayerWorldPicking.TryIntersectGround(camera, onCrown, match.Map!.Terrain, out Vector3 behind)).IsTrue();
        Unit worker = match.SpawnUnit(SideId.Cyan, UnitIds.Worker, behind);
        await Frames();

        AssertThat(input.DepositHintAt(onCrown)).IsNotEmpty();
        AssertThat(PlayerWorldPicking.TryRaycastWorld(camera, onCrown, out _, out Vector3 point)).IsTrue();
        AssertThat(point.Y).IsEqualApprox(foot.Y, 0.01f);
        AssertThat(point.DistanceTo(foot)).IsLess(tree.FootprintSize.Length());
        input.PerformClickSelection(onCrown, addHeld: false);
        AssertThat(input.Selection.SelectedUnits.Contains(worker)).IsTrue();

        tree.ShowView(seen with { Yield = 1, Youth = DepositYouth.Regrown });
        await Frames();
        AssertThat(input.DepositHintAt(onCrown)).IsEmpty();
        AssertThat(input.DepositHintAt(camera.UnprojectPosition(foot + (Vector3.Up * 0.3f)))).IsNotEmpty();
    }

    private async Task Frames()
    {
        for (int i = 0; i < 2; i++)
        {
            await _host!.ToSignal(_host.GetTree(), SceneTree.SignalName.PhysicsFrame);
        }
    }
}

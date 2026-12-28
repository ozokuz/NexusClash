using System.Collections.Generic;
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
using NexusClash.Simulation.Orders;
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
    public async Task ATreeIsFoundByItsCrownButAUnitOrBuildingBehindItWinsTheClickUnlessThePlayerCannotSeeIt()
    {
        using OpenCountry country = new();
        NavSceneRoot nav = UiTestHelper.CreateMatchScene(out _host);
        MatchController match = nav.Arena!.MatchController;
        HumanPlayerInput input = nav.Arena.PlayerInput;
        match.SetBotEnabled(false);
        match.RunTicks(1);
        DepositView seen = match.LastView!.Deposits.First(deposit => deposit.Good == ShippedGoods.Wood && deposit.IsVisible);
        AssertThat(match.TryGetDeposit(seen.Id, out Deposit? found)).IsTrue();
        Deposit tree = found!;
        Vector3 foot = tree.GlobalPosition;
        Camera3D camera = LookDownOn(foot, match);
        Vector2 onCrown = camera.UnprojectPosition(foot + (Vector3.Up * tree.DrawnHeight * 0.7f));
        await Frames();

        // Nothing but the tree there: a place at its foot, not the one up in its crown.
        AssertThat(input.DepositHintAt(onCrown)).IsNotEmpty();
        AssertThat(PlayerWorldPicking.TryRaycastWorld(camera, onCrown, out _, out Deposit? hit, out Vector3 point)).IsTrue();
        AssertThat(hit).IsSame(tree);
        AssertThat(point.Y).IsEqualApprox(foot.Y, 0.01f);
        AssertThat(point.DistanceTo(foot)).IsLess(tree.FootprintSize.Length());

        // An enemy behind it takes a right-click, until the player doesn't see it: then the tree is all there is.
        Unit own = match.SpawnUnit(SideId.Cyan, UnitIds.CombatRobot, foot + new Vector3(4f, 0f, 4f));
        AssertThat(PlayerWorldPicking.TryIntersectGround(camera, onCrown, match.Map!.Terrain, out Vector3 behind)).IsTrue();
        Unit enemy = match.SpawnUnit(SideId.Orange, UnitIds.CombatRobot, behind);
        enemy.SetVisibleToPlayer(true);
        await Frames();
        AssertThat(input.DepositHintAt(onCrown)).IsEmpty();
        input.Selection.SelectSingleUnit(own);
        List<MatchOrderKind> orders = [];
        input.OrderPinged += (kind, _) => orders.Add(kind);
        input.HandleRightMouseClick(onCrown, addHeld: false);
        AssertThat(orders.Single()).IsEqual(MatchOrderKind.Attack);
        enemy.SetVisibleToPlayer(false);
        AssertThat(input.DepositHintAt(onCrown)).IsNotEmpty();
        input.HandleRightMouseClick(onCrown, addHeld: false);
        AssertThat(orders[^1]).IsEqual(MatchOrderKind.Move);
    }

    [TestCase]
    public async Task AUnitBehindATreeIsSelectedByAClickOnItsCrown()
    {
        NavSceneRoot nav = UiTestHelper.CreateMatchScene(out _host);
        MatchController match = nav.Arena!.MatchController;
        HumanPlayerInput input = nav.Arena.PlayerInput;
        match.SetBotEnabled(false);
        match.RunTicks(1);
        DepositView seen = match.LastView!.Deposits.First(deposit => deposit.Good == ShippedGoods.Wood && deposit.IsVisible);
        AssertThat(match.TryGetDeposit(seen.Id, out Deposit? tree)).IsTrue();
        Vector3 foot = tree!.GlobalPosition;
        Unit hidden = match.SpawnUnit(SideId.Cyan, UnitIds.CombatRobot, foot + new Vector3(0f, 0f, -2f));
        Camera3D camera = LookDownOn(foot, match);
        await Frames();

        Vector2 onUnit = camera.UnprojectPosition(hidden.DrawnMiddle);
        AssertThat(match.DepositsContainer!.IsBehind(hidden.DrawnMiddle, camera.GlobalPosition)).IsTrue();
        input.PerformClickSelection(onUnit, addHeld: false);
        AssertThat(input.Selection.SelectedUnits.Single() == hidden).IsTrue();
    }

    [TestCase]
    public async Task ATreeThatIsYoungHasNoCrownToClick()
    {
        NavSceneRoot nav = UiTestHelper.CreateMatchScene(out _host);
        MatchController match = nav.Arena!.MatchController;
        match.SetBotEnabled(false);
        match.RunTicks(1);
        DepositView seen = match.LastView!.Deposits.First(deposit => deposit.Good == ShippedGoods.Wood && deposit.IsVisible);
        AssertThat(match.TryGetDeposit(seen.Id, out Deposit? tree)).IsTrue();
        Vector3 foot = tree!.GlobalPosition;
        Camera3D camera = LookDownOn(foot, match);
        Vector2 onCrown = camera.UnprojectPosition(foot + (Vector3.Up * tree.DrawnHeight * 0.7f));

        tree.ShowView(seen with { Yield = 1, Youth = DepositYouth.Regrown });
        await Frames();

        AssertThat(nav.Arena.PlayerInput.DepositHintAt(onCrown)).IsEmpty();
        AssertThat(nav.Arena.PlayerInput.DepositHintAt(camera.UnprojectPosition(foot + (Vector3.Up * 0.3f)))).IsNotEmpty();
    }

    /// <summary>The camera, held over <paramref name="foot"/> while <paramref name="match"/> stands still: by itself it goes back to its own place with every frame drawn.</summary>
    private Camera3D LookDownOn(Vector3 foot, MatchController match)
    {
        match.SetProcess(false);
        match.SetPhysicsProcess(false);
        Camera3D camera = _host!.GetViewport().GetCamera3D();
        camera.SetProcess(false);
        camera.LookAtFromPosition(foot + new Vector3(0f, 20f, 14f), foot);
        return camera;
    }

    private async Task Frames()
    {
        for (int i = 0; i < 2; i++)
        {
            await _host!.ToSignal(_host.GetTree(), SceneTree.SignalName.PhysicsFrame);
        }
    }
}

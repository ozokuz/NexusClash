using System.Linq;
using System.Threading.Tasks;
using GdUnit4;
using Godot;
using NexusClash.Tools;
using NexusClash.Entities.Deposits;
using NexusClash.Entities.Units;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Views;
using NexusClash.Tests.Shared;
using NexusClash.World;
using NexusClash.World.Silhouettes;
using static GdUnit4.Assertions;

namespace NexusClash.Tests.World;

[TestSuite]
[RequireGodotRuntime]
public sealed class SilhouettesTests
{
    private Node3D? _host;

    [AfterTest]
    public void TearDown() => UiTestHelper.CleanupUiSingletonsAndHost(_host!);

    [TestCase]
    public async Task OnlyAUnitThatThePlayerSeesShinesThroughTheTreeInFrontOfIt()
    {
        using OpenCountry country = new();
        NavSceneRoot nav = UiTestHelper.CreateMatchScene(out _host);
        MatchController match = nav.MatchController;
        match.SetBotEnabled(false);
        match.RunTicks(1);
        DepositView seen = match.LastView!.Deposits.First(deposit => deposit.Good == ShippedGoods.Wood && deposit.IsVisible);
        AssertThat(match.TryGetDeposit(seen.Id, out Deposit? tree)).IsTrue();
        Unit behind = match.SpawnUnit(SideId.Orange, UnitIds.CombatRobot, tree!.GlobalPosition + new Vector3(0f, 0f, -2f));
        Unit beside = match.SpawnUnit(SideId.Orange, UnitIds.CombatRobot, tree.GlobalPosition + new Vector3(0f, 0f, 4f));
        nav.FogOfWar.ToggleFullMapReveal();
        nav.FogOfWar.Redraw();
        // The match stands still, so that nobody walks, dies or is seen anew while the frames go by.
        match.SetProcess(false);
        match.SetPhysicsProcess(false);
        nav.FogOfWar.SetProcess(false);
        nav.FogOfWar.SetPhysicsProcess(false);
        Camera3D camera = _host!.GetViewport().GetCamera3D();
        camera.SetProcess(false);
        camera.LookAtFromPosition(behind.GlobalPosition + new Vector3(0f, 20f, 14f), behind.GlobalPosition);
        Silhouettes silhouettes = match.GetNode<Silhouettes>("%Silhouettes");

        await Frames();
        AssertThat(silhouettes.Shown.Contains(behind)).IsTrue();
        AssertThat(silhouettes.Shown.Contains(beside)).IsFalse();

        behind.SetVisibleToPlayer(false);
        await Frames();
        AssertThat(silhouettes.Shown.Contains(behind)).IsFalse();
        AssertThat(behind.BodyParts.SelectMany(part => part.FindChildren("*", nameof(MeshInstance3D), owned: false)).Cast<MeshInstance3D>().All(mesh => mesh.MaterialOverlay == null)).IsTrue();
    }

    private async Task Frames()
    {
        for (int i = 0; i < 12; i++)
        {
            await _host!.ToSignal(_host.GetTree(), SceneTree.SignalName.ProcessFrame);
        }
    }
}

using System.Linq;
using GdUnit4;
using Godot;
using NexusClash.App;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.MapGeneration;
using NexusClash.Tests.Shared;
using NexusClash.World;
using static GdUnit4.Assertions;

namespace NexusClash.Tests.World;

[TestSuite]
[RequireGodotRuntime]
public sealed class RockRemovalTests
{
    private Node3D? _host;

    [AfterTest]
    public void TearDown() => UiTestHelper.CleanupUiSingletonsAndHost(_host!);

    [TestCase]
    public void ARockThatIsBlownUpLeavesTheMapAndItsPlaceIsOpenGround()
    {
        MatchSettings settings = PresetLibrary.BuiltIn.ApplyMode(MatchSettings.Default with { MapSeed = 4242 }, new DefinitionId("long_combined"));
        SceneRoutes.UseMatchSettings(settings with { Map = settings.Fit(settings.Map) with { ObstacleDensity = 70 } });
        NavSceneRoot nav = UiTestHelper.CreateMatchScene(out _host);
        MatchController match = nav.MatchController;
        match.SetBotEnabled(false);
        match.RunTicks(1);
        GeneratedMap whole = match.Map!;
        int number = Enumerable.Range(0, whole.Obstacles.Count).First(i => System.Math.Max(whole.Obstacles[i].Size.X, whole.Obstacles[i].Size.Z) <= 4f);
        GeneratedObstacle rock = whole.Obstacles[number];
        Vector3 middle = rock.GroundCenter.ToGodot();
        Node3D node = ((Node3D)_host!).FindChild(RockRemoval.NameOf(number), owned: false) as Node3D ?? throw new System.InvalidOperationException("The rock has no node.");
        AssertThat(match.IsAreaInsideMap(middle, 0.4f, 0.4f)).IsFalse();

        MatchStaging.AddFinished(match, SideId.Cyan, new DefinitionId("powder_charge"), middle + new Vector3((rock.Size.X * 0.5f) + 0.5f, 0f, 0f));
        match.RunTicks(2);

        AssertThat(node.Visible).IsFalse();
        AssertThat(node.GetNode<CollisionShape3D>("HitBody/Shape").Disabled).IsTrue();
        AssertThat(match.IsAreaInsideMap(middle, 0.4f, 0.4f)).IsTrue();
        AssertThat(nav.Hud!.NewsNotice.Button.Text).Contains("the rock is gone");
    }
}

using System.Collections.Generic;
using System.Linq;
using GdUnit4;
using Godot;
using NexusClash.Match;
using NexusClash.Tests.Shared;
using NexusClash.World.Environments;
using NexusClash.World.Land;
using static GdUnit4.Assertions;

namespace NexusClash.Tests.World.Land;

[TestSuite]
[RequireGodotRuntime]
public sealed class LandGroupsTests
{
    private Node3D? _host;

    [AfterTest]
    public void TearDown() => UiTestHelper.CleanupUiSingletonsAndHost(_host!);

    [TestCase]
    public void GroupsLeaveOpenGroundBetweenThemAndOnesOfAGoodLieRoundItsClusters()
    {
        using OpenCountry country = new();
        MatchController match = LandMatch.Start(out _host);
        LandLook look = match.Config.PlayedEnvironment.Look!.Land!;
        List<LandGroup> groups = LandGroups.Place(match.Map!, look);

        LandGroup[] free = [.. groups.Where(group => group.Definition.AroundGoods.Length == 0)];
        AssertThat(free).IsNotEmpty();
        foreach (LandGroup group in free)
        {
            AssertThat(groups.TakeWhile(other => other != group).Any(other => other.Middle.DistanceTo(group.Middle) < other.Radius + group.Radius + group.Definition.Apart)).IsFalse();
        }

        Vector2[] trees = [.. match.Map!.Clusters.Where(cluster => cluster.Good.Value == "wood").SelectMany(cluster => cluster.Deposits).Select(LandMatch.Flat)];
        AssertThat(trees).IsNotEmpty();
        AssertThat(trees.All(tree => groups.Any(group => group.Definition.AroundGoods.Contains("wood") && group.Middle.DistanceTo(tree) < group.Radius))).IsTrue();
    }
}

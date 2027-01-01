using System.Linq;
using GdUnit4;
using Godot;
using NexusClash.App;
using NexusClash.Entities.Buildings;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Views;
using NexusClash.Systems.Construction;
using NexusClash.Tests.Shared;
using NexusClash.Tests.World.Land;
using NexusClash.World.Environments;
using static GdUnit4.Assertions;

namespace NexusClash.Tests.Entities.Buildings;

/// <summary>What the data of a world says of its buildings and places: snow on the roofs, ice round one that froze shut, and what the rings round Glades are made of.</summary>
[TestSuite]
[RequireGodotRuntime]
public sealed class RoofSnowTests
{
    private Node3D? _host;

    [AfterTest]
    public void TearDown() => UiTestHelper.CleanupUiSingletonsAndHost(_host!);

    [TestCase]
    public void SnowLeavesTheSideItsLampsAndStationsBareAndIceShowsOnAll()
    {
        MatchController match = LandMatch.Start(out _host, world: "long_frost", faction: "elarans");
        Building hearth = Add(match, "hearth", new Vector3(0f, 0f, 0f));
        Building station = Add(match, "stone_station", new Vector3(12f, 0f, 0f));
        string[] covered = [.. hearth.Snow!.Covered.Select(part => part.Name.ToString())];
        AssertThat(covered.Contains("Body")).IsTrue();
        AssertThat(covered.Contains("SideColor") || covered.Contains("Lamp")).IsFalse();
        AssertThat(station.Snow!.Covered.Count).IsEqual(0);

        foreach (Building building in new[] { hearth, station })
        {
            building.Snow!.Show(BuildingConditionFlags.Cold | BuildingConditionFlags.Frozen, building.FootprintSize);
            AssertThat(building.Snow.IsFrozen && building.Snow.Covered.Count > 0).IsTrue();
            building.Snow.Show(BuildingConditionFlags.None, building.FootprintSize);
            AssertThat(building.Snow.IsFrozen).IsFalse();
        }
    }

    /// <summary>The looks go by the ids of Covers: one that no Cover has would leave the usual ring standing in the snow.</summary>
    [TestCase("long_frost", true)]
    [TestCase("forest_world", false)]
    public void AWorldWithItsOwnRingsHasThemForCoversThereAre(string world, bool hasOwn)
    {
        MatchController match = LandMatch.Start(out _host, world: world);
        EnvironmentLook look = match.Config.PlayedEnvironment.Look!;
        AssertThat(look.GladeCovers.Count > 0).IsEqual(hasOwn);
        foreach (string id in look.GladeCovers.Keys.Concat(look.GladeGates.Keys))
        {
            AssertThat(match.Config.FindGladeCover(new DefinitionId(id))).IsNotNull();
        }

        AssertThat(match.PlayerHq!.Snow != null).IsEqual(hasOwn);
    }

    private static Building Add(MatchController match, string type, Vector3 at)
    {
        EntityId id = MatchStaging.AddFinished(match, SideId.Cyan, new DefinitionId(type), at);
        match.RunTicks(1);
        AssertThat(match.TryGetBuilding(id, out Building? building)).IsTrue();
        return building!;
    }
}

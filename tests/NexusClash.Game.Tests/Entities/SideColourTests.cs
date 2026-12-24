using System.Collections.Generic;
using GdUnit4;
using Godot;
using NexusClash.Data;
using NexusClash.Entities.Buildings;
using NexusClash.Entities.Robots;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Tools;
using NexusClash.World;
using static GdUnit4.Assertions;

namespace NexusClash.Tests.Entities;

/// <summary>
/// Each Seat has its fixed colour on its Robots and Buildings: Seat 1 Cyan, Seat 2 Orange,
/// Seat 3 Lime and Seat 4 Magenta, all four distinct.
/// </summary>
[TestSuite]
[RequireGodotRuntime]
public sealed class SideColourTests
{
    private static readonly SideId[] _seats = [SideId.Cyan, SideId.Orange, SideId.Lime, SideId.Magenta];

    [TestCase]
    public void RobotsAndBuildingsWearTheirSeatsColour()
    {
        Node3D root = new() { Name = "SideColourRoot" };
        try
        {
            var config = MatchConfig.LoadDefault();
            HashSet<Color> colours = new();
            for (int i = 0; i < _seats.Length; i++)
            {
                SideId side = _seats[i];
                Robot robot = ArenaBuilder.CreateRobotNode(side, RobotType.Worker, new Vector3(i * 4f, 0f, 0f), 0f, config, root);
                Building hq = ArenaBuilder.CreateBuildingNode($"{side}HQ", new Vector3(i * 10f, 0f, 20f), side, BuildingIds.Hq, config, root);
                var robotMaterial = robot.GetNodeOrNull<MeshInstance3D>("Visuals/Chassis")?.MaterialOverride as StandardMaterial3D;
                var hqMaterial = hq.OperationalVisuals!.GetNodeOrNull<MeshInstance3D>("Body")?.MaterialOverride as StandardMaterial3D;

                AssertThat(robotMaterial).IsNotNull();
                AssertThat(hqMaterial).IsNotNull();
                AssertThat(robotMaterial!.AlbedoColor.IsEqualApprox(ArenaBuilder.SideColour(side))).IsTrue();
                AssertThat(hqMaterial!.AlbedoColor.IsEqualApprox(ArenaBuilder.SideColour(side))).IsTrue();
                colours.Add(ArenaBuilder.SideColour(side));
            }

            AssertThat(colours.Count).IsEqual(4);
            AssertThat(ArenaBuilder.SideColour(SideId.Cyan).ToHtml(false)).IsEqual("23a7c1");
            AssertThat(ArenaBuilder.SideColour(SideId.Orange).ToHtml(false)).IsEqual("ea7034");
        }
        finally
        {
            root.Free();
        }
    }
}

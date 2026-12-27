using System.Collections.Generic;
using GdUnit4;
using Godot;
using NexusClash.Data;
using NexusClash.Entities.Buildings;
using NexusClash.Entities.Units;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Tools;
using NexusClash.World;
using static GdUnit4.Assertions;

namespace NexusClash.Tests.Entities;

/// <summary>
/// Each Seat has its fixed colour on its Units and Buildings: Seat 1 Cyan, Seat 2 Orange,
/// Seat 3 Lime and Seat 4 Magenta, all four distinct.
/// </summary>
[TestSuite]
[RequireGodotRuntime]
public sealed class SideColourTests
{
    private static readonly SideId[] _seats = [SideId.Cyan, SideId.Orange, SideId.Lime, SideId.Magenta];

    [TestCase]
    public void UnitsAndBuildingsWearTheirSeatsColour()
    {
        Node3D root = new() { Name = "SideColourRoot" };
        try
        {
            var config = MatchConfig.LoadDefault();
            HashSet<Color> colours = new();
            for (int i = 0; i < _seats.Length; i++)
            {
                SideId side = _seats[i];
                Unit unit = ArenaBuilder.CreateUnitNode(side, UnitIds.Worker, new Vector3(i * 4f, 0f, 0f), 0f, config, root);
                Building hq = ArenaBuilder.CreateBuildingNode($"{side}HQ", new Vector3(i * 10f, 0f, 20f), side, BuildingIds.Hq, config, root);
                var unitMaterial = unit.GetNodeOrNull<MeshInstance3D>("Visuals/Model/SideColor")?.MaterialOverride as StandardMaterial3D;
                var hqMaterial = hq.OperationalVisuals!.GetNodeOrNull<MeshInstance3D>("Model/SideColor")?.MaterialOverride as StandardMaterial3D;

                AssertThat(unitMaterial).IsNotNull();
                AssertThat(hqMaterial).IsNotNull();
                AssertThat(unitMaterial!.AlbedoColor.IsEqualApprox(ArenaBuilder.SideColour(side))).IsTrue();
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

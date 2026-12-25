using System.Collections.Generic;
using System.Linq;
using GdUnit4;
using Godot;
using NexusClash.Entities.Buildings;
using NexusClash.Entities.Piles;
using NexusClash.Entities.Units;
using NexusClash.Match;
using NexusClash.Simulation;
using static GdUnit4.Assertions;

namespace NexusClash.Tests.Entities;

/// <summary>
/// The scenes of Units and buildings that show a model exported from Blender (tools/export_models.py). A scene
/// is covered by being in the game, whether or not a Faction uses it yet.
/// </summary>
[TestSuite]
[RequireGodotRuntime]
public sealed class ModelSceneTests
{
    private const string SideColour = "SideColor";

    [TestCase]
    public void EveryPartInASidesColourTakesIt()
    {
        List<string> problems = [];
        List<string> scenes = [.. ModelScenes()];
        AssertThat(scenes.Count).IsGreater(20);
        foreach (string path in scenes)
        {
            Node root = GD.Load<PackedScene>(path).Instantiate();
            foreach (SideLookDefinition look in Seats().Select(SidePaletteResource.Default.Of))
            {
                Material? expected = null;
                if (root is Unit unit)
                {
                    expected = look.UnitMaterial;
                    unit.ApplySideMaterial(expected);
                }
                else if (root is Building building)
                {
                    expected = look.BuildingMaterial;
                    building.ApplySideMaterials(Seats().First(side => SidePaletteResource.Default.Of(side) == look));
                }

                problems.AddRange(Meshes(root)
                    .Where(mesh => mesh.MaterialOverride != (mesh.Name.ToString().Contains(SideColour) ? expected : null))
                    .Select(mesh => $"{path}: {mesh.Name} has the wrong material for {look.Colour}."));
            }

            root.Free();
        }

        AssertThat(string.Join("\n", problems)).IsEmpty();
    }

    [TestCase]
    public void ATurretsWholeHeadTurns()
    {
        int heads = 0;
        foreach (string path in ModelScenes())
        {
            Node root = GD.Load<PackedScene>(path).Instantiate();
            if (root.FindChild("Head") is Node3D head)
            {
                heads++;
                AssertThat(root is Building { Turret: not null }).IsTrue();
                AssertThat(Meshes(root).Where(mesh => mesh.Name.ToString().StartsWith("Head") && mesh != head && !head.IsAncestorOf(mesh)).Select(mesh => mesh.Name.ToString()))
                    .IsEmpty();
            }

            root.Free();
        }

        AssertThat(heads).IsGreater(1);
    }

    private static IEnumerable<SideId> Seats() => [SideId.Cyan, SideId.Orange, SideId.Lime, SideId.Magenta];

    private static IEnumerable<MeshInstance3D> Meshes(Node root) =>
        new[] { "Visuals/Model", "Visuals/ModelWithSack", "OperationalVisuals/Model", "Heap/Model" }
            .Select(path => root.GetNodeOrNull(path)).OfType<Node>()
            .SelectMany(model => model.FindChildren("*", nameof(MeshInstance3D), recursive: true, owned: false)).Cast<MeshInstance3D>();

    /// <summary>The scenes with a model of their own whose root is a Unit, a building or a Pile.</summary>
    private static IEnumerable<string> ModelScenes() => Scenes("res://Game/Entities").Concat(Scenes("res://Game/Heroes"));

    private static IEnumerable<string> Scenes(string folder)
    {
        foreach (string file in DirAccess.GetFilesAt(folder).Where(file => file.EndsWith(".tscn")))
        {
            string path = $"{folder}/{file}";
            if (ResourceLoader.GetDependencies(path).Any(dependency => dependency.Contains(".glb")))
            {
                Node root = GD.Load<PackedScene>(path).Instantiate();
                bool isEntity = root is Unit or Building or Pile;
                root.Free();
                if (isEntity)
                {
                    yield return path;
                }
            }
        }

        foreach (string scene in DirAccess.GetDirectoriesAt(folder).SelectMany(child => Scenes($"{folder}/{child}")))
        {
            yield return scene;
        }
    }
}

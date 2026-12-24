using Godot;
using NexusClash.Data;
using NexusClash.Entities.Buildings;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Tools;

/// <summary>
/// C# bridge node instantiated by tools/render_build_previews.gd so the GDScript
/// tool scene renders the editor-authored building scenes directly.
/// </summary>
public sealed partial class BuildPreviewBridge : Node
{
    public Godot.Collections.Array<string> GetBuildableNames()
    {
        Godot.Collections.Array<string> names = new();
        foreach (DefinitionId type in BuildingCatalog.Default.Buildable)
        {
            names.Add(type.ToString());
        }
        return names;
    }

    public Node3D? BuildOperationalVisual(Node3D parent, string typeName)
    {
        BuildingDefinition? definition = BuildingCatalog.Default.Find(new DefinitionId(typeName));
        PackedScene? scene = definition?.Scene;
        if (scene == null)
        {
            return null;
        }

        Building building = scene.Instantiate<Building>();
        building.Definition = definition;
        building.Name = $"Preview_{typeName}";
        parent.AddChild(building);
        building.ShowOperationalPreview(SideId.Cyan);
        return building;
    }
}

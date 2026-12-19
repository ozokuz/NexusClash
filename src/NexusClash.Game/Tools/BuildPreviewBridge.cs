using System;
using Godot;
using NexusClash.Data;
using NexusClash.Entities.Buildings;
using NexusClash.Simulation;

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
        foreach (BuildingType type in BuildingCatalog.BuildableTypes)
        {
            names.Add(type.ToString());
        }
        return names;
    }

    public Node3D? BuildOperationalVisual(Node3D parent, string typeName)
    {
        if (!Enum.TryParse(typeName, out BuildingType type))
        {
            return null;
        }

        BuildingDefinition? definition = BuildingCatalog.GetBuildingDefinition(type);
        PackedScene? scene = definition?.Scene ?? BuildingCatalog.GetBuildingScene(type);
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

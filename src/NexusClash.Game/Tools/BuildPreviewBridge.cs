using Godot;
using NexusClash.Data;
using NexusClash.Entities.Buildings;
using NexusClash.Entities.Units;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Tools;

/// <summary>
/// C# bridge node instantiated by tools/render_build_previews.gd so the GDScript
/// tool scene renders the editor-authored building and Hero scenes directly.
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

    /// <summary>The picture each Hero's Unit icon comes from, by Hero id: next to its scene.</summary>
    public Godot.Collections.Dictionary<string, string> GetHeroPortraitPaths()
    {
        Godot.Collections.Dictionary<string, string> paths = new();
        foreach (UnitDefinition unit in UnitCatalog.Default.All)
        {
            if (unit.IsHero && unit.Scene != null)
            {
                paths[unit.Id] = unit.Scene.ResourcePath.GetBaseName() + ".png";
            }
        }

        return paths;
    }

    /// <summary>Puts a Hero's model without its rings and health bar into <paramref name="parent"/>.</summary>
    public Node3D? BuildHeroVisual(Node3D parent, string typeName)
    {
        UnitDefinition? definition = UnitCatalog.Default.Find(new DefinitionId(typeName));
        if (definition?.Scene == null)
        {
            return null;
        }

        Unit unit = definition.Scene.Instantiate<Unit>();
        unit.Definition = definition;
        parent.AddChild(unit);
        unit.ApplySideMaterial(SideId.Cyan);
        return unit;
    }
}

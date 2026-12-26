using System.Linq;
using Godot;
using NexusClash.Data;
using NexusClash.Entities.Buildings;
using NexusClash.Entities.Units;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Roads;
using NexusClash.Systems.Construction;
using NexusClash.World.Roads;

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

    /// <summary>The scenes of buildings that look different in some match, by the name of their picture: HQs at the first Tier, what another world builds of other stuff, and a house that somebody left and nobody builds.</summary>
    public Godot.Collections.Dictionary<string, string> GetVariantPaths()
    {
        Godot.Collections.Dictionary<string, string> paths = new();
        foreach (PackedScene scene in MatchConfig.AvailableModes.Select(mode => mode.Tiers?.Steps.FirstOrDefault()?.Look)
            .Concat(MatchConfig.AvailableFactions.SelectMany(faction => faction.Tiers).Where(tier => MatchConfig.AvailableModes.Any(mode => mode.Tiers?.Steps.FirstOrDefault()?.Id == tier.Tier)).Select(tier => tier.Look))
            .Concat(BuildingCatalog.Default.All.Where(building => building.PreviewIcon != null && !BuildingCatalog.Default.Buildable.Contains(building.DefinitionId)).Select(building => building.Scene))
            .Concat(MatchConfig.AvailableEnvironments.SelectMany(world => world.Look?.BuildingScenes.Values ?? []))
            .OfType<PackedScene>())
        {
            paths[scene.ResourcePath.GetFile().GetBaseName()] = scene.ResourcePath;
        }

        return paths;
    }

    /// <summary>Puts one of <see cref="GetVariantPaths"/> into <paramref name="parent"/>.</summary>
    public Node3D BuildVariantVisual(Node3D parent, string path)
    {
        Node3D model = GD.Load<PackedScene>(path).Instantiate<Node3D>();
        parent.AddChild(model);
        if (model is Building building)
        {
            building.ShowOperationalPreview(SideId.Cyan);
        }
        else if (model is TierLook look)
        {
            foreach (MeshInstance3D mesh in look.SideMeshes)
            {
                mesh.MaterialOverride = SidePaletteResource.Default.Of(SideId.Cyan).BuildingMaterial;
            }
        }

        return model;
    }

    /// <summary>The road tools of the build bar, by id.</summary>
    public Godot.Collections.Array<string> GetRoadToolNames() => [.. RoadTools.All.Select(tool => tool.ToString())];

    /// <summary>Puts a short piece of the road that tool <paramref name="toolName"/> lays into <paramref name="parent"/>, or one marked to be torn up.</summary>
    public Node3D BuildRoadVisual(Node3D parent, string toolName)
    {
        if (RoadTools.IsForCarts(new DefinitionId(toolName)))
        {
            return BuildCartToolVisual(parent, isSign: RoadTools.Sign.ToString() == toolName);
        }

        RoadViews views = ResourceLoader.Load<PackedScene>("res://Game/World/Roads/road_views.tscn").Instantiate<RoadViews>();
        parent.AddChild(views);
        RoadKind kind = RoadTools.KindOf(new DefinitionId(toolName));
        bool isTornUp = kind == RoadKind.None;
        BuildGrid grid = new(3, 1, System.Numerics.Vector2.Zero);
        RoadCells cells = new(grid, null);
        byte[] codes = [.. Enumerable.Repeat(RoadCell.Of(isTornUp ? RoadKind.Paved : kind).Code, 3)];
        views.Laid.Draw(codes, isTornUp ? [0] : [0, 1, 2], cells, grid, null);
        views.TornUp.Draw(codes, isTornUp ? [1, 2] : [], cells, grid, null);
        return views;
    }

    /// <summary>Two Carts one after the other on a road, or a sign where two roads cross.</summary>
    private static Node3D BuildCartToolVisual(Node3D parent, bool isSign)
    {
        RoadViews views = ResourceLoader.Load<PackedScene>("res://Game/World/Roads/road_views.tscn").Instantiate<RoadViews>();
        parent.AddChild(views);
        BuildGrid grid = new(3, 3, System.Numerics.Vector2.Zero);
        RoadCells cells = new(grid, null);
        int[] laid = isSign ? [1, 3, 4, 5, 7] : [3, 4, 5];
        byte[] codes = [.. Enumerable.Range(0, 9).Select(cell => laid.Contains(cell) ? RoadCell.Of(RoadKind.Dirt).Code : (byte)0)];
        views.Laid.Draw(codes, laid, cells, grid, null);
        foreach ((string scene, Vector3 at, float yaw) in isSign
            ? new[] { ("res://Game/World/Roads/right_of_way.tscn", new Vector3(0.42f, 0f, 0.42f), 90f) }
            : [("res://Game/Entities/Carts/cart.tscn", new Vector3(-0.8f, 0f, 0.23f), 90f), ("res://Game/Entities/Carts/cart.tscn", new Vector3(0.75f, 0f, 0.23f), 90f)])
        {
            Node3D part = GD.Load<PackedScene>(scene).Instantiate<Node3D>();
            views.AddChild(part);
            System.Numerics.Vector3 middle = grid.CellCenter(1, 1);
            part.Position = new Vector3(middle.X, 0f, middle.Z) + at;
            part.RotationDegrees = new Vector3(0f, yaw, 0f);
        }

        return views;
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

using System.Collections.Generic;
using System.Threading.Tasks;
using Godot;
using NexusClash.Data;
using NexusClash.Entities.Buildings;
using NexusClash.Entities.Deposits;
using NexusClash.Entities.Units;
using NexusClash.Match;
using NexusClash.Player;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.MapGeneration;
using NexusClash.Simulation.Navigation;
using NexusClash.Systems.Construction;
using NexusClash.Systems.FogOfWar;
using NexusClash.World.Border;
using NexusClash.World.Environments;
using NexusClash.World.Land;
using NexusClash.World.MapGeneration;
using NexusClash.World.Masses;

namespace NexusClash.World;

/// <summary>
/// Builds the match world from a <see cref="GeneratedMap"/> in the look of its Environment: light and sky, the Map's ground, both
/// HQs where the generator put them, camera and match systems, then syncs the match's pathfinder
/// with the HQ footprints. Deposits spawn from the Map's Clusters when the match initializes.
/// </summary>
public static class ArenaBuilder
{
    public static readonly Color RoofInk = Color.Color8(18, 30, 43, 255);
    public static readonly Color SelectionTeal = Color.Color8(91, 220, 202, 255);

    /// <summary>The fixed colour of <paramref name="side"/>: Cyan, Orange, Lime or Magenta (side_palette.tres).</summary>
    public static Color SideColour(SideId side) => SidePaletteResource.Default.Of(side).Colour;

    public static ArenaBuildResult BuildArena(
        Node parent,
        MatchConfig? config = null,
        bool initializeMatch = false,
        MatchController? existingMatchController = null,
        FogOfWarSystem? existingFogOfWar = null,
        BuildingPlacementController? existingPlacementController = null,
        HumanPlayerInput? existingPlayerInput = null,
        GeneratedMap? map = null)
    {
        config ??= MatchConfig.LoadDefault();
        map ??= GenerateMap(config);

        EnvironmentLook look = config.PlayedEnvironment.Look
            ?? throw new System.InvalidOperationException($"Environment \"{config.PlayedEnvironment.Id}\" has no Look.");

        Node3D arenaRoot = new() { Name = "Arena" };
        parent.AddChild(arenaRoot);

        // 0. Environment, DirectionalLight3D (soft shadows), and Vignette post-processing
        ArenaEnvironmentResult environment = ArenaEnvironmentBuilder.Build(arenaRoot, look);

        // 1. The Map's ground (the match's pathfinder builds its navmesh from the same terrain)
        LandShape? shape = look.Land == null ? null : new LandShape(map.Terrain, look.Land, LandPlan.SeedOf(map));
        LandMesh? land = shape == null ? null : new LandMesh(map, look.Land!, shape);
        var ground = MapGround.Create(map.Terrain, look.Ground, land);
        arenaRoot.AddChild(ground);

        // 2. Static terrain. Blocked cells are already holes in the terrain's navmesh.
        Node3D terrainRoot = new() { Name = "StaticTerrain" };
        arenaRoot.AddChild(terrainRoot);
        for (int i = 0; i < map.Obstacles.Count; i++)
        {
            GeneratedObstacle obstacle = map.Obstacles[i];
            AddObstacle(terrainRoot, RockRemoval.NameOf(i), obstacle.GroundCenter.ToGodot(), obstacle.Size.ToGodot(), look);
        }

        // 3. HQs where the generator placed them
        Node3D buildingsRoot = new() { Name = "Buildings" };
        arenaRoot.AddChild(buildingsRoot);
        Building playerHq = CreateHq("PlayerHQ", map.PlayerHq.ToGodot(), SideId.Cyan, config, buildingsRoot);
        Building orangeHq = CreateHq("OrangeHQ", map.OrangeHq.ToGodot(), SideId.Orange, config, buildingsRoot);
        List<Building> extraHqs = new();
        for (int i = 0; i < map.ExtraHqs.Count; i++)
        {
            var side = (SideId)(i + 2);
            extraHqs.Add(CreateHq($"{side}HQ", map.ExtraHqs[i].ToGodot(), side, config, buildingsRoot));
        }

        // 4. Runtime Deposits container (filled from the Map's Clusters when the match initializes)
        DepositBatches depositsRoot = new() { Name = "Deposits" };
        arenaRoot.AddChild(depositsRoot);
        MassView? rock = null;
        if (map.Fill is GeneratedFill fill && config.FindFill(fill.Fill)?.MassLook is MassLook mass)
        {
            rock = MassView.Create(map, mass);
            depositsRoot.LeaveFillTo(rock);
        }

        // 5. Runtime Units container
        Node3D unitsRoot = new() { Name = "Units" };
        arenaRoot.AddChild(unitsRoot);

        // 6. Camera (fixed-heading 55° perspective)
        RtsCameraController cameraController = new() { Name = "MainCamera" };
        arenaRoot.AddChild(cameraController);
        cameraController.SetPlayerHq(playerHq);
        cameraController.CenterOn(playerHq.GlobalPosition);

        // 7. MatchSystems (use authored match-scene nodes when provided, or create for standalone tests)
        Node3D? systemsRoot = null;
        Node3D EnsureSystemsRoot()
        {
            if (systemsRoot == null)
            {
                systemsRoot = new Node3D { Name = "MatchSystems" };
                arenaRoot.AddChild(systemsRoot);
            }

            return systemsRoot;
        }

        FogOfWarSystem fogOfWar = existingFogOfWar ?? new FogOfWarSystem { Name = "FogOfWarSystem" };
        if (existingFogOfWar == null)
        {
            EnsureSystemsRoot().AddChild(fogOfWar);
        }

        MatchController matchController = existingMatchController ?? new MatchController { Name = "MatchController" };
        if (existingMatchController == null)
        {
            EnsureSystemsRoot().AddChild(matchController);
        }

        matchController.ConfigureReferences(
            config,
            playerHq,
            orangeHq,
            buildingsRoot,
            depositsRoot,
            unitsRoot,
            map,
            fogOfWar);
        RockRemoval rocks = new() { Name = "RockRemoval" };
        terrainRoot.AddChild(rocks);
        rocks.Follow(matchController);
        if (shape != null)
        {
            Vector2 hqSize = config.Buildings.Find(config.FactionOf(SideId.Cyan).Hq)!.FootprintSize;
            var decoration = LandDecoration.Create(map, look.Land!, shape, look.Ground, hqSize, place => rock?.RunsOnOver(place) == true);
            arenaRoot.AddChild(decoration);
            decoration.Follow(matchController);
            if (look.Land!.SpentReach > 0f)
            {
                SpentEarth spent = new(land!);
                arenaRoot.AddChild(spent);
                spent.Follow(matchController);
            }
        }

        foreach (Building hq in extraHqs)
        {
            matchController.ConfigureHq(hq.Side, hq);
        }

        BuildingPlacementController placementController = existingPlacementController ?? new BuildingPlacementController { Name = "BuildingPlacementController" };
        if (existingPlacementController == null)
        {
            EnsureSystemsRoot().AddChild(placementController);
        }
        placementController.ConfigureReferences(cameraController, matchController);
        if (look.Land != null)
        {
            var border = MapBorder.Create(map.Terrain, look.Land.BorderLine);
            arenaRoot.AddChild(border);
            border.Follow(placementController);
        }

        HumanPlayerInput playerInput = existingPlayerInput ?? new HumanPlayerInput { Name = "HumanPlayerInput" };
        if (existingPlayerInput == null)
        {
            EnsureSystemsRoot().AddChild(playerInput);
        }
        playerInput.ConfigureReferences(cameraController, matchController, placementController);
        cameraController.SetSelection(playerInput.Selection);

        if (initializeMatch)
        {
            matchController.InitializeMatch();
            cameraController.InitializeForMatch(matchController);
        }

        return new ArenaBuildResult
        {
            Config = config,
            Map = map,
            ArenaRoot = arenaRoot,
            Ground = ground,
            StaticTerrainRoot = terrainRoot,
            BuildingsRoot = buildingsRoot,
            DepositsRoot = depositsRoot,
            UnitsRoot = unitsRoot,
            PlayerHq = playerHq,
            OrangeHq = orangeHq,
            MainCamera = cameraController,
            CameraController = cameraController,
            MatchController = matchController,
            FogOfWar = fogOfWar,
            PlacementController = placementController,
            PlayerInput = playerInput,
            Environment = environment
        };
    }

    /// <summary>Optional test hook to cache or intercept Map generation; null in normal runs.</summary>
    internal static System.Func<MapSettings, int, MapGenerationRules, MapGenerationResult>? MapGeneratorOverride { get; set; }

    /// <summary>Generates the Map for <paramref name="config"/>'s Map settings and Map seed.</summary>
    internal static MapGenerationResult TryGenerateMap(MatchConfig config)
    {
        var rules = MapGenerationRules.FromConfig(config);
        return MapGeneratorOverride != null
            ? MapGeneratorOverride(config.MapSettings, config.MapSeed, rules)
            : LastMap.Generate(config.MapSettings, config.MapSeed, rules);
    }

    /// <summary>Generates the Map for <paramref name="config"/> on another thread, so that <see cref="TryGenerateMap"/> has it at once afterwards. Null when it is there already.</summary>
    internal static Task? GenerateMapAhead(MatchConfig config)
    {
        (MapSettings settings, int seed, MapGenerationRules rules) = (config.MapSettings, config.MapSeed, MapGenerationRules.FromConfig(config));
        return MapGeneratorOverride != null || LastMap.Has(settings, seed, rules) ? null : Task.Run(() => LastMap.Generate(settings, seed, rules));
    }

    /// <summary>Generates the Map for <paramref name="config"/>'s Map settings and Map seed; throws when no valid Map exists.</summary>
    public static GeneratedMap GenerateMap(MatchConfig config)
    {
        MapGenerationResult result = TryGenerateMap(config);
        if (!result.Succeeded)
        {
            throw new System.InvalidOperationException($"Map generation failed: {MapFailureText.For(result)}");
        }

        return result.Map;
    }

    /// <summary>A solid box of <paramref name="size"/>, drawn as the scene the look has for that size or else as the box itself.</summary>
    private static void AddObstacle(Node parent, string name, Vector3 position, Vector3 size, EnvironmentLook look)
    {
        Node3D obstacleRoot = new() { Name = name, Position = position };
        parent.AddChild(obstacleRoot);

        StaticBody3D body = new() { Name = "HitBody", Position = new Vector3(0f, size.Y * 0.5f, 0f) };
        CollisionShape3D shape = new() { Name = "Shape", Shape = new BoxShape3D { Size = size } };
        body.AddChild(shape);
        obstacleRoot.AddChild(body);

        if (look.ObstacleScenes.TryGetValue(size, out PackedScene? scene))
        {
            Node visual = scene.Instantiate();
            visual.Name = "Visual";
            obstacleRoot.AddChild(visual);
            return;
        }

        MeshInstance3D mesh = new()
        {
            Name = "Visual",
            Position = new Vector3(0f, size.Y * 0.5f, 0f),
            Mesh = new BoxMesh { Size = size },
            MaterialOverride = look.Obstacles
        };
        obstacleRoot.AddChild(mesh);
    }

    public static Unit CreateUnitNode(
        SideId side,
        DefinitionId type,
        Vector3 worldPosition,
        float yawRadians,
        MatchConfig config,
        Node parent)
    {
        UnitDefinition definition = config.Units.Find(type)
            ?? throw new System.InvalidOperationException($"The match has no Unit {type}.");
        return Unit.SpawnFromDefinition(definition, side, worldPosition, yawRadians, config, parent);
    }

    public static Building CreateBuildingNode(
        string name,
        Vector3 position,
        SideId side,
        DefinitionId type,
        MatchConfig config,
        Node parent,
        bool startUnderConstruction = false)
    {
        BuildingDefinition? definition = config.Buildings.Find(type);
        PackedScene? scene = config.PlayedEnvironment.Look?.BuildingScenes.TryGetValue(type.Value, out PackedScene? own) == true ? own : definition?.Scene;
        if (definition == null || scene == null)
        {
            throw new System.InvalidOperationException($"BuildingDefinition for {type} is missing its Scene.");
        }

        Building building = scene.Instantiate<Building>();
        building.Definition = definition;
        building.Name = name;
        building.Position = position;
        parent.AddChild(building);

        if (startUnderConstruction)
        {
            building.StartConstruction(side, type, definition.FootprintSize, config);
        }
        else
        {
            building.ConfigureBuilding(side, type, definition.FootprintSize, config);
        }

        return building;
    }

    private static Building CreateHq(
        string name,
        Vector3 position,
        SideId side,
        MatchConfig config,
        Node parent)
    {
        return CreateBuildingNode(name, position, side, config.FactionOf(side).Hq, config, parent, startUnderConstruction: false);
    }

    public static StandardMaterial3D CreateSolidMaterial(Color color, bool unshaded = false)
    {
        return new StandardMaterial3D
        {
            AlbedoColor = color,
            ShadingMode = unshaded
                ? BaseMaterial3D.ShadingModeEnum.Unshaded
                : BaseMaterial3D.ShadingModeEnum.PerPixel
        };
    }
}

using System.Collections.Generic;
using Godot;
using NexusClash.Data;
using NexusClash.Entities.Buildings;
using NexusClash.Entities.Robots;
using NexusClash.Match;
using NexusClash.Player;
using NexusClash.Simulation;
using NexusClash.Simulation.MapGeneration;
using NexusClash.Systems.Bot;
using NexusClash.Systems.Construction;
using NexusClash.Systems.FogOfWar;
using NexusClash.World.MapGeneration;

namespace NexusClash.World;

/// <summary>
/// Builds the match world from a <see cref="GeneratedMap"/>: environment, the Map's ground, both
/// HQs where the generator put them, camera and match systems, then syncs the match's pathfinder
/// with the HQ footprints. Deposits spawn from the Map's Clusters when the match initializes.
/// </summary>
public static class ArenaBuilder
{
    public const string NavSourceGroup = "nav_source";

    public static readonly Color BackgroundColor = Color.Color8(32, 45, 54, 255);
    public static readonly Color GroundColor = Color.Color8(113, 127, 105, 255);
    public static readonly Color ObstacleColor = Color.Color8(83, 91, 101, 255);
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
        BotController? existingBotController = null,
        BuildingPlacementController? existingPlacementController = null,
        HumanPlayerInput? existingPlayerInput = null,
        GeneratedMap? map = null)
    {
        config ??= MatchConfig.LoadDefault();
        map ??= GenerateMap(config);

        StandardMaterial3D groundMat = CreateSolidMaterial(GroundColor);
        groundMat.CullMode = BaseMaterial3D.CullModeEnum.Disabled;

        Node3D arenaRoot = new() { Name = "Arena" };
        parent.AddChild(arenaRoot);

        // 0. Environment, DirectionalLight3D (soft shadows), and Vignette post-processing
        ArenaEnvironmentResult environment = ArenaEnvironmentBuilder.Build(arenaRoot);

        // 1. The Map's ground (the match's pathfinder builds its navmesh from the same terrain)
        var ground = MapGround.Create(map.Terrain, groundMat);
        arenaRoot.AddChild(ground);

        // 2. Static terrain. Blocked cells are already holes in the terrain's navmesh.
        Node3D terrainRoot = new() { Name = "StaticTerrain" };
        arenaRoot.AddChild(terrainRoot);
        StandardMaterial3D obstacleMaterial = CreateSolidMaterial(ObstacleColor);
        for (int i = 0; i < map.Obstacles.Count; i++)
        {
            GeneratedObstacle obstacle = map.Obstacles[i];
            AddBoxObstacle(terrainRoot, $"Obstacle{i + 1}", obstacle.GroundCenter.ToGodot(), obstacle.Size.ToGodot(), obstacleMaterial);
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
        Node3D depositsRoot = new() { Name = "Deposits" };
        arenaRoot.AddChild(depositsRoot);

        // 5. Runtime Robots container
        Node3D robotsRoot = new() { Name = "Robots" };
        arenaRoot.AddChild(robotsRoot);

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

        BotController botController = existingBotController ?? new BotController { Name = "BotController" };
        if (existingBotController == null)
        {
            EnsureSystemsRoot().AddChild(botController);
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
            robotsRoot,
            map,
            fogOfWar,
            botController);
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

        HumanPlayerInput playerInput = existingPlayerInput ?? new HumanPlayerInput { Name = "HumanPlayerInput" };
        if (existingPlayerInput == null)
        {
            EnsureSystemsRoot().AddChild(playerInput);
        }
        playerInput.ConfigureReferences(cameraController, matchController, placementController);
        cameraController.SetSelection(playerInput.Selection);

        // 8. Push the HQ footprints into the match's pathfinder
        matchController.SyncNavigation();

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
            RobotsRoot = robotsRoot,
            PlayerHq = playerHq,
            OrangeHq = orangeHq,
            MainCamera = cameraController,
            CameraController = cameraController,
            MatchController = matchController,
            FogOfWar = fogOfWar,
            BotController = botController,
            PlacementController = placementController,
            PlayerInput = playerInput,
            Environment = environment
        };
    }

    /// <summary>Generates the Map for <paramref name="config"/>'s Map settings and Map seed; throws when no valid Map exists.</summary>
    public static GeneratedMap GenerateMap(MatchConfig config)
    {
        MapGenerationResult result = MapGenerator.Generate(config.MapSettings, config.MapSeed, MapGenerationRules.FromConfig(config));
        if (!result.Succeeded)
        {
            throw new System.InvalidOperationException($"Map generation failed: {result.FailureReason}");
        }

        return result.Map;
    }

    /// <summary>
    /// Places a box obstacle (a hit body and a terrain <see cref="NavigationFootprint"/>) at
    /// <paramref name="worldPosition"/> and syncs <paramref name="match"/>'s navigation at once.
    /// </summary>
    public static Node3D AddBoxObstacleAndSync(
        MatchController match,
        Node parent,
        string name,
        Vector3 worldPosition,
        Vector3 size,
        float yRotationDegrees = 0f,
        StandardMaterial3D? material = null)
    {
        Node3D obstacleRoot = AddBoxObstacle(parent, name, new Vector3(worldPosition.X, 0f, worldPosition.Z),
            size, material ?? CreateSolidMaterial(ObstacleColor), yRotationDegrees);
        var footprint = NavigationFootprint.Attach(obstacleRoot, new Vector2(size.X, size.Z), isTerrain: true);
        match.AddTerrainObstacle(footprint.ToObstacle());
        match.SyncNavigation();
        return obstacleRoot;
    }

    private static Node3D AddBoxObstacle(
        Node parent,
        string name,
        Vector3 position,
        Vector3 size,
        StandardMaterial3D material,
        float yRotationDegrees = 0f)
    {
        Node3D obstacleRoot = new()
        {
            Name = name,
            Position = position,
            RotationDegrees = new Vector3(0f, yRotationDegrees, 0f)
        };
        parent.AddChild(obstacleRoot);

        StaticBody3D body = new() { Name = "HitBody", Position = new Vector3(0f, size.Y * 0.5f, 0f) };
        CollisionShape3D shape = new() { Shape = new BoxShape3D { Size = size } };
        body.AddChild(shape);
        obstacleRoot.AddChild(body);

        MeshInstance3D mesh = new()
        {
            Name = "Visual",
            Position = new Vector3(0f, size.Y * 0.5f, 0f),
            Mesh = new BoxMesh { Size = size },
            MaterialOverride = material
        };
        obstacleRoot.AddChild(mesh);

        return obstacleRoot;
    }

    /// <summary>
    /// Removes an obstacle node from the scene tree at once and syncs <paramref name="match"/>'s
    /// navigation, so its footprint is walkable again on the same frame.
    /// </summary>
    public static void RemoveObstacleAndSync(MatchController match, Node obstacleNode)
    {
        if (obstacleNode != null && GodotObject.IsInstanceValid(obstacleNode))
        {
            Node parent = obstacleNode.GetParent();
            parent?.RemoveChild(obstacleNode);
            obstacleNode.QueueFree();
        }

        match.SyncNavigation();
    }

    public static Robot CreateRobotNode(
        SideId side,
        RobotType type,
        Vector3 worldPosition,
        float yawRadians,
        MatchConfig? config,
        Node parent)
    {
        RobotDefinition definition = config?.GetRobotDefinition(type) ?? Robot.GetDefinition(type);
        return Robot.SpawnFromDefinition(definition, side, worldPosition, yawRadians, config, parent);
    }

    public static Building CreateBuildingNode(
        string name,
        Vector3 position,
        SideId side,
        BuildingType type,
        MatchConfig? config,
        Node parent,
        bool startUnderConstruction = false)
    {
        BuildingDefinition? definition = config?.GetBuildingDefinition(type) ?? BuildingCatalog.GetBuildingDefinition(type);
        PackedScene? scene = definition?.Scene ?? BuildingCatalog.GetBuildingScene(type);
        if (scene == null)
        {
            throw new System.InvalidOperationException($"BuildingDefinition for {type} is missing its Scene.");
        }

        Building building = scene.Instantiate<Building>();
        building.Definition = definition;
        building.Name = name;
        building.Position = position;
        parent.AddChild(building);

        Vector2 footprint = definition != null && definition.FootprintSize.LengthSquared() > 0.01f
            ? definition.FootprintSize
            : (config != null ? config.GetBuildingFootprint(type) : BuildingCatalog.GetFootprintSize(type));

        if (startUnderConstruction)
        {
            building.StartConstruction(side, type, footprint, config);
        }
        else
        {
            building.ConfigureBuilding(side, type, footprint, config);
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
        return CreateBuildingNode(name, position, side, BuildingType.HQ, config, parent, startUnderConstruction: false);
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

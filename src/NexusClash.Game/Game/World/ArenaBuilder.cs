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
/// Builds the match world from a <see cref="GeneratedMap"/>: environment, the Map's ground and
/// navmesh, both HQs where the generator put them, camera and match systems. Also bakes and
/// rebakes the NavigationRegion3D synchronously. Deposits spawn from the Map's Clusters when the
/// match initializes.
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

        // 1. NavigationRegion3D + the Map's ground (its outline is the edge of the walkable area)
        NavigationRegion3D navRegion = new()
        {
            Name = "ArenaNavRegion",
            NavigationMesh = CreateArenaNavigationMesh()
        };
        arenaRoot.AddChild(navRegion);

        var ground = MapGround.Create(map.Terrain, groundMat);
        ground.AddToGroup(NavSourceGroup);
        navRegion.AddChild(ground);

        // 2. Static terrain. Blocked cells already carve the MapGround navmesh source.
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
            navRegion,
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

        // 8. Bake NavigationRegion3D synchronously
        RebakeNavigationSync(navRegion);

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
            NavigationRegion = navRegion,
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

    public static NavigationMesh CreateArenaNavigationMesh()
    {
        return new NavigationMesh
        {
            AgentRadius = MapTerrain.AgentRadius,
            AgentHeight = MapTerrain.AgentHeight,
            AgentMaxClimb = MapTerrain.AgentMaxClimb,
            AgentMaxSlope = 45f,
            CellSize = 0.25f,
            CellHeight = 0.25f,
            GeometryParsedGeometryType = NavigationMesh.ParsedGeometryType.MeshInstances,
            GeometrySourceGeometryMode = NavigationMesh.SourceGeometryMode.GroupsExplicit,
            GeometrySourceGroupName = NavSourceGroup
        };
    }

    /// <summary>
    /// Synchronously collects the arena ground mesh and all carving NavigationObstacle3D nodes
    /// in the scene tree, bakes the NavigationMesh, assigns it to the NavigationRegion3D, and
    /// forces an immediate NavigationServer3D map update so queries reflect the new mesh on the same frame.
    /// </summary>
    public static void RebakeNavigationSync(NavigationRegion3D? navRegion)
    {
        if (navRegion == null || !navRegion.IsInsideTree())
        {
            return;
        }

        NavigationMesh navMesh = CreateArenaNavigationMesh();
        NavigationMeshSourceGeometryData3D sourceGeometry = new();

        Transform3D regionInv = navRegion.GlobalTransform.AffineInverse();
        Node arenaRoot = navRegion.GetParent();
        Godot.Collections.Array<Node> sources = navRegion.GetTree().GetNodesInGroup(NavSourceGroup);
        for (int i = 0; i < sources.Count; i++)
        {
            Node node = sources[i];
            if (node == null || !GodotObject.IsInstanceValid(node) || !node.IsInsideTree() || node.IsQueuedForDeletion())
            {
                continue;
            }

            if (arenaRoot != null && !arenaRoot.IsAncestorOf(node))
            {
                continue;
            }

            if (node is MapGround ground)
            {
                sourceGeometry.AddFaces(ground.WalkableFaces, regionInv * ground.GlobalTransform);
            }
            else if (node is NavigationObstacle3D obstacle && obstacle.AffectNavigationMesh && obstacle.Vertices.Length >= 3)
            {
                Transform3D obsXform = regionInv * obstacle.GlobalTransform;
                Vector3[] localVerts = obstacle.Vertices;
                var worldVerts = new Vector3[localVerts.Length];
                for (int v = 0; v < localVerts.Length; v++)
                {
                    worldVerts[v] = obsXform * localVerts[v];
                }

                sourceGeometry.AddProjectedObstruction(
                    worldVerts,
                    obsXform.Origin.Y - 0.5f,
                    obstacle.Height + 1.0f,
                    obstacle.CarveNavigationMesh);
            }
        }

        NavigationServer3D.BakeFromSourceGeometryData(navMesh, sourceGeometry);

        navRegion.NavigationMesh = navMesh;
        Rid regionRid = navRegion.GetRid();
        if (regionRid.IsValid)
        {
            NavigationServer3D.RegionSetUseAsyncIterations(regionRid, false);
            NavigationServer3D.RegionSetNavigationMesh(regionRid, navMesh);
        }

        Rid mapRid = navRegion.GetNavigationMap();
        if (mapRid.IsValid)
        {
            NavigationServer3D.MapSetUseAsyncIterations(mapRid, false);
#pragma warning disable CS0618 // Synchronous single-threaded rebake requires immediate map flush (ADR / Spec #45)
            NavigationServer3D.MapForceUpdate(mapRid);
#pragma warning restore CS0618
        }
    }

    /// <summary>
    /// Places a box obstacle (StaticBody3D + carving NavigationObstacle3D) at worldPosition
    /// and synchronously rebakes the arena NavigationRegion3D.
    /// </summary>
    public static Node3D AddBoxObstacleAndRebake(
        NavigationRegion3D navRegion,
        Node parent,
        string name,
        Vector3 worldPosition,
        Vector3 size,
        float yRotationDegrees = 0f,
        StandardMaterial3D? material = null)
    {
        Node3D obstacleRoot = AddBoxObstacle(parent, name, new Vector3(worldPosition.X, 0f, worldPosition.Z),
            size, material ?? CreateSolidMaterial(ObstacleColor), yRotationDegrees);
        AttachBoxCarver(obstacleRoot, size.X, size.Z, size.Y);
        RebakeNavigationSync(navRegion);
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
    /// Removes an obstacle node immediately from the scene tree and synchronously rebakes
    /// the arena NavigationRegion3D so its footprint becomes walkable again on the same frame.
    /// </summary>
    public static void RemoveObstacleAndRebake(NavigationRegion3D navRegion, Node obstacleNode)
    {
        if (obstacleNode != null && GodotObject.IsInstanceValid(obstacleNode))
        {
            Node parent = obstacleNode.GetParent();
            parent?.RemoveChild(obstacleNode);
            obstacleNode.QueueFree();
        }

        RebakeNavigationSync(navRegion);
    }

    public static NavigationObstacle3D AttachBoxCarver(Node3D parent, float sizeX, float sizeZ, float height)
    {
        float hx = sizeX * 0.5f;
        float hz = sizeZ * 0.5f;

        NavigationObstacle3D obstacle = new()
        {
            Name = "NavObstacle",
            AffectNavigationMesh = true,
            CarveNavigationMesh = true,
            AvoidanceEnabled = false,
            Height = height,
            Vertices = new[]
            {
                new Vector3(-hx, 0f, -hz),
                new Vector3(hx, 0f, -hz),
                new Vector3(hx, 0f, hz),
                new Vector3(-hx, 0f, hz)
            }
        };
        obstacle.AddToGroup(NavSourceGroup);
        parent.AddChild(obstacle);
        return obstacle;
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

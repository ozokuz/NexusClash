using System.Collections.Generic;
using Godot;
using NexusClash.App;
using NexusClash.Entities;
using NexusClash.Entities.Buildings;
using NexusClash.Entities.Deposits;
using NexusClash.Entities.Robots;
using NexusClash.Match;
using NexusClash.World.MapGeneration;

namespace NexusClash.Systems.FogOfWar;

/// <summary>
/// Match-lifetime service tracking player exploration versus current sight across the arena,
/// driving scene fog rendering and Deposit/enemy visibility, and providing sight queries for every
/// Side. Current sight, Exploration, discovered enemy buildings and timed reveals are shared per
/// Team: an ally's Robots and Buildings see for the whole Team. Other Teams' sight queries never
/// mutate the local player's exploration state.
/// </summary>
public sealed partial class FogOfWarSystem : Node3D
{
    public const string GroupName = "match_fog_of_war";
    public const string DefaultShaderPath = "res://Game/Systems/FogOfWar/fog_of_war_overlay.gdshader";

    [Export] private MatchController? match;
    [Export] private Shader? fogOverlayShader;
    [Export] private Color fogColor = new(0.04f, 0.06f, 0.09f, 1f);
    [Export(PropertyHint.Range, "0,1,0.01")] private float unexploredAlpha = 0.98f;
    [Export(PropertyHint.Range, "0,1,0.01")] private float exploredAlpha = 0.56f;
    [Export] private float cellSize = 1f;

    private int gridWidth;
    private int gridHeight;
    private Vector2 arenaOrigin;
    private Vector2 arenaSize;

    private VisibilityState[]? playerGrid;
    private byte[]? textureBytes;
    private Image? fogImage;
    private ImageTexture? fogTexture;
    private ShaderMaterial? fogMaterial;
    private MeshInstance3D? fogVolumeMesh;

    private sealed class TeamBuildingSightCache
    {
        public ulong Fingerprint;
        public int[] VisibleCells = [];
    }

    private readonly HashSet<Deposit> playerDiscoveredDeposits = new();
    private readonly Dictionary<TeamId, HashSet<Building>> discoveredEnemyBuildings = new();
    private readonly List<Building> pruneBuffer = new();
    private readonly Dictionary<TeamId, Dictionary<SideEntity, float>> revealedEnemies = new();
    private readonly List<SideEntity> revealPruneBuffer = new();
    private readonly Dictionary<TeamId, TeamBuildingSightCache> buildingSightCache = new();
    private VisibilityState[]? buildingScratchGrid;
    private readonly List<int> buildingCellsBuffer = new();
    private const float RevealFogHoleRadius = 2.5f;

    private SideId? localViewerSideOverride;
    private bool isLanMatch;
    private bool isLanGuestView;
    private bool initialized;
    private bool deferTextureUpload;
    private bool textureUploadPending;
    private bool hasUploadedTexture;
    private int visualVersion;

    public bool IsInitialized => initialized;
    public int VisualVersion => visualVersion;
    public int GridWidth => gridWidth;
    public int GridHeight => gridHeight;
    public float CellSize => cellSize;
    public Color FogColor => fogColor;
    public float UnexploredAlpha => unexploredAlpha;
    public float ExploredAlpha => exploredAlpha;
    public Image? FogImage => fogImage;
    public ImageTexture? FogTexture => fogTexture;
    public ShaderMaterial? FogMaterial => fogMaterial;
    public MeshInstance3D? FogVolumeMesh => fogVolumeMesh;
    public bool IsFullMapRevealEnabled { get; private set; }
    public bool IsLanMatch => isLanMatch;
    public SideId LocalViewerSide => localViewerSideOverride ?? (match != null ? match.LocalSide : SideId.Cyan);
    public SideId LocalSide => LocalViewerSide;

    /// <summary>Resolves the FogOfWarSystem for <paramref name="context"/> via its MatchController or group.</summary>
    public static FogOfWarSystem? FindFor(Node? context)
    {
        var controller = MatchController.FindFor(context);
        if (controller?.FogOfWar != null && GodotObject.IsInstanceValid(controller.FogOfWar) && !controller.FogOfWar.IsQueuedForDeletion())
        {
            return controller.FogOfWar;
        }

        SceneTree? tree = context != null && GodotObject.IsInstanceValid(context) && context.IsInsideTree()
            ? context.GetTree()
            : Engine.GetMainLoop() as SceneTree;
        if (tree == null)
        {
            return null;
        }

        Godot.Collections.Array<Node> nodes = tree.GetNodesInGroup(GroupName);
        for (int i = 0; i < nodes.Count; i++)
        {
            if (nodes[i] is FogOfWarSystem fog && GodotObject.IsInstanceValid(fog) && !fog.IsQueuedForDeletion())
            {
                return fog;
            }
        }

        return null;
    }

    internal VisibilityState GetRenderedPlayerCell(int index)
    {
        if (playerGrid == null)
        {
            return VisibilityState.Unexplored;
        }

        return IsFullMapRevealEnabled ? VisibilityState.Visible : playerGrid[index];
    }

    public override void _EnterTree()
    {
        ProcessPriority = 100;
        if (!IsInGroup(GroupName))
        {
            AddToGroup(GroupName);
        }
    }

    public override void _ExitTree()
    {
        CleanupRenderingResources(deferred: true);
    }

    /// <summary>Advances temporary reveals by one simulation tick and refreshes what each Side sees.</summary>
    public void TickFog(float tickSeconds)
    {
        if (!initialized)
        {
            MatchController? controller = match ?? MatchController.FindFor(this);
            if (controller != null && controller.IsInitialized)
            {
                Initialize(controller);
            }
            else
            {
                return;
            }
        }

        AdvanceReveals(tickSeconds);
        RefreshVisibility();
    }

    public void SetLocalViewerSide(SideId? side)
    {
        localViewerSideOverride = side;
        if (initialized)
        {
            RefreshVisibility();
        }
    }

    /// <summary>Marks a LAN match; <paramref name="guestView"/> on a Guest, whose enemy proxies are only those the Host let it see.</summary>
    public void SetLanMatch(bool lanMatch, bool guestView = false)
    {
        isLanMatch = lanMatch;
        isLanGuestView = lanMatch && guestView;
    }

    /// <summary>True on a LAN Guest in a Seat looking through <paramref name="viewingSide"/>'s Team: the Host filtered enemy proxies for it.</summary>
    private bool IsHostFilteredFor(SideId viewingSide) =>
        isLanGuestView && match != null && match.HoldsSeat && match.AreAllies(viewingSide, LocalViewerSide);

    public void Initialize(MatchController? controller, bool createOverlayVisual = true)
    {
        if (controller == null)
        {
            return;
        }

        match = controller;
        arenaSize = controller.MapSize;
        arenaOrigin = new Vector2(-arenaSize.X * 0.5f, -arenaSize.Y * 0.5f);
        cellSize = Mathf.Max(0.5f, cellSize);
        gridWidth = Mathf.Max(8, Mathf.RoundToInt(arenaSize.X / cellSize));
        gridHeight = Mathf.Max(8, Mathf.RoundToInt(arenaSize.Y / cellSize));

        playerGrid = new VisibilityState[gridWidth * gridHeight];
        textureBytes = new byte[gridWidth * gridHeight];
        hasUploadedTexture = false;
        textureUploadPending = false;
        visualVersion++;
        IsFullMapRevealEnabled = false;

        playerDiscoveredDeposits.Clear();
        discoveredEnemyBuildings.Clear();
        revealedEnemies.Clear();
        buildingSightCache.Clear();
        buildingScratchGrid = null;
        ResetSpectatorView(controller);

        // Spec: The Bot knows the generated Map, rolled Deposits and the enemy starting HQ locations;
        // the local player's Team doesn't. In LAN matches the Guest is a human player and must NOT
        // start knowing the Host's HQ.
        if (!isLanMatch)
        {
            foreach (SideId side in match.Sides)
            {
                if (IsLocalTeam(side))
                {
                    continue;
                }

                foreach (SideId enemy in match.EnemiesOf(side))
                {
                    Building? enemyHq = match.GetHq(enemy);
                    if (enemyHq != null)
                    {
                        GetDiscoveredBuildingsSet(side).Add(enemyHq);
                    }
                }
            }
        }

        CleanupRenderingResources();
        if (createOverlayVisual)
        {
            CreateOverlayVisual();
        }

        initialized = true;
        RefreshVisibility();
    }

    public void ExploreWholeMap()
    {
        if (!initialized || isLanMatch || playerGrid == null || match == null)
        {
            return;
        }

        for (int i = 0; i < playerGrid.Length; i++)
        {
            if (playerGrid[i] == VisibilityState.Unexplored)
            {
                playerGrid[i] = VisibilityState.Explored;
            }
        }

        IReadOnlyList<Deposit> deposits = match.Deposits;
        for (int i = 0; i < deposits.Count; i++)
        {
            Deposit deposit = deposits[i];
            if (deposit != null && GodotObject.IsInstanceValid(deposit) && !deposit.IsDepleted)
            {
                playerDiscoveredDeposits.Add(deposit);
            }
        }

        RefreshVisibility();
    }

    public void ToggleFullMapReveal()
    {
        if (!initialized || isLanMatch)
        {
            return;
        }

        IsFullMapRevealEnabled = !IsFullMapRevealEnabled;
        RefreshVisibility();
    }

    public void RefreshVisibility()
    {
        if (!initialized || match == null || playerGrid == null)
        {
            return;
        }

        if (spectatorView != null)
        {
            RefreshSpectatorVisibility();
            return;
        }

        // 1. Downgrade previously visible player cells to Explored (never touches Unexplored).
        for (int i = 0; i < playerGrid.Length; i++)
        {
            if (playerGrid[i] == VisibilityState.Visible)
            {
                playerGrid[i] = VisibilityState.Explored;
            }
        }

        // 2. Stamp the current sight of every Side on the local Team into the local fog grid.
        SideId localSide = LocalViewerSide;
        StampTeamVision(playerGrid, localSide);

        // 3. Update Deposit visibility for the local player.
        IReadOnlyList<Deposit> deposits = match.Deposits;
        for (int i = 0; i < deposits.Count; i++)
        {
            Deposit deposit = deposits[i];
            if (deposit == null || !GodotObject.IsInstanceValid(deposit) || deposit.IsDepleted)
            {
                continue;
            }

            VisibilityState discovery = GetDepositPlayerVisibility(deposit);
            if (discovery == VisibilityState.Visible)
            {
                playerDiscoveredDeposits.Add(deposit);
            }

            deposit.SetPlayerVisibility(discovery, IsFullMapRevealEnabled);
        }

        // 4. Update entity rendering visibility for the local player.
        foreach (SideId side in match.Sides)
        {
            ApplyPlayerEntityVisibility(side, alwaysVisible: match.AreAllies(side, localSide));
        }

        // 5. Update the other Teams' building discovery (isolated from player exploration).
        foreach (SideId side in match.Sides)
        {
            if (!IsLocalTeam(side) && IsFirstOfTeam(side))
            {
                UpdateSideBuildingDiscovery(side);
            }
        }

        foreach (HashSet<Building> discovered in discoveredEnemyBuildings.Values)
        {
            PruneDeadDiscoveredBuildings(discovered);
        }

        // 6. Upload player fog texture to GPU if active.
        UploadFogTexture();
    }

    /// <summary>True when <paramref name="side"/> is on the local player's Team; never while spectating.</summary>
    private bool IsLocalTeam(SideId side) => spectatorView == null && MatchController.AreAllied(match, side, LocalViewerSide);

    /// <summary>True when no Side before <paramref name="side"/> in Seat order is on its Team.</summary>
    private bool IsFirstOfTeam(SideId side) => AlliesOf(side)[0] == side;

    /// <summary>The Sides on <paramref name="side"/>'s Team, itself included.</summary>
    private IReadOnlyList<SideId> AlliesOf(SideId side) => match != null ? match.AlliesOf(side) : [side];

    private void StampTeamVision(VisibilityState[] grid, SideId teamSide)
    {
        if (match == null)
        {
            return;
        }

        IReadOnlyList<SideId> allies = AlliesOf(teamSide);
        StampCachedTeamBuildingVision(grid, TeamOf(teamSide), allies);

        for (int s = 0; s < allies.Count; s++)
        {
            IReadOnlyList<Robot> robots = match.GetRobots(allies[s]);
            for (int i = 0; i < robots.Count; i++)
            {
                Robot r = robots[i];
                if (r != null && GodotObject.IsInstanceValid(r) && r.IsAlive)
                {
                    StampCircle(grid, GetWorldPosition(r), r.SightRange);
                }
            }
        }
    }

    private void StampCachedTeamBuildingVision(VisibilityState[] grid, TeamId team, IReadOnlyList<SideId> allies)
    {
        if (match == null)
        {
            return;
        }

        ulong fingerprint = ComputeTeamBuildingFingerprint(allies);
        if (!buildingSightCache.TryGetValue(team, out TeamBuildingSightCache? cache))
        {
            cache = new TeamBuildingSightCache { Fingerprint = ~fingerprint };
            buildingSightCache[team] = cache;
        }

        if (cache.Fingerprint != fingerprint)
        {
            int cellCount = gridWidth * gridHeight;
            if (buildingScratchGrid == null || buildingScratchGrid.Length != cellCount)
            {
                buildingScratchGrid = new VisibilityState[cellCount];
            }
            else
            {
                System.Array.Clear(buildingScratchGrid, 0, cellCount);
            }

            for (int s = 0; s < allies.Count; s++)
            {
                IReadOnlyList<Building> buildings = match.GetBuildings(allies[s]);
                for (int i = 0; i < buildings.Count; i++)
                {
                    Building b = buildings[i];
                    if (b != null && GodotObject.IsInstanceValid(b) && b.IsAlive)
                    {
                        StampCircle(buildingScratchGrid, GetWorldPosition(b), b.SightRange);
                    }
                }
            }

            buildingCellsBuffer.Clear();
            for (int i = 0; i < cellCount; i++)
            {
                if (buildingScratchGrid[i] == VisibilityState.Visible)
                {
                    buildingCellsBuffer.Add(i);
                }
            }

            cache.VisibleCells = buildingCellsBuffer.ToArray();
            cache.Fingerprint = fingerprint;
        }

        int[] cells = cache.VisibleCells;
        for (int i = 0; i < cells.Length; i++)
        {
            grid[cells[i]] = VisibilityState.Visible;
        }
    }

    private ulong ComputeTeamBuildingFingerprint(IReadOnlyList<SideId> allies)
    {
        ulong hash = 14695981039346656037UL;
        const ulong prime = 1099511628211UL;
        for (int s = 0; s < allies.Count; s++)
        {
            IReadOnlyList<Building> buildings = match!.GetBuildings(allies[s]);
            for (int i = 0; i < buildings.Count; i++)
            {
                Building b = buildings[i];
                if (b == null || !GodotObject.IsInstanceValid(b) || !b.IsAlive)
                {
                    continue;
                }

                Vector3 pos = GetWorldPosition(b);
                hash = (hash ^ (ulong)b.GetInstanceId()) * prime;
                hash = (hash ^ (uint)System.BitConverter.SingleToInt32Bits(b.SightRange)) * prime;
                hash = (hash ^ (uint)System.BitConverter.SingleToInt32Bits(pos.X)) * prime;
                hash = (hash ^ (uint)System.BitConverter.SingleToInt32Bits(pos.Z)) * prime;
            }
        }

        return hash;
    }

    private void StampCircle(VisibilityState[] grid, Vector3 worldCenter, float radius)
    {
        if (radius <= 0f)
        {
            return;
        }

        float radiusSqr = radius * radius;
        int minX = Mathf.Max(0, Mathf.FloorToInt((worldCenter.X - radius - arenaOrigin.X) / cellSize));
        int maxX = Mathf.Min(gridWidth - 1, Mathf.CeilToInt((worldCenter.X + radius - arenaOrigin.X) / cellSize));
        int minZ = Mathf.Max(0, Mathf.FloorToInt((worldCenter.Z - radius - arenaOrigin.Y) / cellSize));
        int maxZ = Mathf.Min(gridHeight - 1, Mathf.CeilToInt((worldCenter.Z + radius - arenaOrigin.Y) / cellSize));

        MapTerrain? terrain = match?.Map?.Terrain;
        bool checkElevation = terrain != null && terrain.MaxLevel > 0;
        float observerHeight = checkElevation ? terrain!.HeightAt(worldCenter) : 0f;
        if (checkElevation && observerHeight >= terrain!.MaxLevel * MapTerrain.LevelHeight - 0.01f)
        {
            checkElevation = false;
        }

        float[]? terrainHeights = checkElevation ? terrain!.CellHeightsIfElevated : null;
        bool alignedWithTerrain = checkElevation
            && terrainHeights != null
            && gridWidth == terrain!.CellsX
            && gridHeight == terrain.CellsZ
            && Mathf.IsEqualApprox(cellSize, MapTerrain.CellSize)
            && arenaOrigin.IsEqualApprox(terrain.Origin);

        for (int z = minZ; z <= maxZ; z++)
        {
            float cellWorldZ = arenaOrigin.Y + (z + 0.5f) * cellSize;
            float dz = cellWorldZ - worldCenter.Z;
            float dzSqr = dz * dz;
            int rowOffset = z * gridWidth;

            for (int x = minX; x <= maxX; x++)
            {
                int idx = rowOffset + x;
                if (grid[idx] == VisibilityState.Visible)
                {
                    continue;
                }

                float cellWorldX = arenaOrigin.X + (x + 0.5f) * cellSize;
                float dx = cellWorldX - worldCenter.X;
                if (dx * dx + dzSqr > radiusSqr)
                {
                    continue;
                }

                if (!checkElevation)
                {
                    grid[idx] = VisibilityState.Visible;
                }
                else if (alignedWithTerrain)
                {
                    if (terrainHeights![idx] <= observerHeight + 0.01f
                        || !terrain!.CrossesCliffUpwardToCell(worldCenter, observerHeight, x, z, terrainHeights))
                    {
                        grid[idx] = VisibilityState.Visible;
                    }
                }
                else if (!terrain!.CrossesCliffUpward(worldCenter, observerHeight, new Vector3(cellWorldX, 0f, cellWorldZ)))
                {
                    grid[idx] = VisibilityState.Visible;
                }
            }
        }
    }

    private void ApplyPlayerEntityVisibility(SideId side, bool alwaysVisible)
    {
        if (match == null)
        {
            return;
        }

        SideId localSide = LocalViewerSide;
        IReadOnlyList<Robot> robots = match.GetRobots(side);
        for (int i = 0; i < robots.Count; i++)
        {
            Robot r = robots[i];
            if (r == null || !GodotObject.IsInstanceValid(r) || !r.IsAlive)
            {
                continue;
            }

            bool visible = alwaysVisible || IsEntityVisibleTo(localSide, r);
            r.SetVisibleToPlayer(visible || IsFullMapRevealEnabled);
        }

        IReadOnlyList<Building> buildings = match.GetBuildings(side);
        for (int i = 0; i < buildings.Count; i++)
        {
            Building b = buildings[i];
            if (b == null || !GodotObject.IsInstanceValid(b) || !b.IsAlive)
            {
                continue;
            }

            bool visible = alwaysVisible || IsEntityVisibleTo(localSide, b);
            b.SetVisibleToPlayer(visible || IsFullMapRevealEnabled);
            if (!alwaysVisible && visible)
            {
                GetDiscoveredBuildingsSet(localSide).Add(b);
            }
        }
    }
}

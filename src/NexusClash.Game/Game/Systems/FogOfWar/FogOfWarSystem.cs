using System.Collections.Generic;
using Godot;
using NexusClash.App;
using NexusClash.Entities;
using NexusClash.Entities.Buildings;
using NexusClash.Entities.Deposits;
using NexusClash.Entities.Robots;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.MapGeneration;
using NexusClash.World;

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

    [Export] private MatchController? _match;
    [Export] private Shader? _fogOverlayShader;
    [Export] private Color _fogColor = new(0.04f, 0.06f, 0.09f, 1f);
    [Export(PropertyHint.Range, "0,1,0.01")] private float _unexploredAlpha = 0.98f;
    [Export(PropertyHint.Range, "0,1,0.01")] private float _exploredAlpha = 0.56f;
    [Export] private float _cellSize = 1f;

    private int _gridWidth;
    private int _gridHeight;
    private Vector2 _arenaOrigin;
    private Vector2 _arenaSize;

    private VisibilityState[]? _playerGrid;
    private byte[]? _textureBytes;
    private Image? _fogImage;
    private ImageTexture? _fogTexture;
    private ShaderMaterial? _fogMaterial;
    private MeshInstance3D? _fogVolumeMesh;

    private sealed class TeamBuildingSightCache
    {
        public ulong Fingerprint;
        public int[] VisibleCells = [];
    }

    private readonly HashSet<Deposit> _playerDiscoveredDeposits = new();
    private readonly Dictionary<TeamId, HashSet<Building>> _discoveredEnemyBuildings = new();
    private readonly List<Building> _pruneBuffer = new();
    private readonly Dictionary<TeamId, Dictionary<SideEntity, float>> _revealedEnemies = new();
    private readonly List<SideEntity> _revealPruneBuffer = new();
    private readonly Dictionary<TeamId, TeamBuildingSightCache> _buildingSightCache = new();
    private VisibilityState[]? _buildingScratchGrid;
    private readonly List<int> _buildingCellsBuffer = new();
    private const float RevealFogHoleRadius = 2.5f;

    private SideId? _localViewerSideOverride;
    private bool _isLanMatch;
    private bool _isLanGuestView;
    private bool _initialized;
    private bool _deferTextureUpload;
    private bool _textureUploadPending;
    private bool _hasUploadedTexture;
    private int _visualVersion;

    public bool IsInitialized => _initialized;
    public int VisualVersion => _visualVersion;
    public int GridWidth => _gridWidth;
    public int GridHeight => _gridHeight;
    public float CellSize => _cellSize;
    public Color FogColor => _fogColor;
    public float UnexploredAlpha => _unexploredAlpha;
    public float ExploredAlpha => _exploredAlpha;
    public Image? FogImage => _fogImage;
    public ImageTexture? FogTexture => _fogTexture;
    public ShaderMaterial? FogMaterial => _fogMaterial;
    public MeshInstance3D? FogVolumeMesh => _fogVolumeMesh;
    public bool IsFullMapRevealEnabled { get; private set; }
    public bool IsLanMatch => _isLanMatch;
    public SideId LocalViewerSide => _localViewerSideOverride ?? (_match != null ? _match.LocalSide : SideId.Cyan);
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
        if (_playerGrid == null)
        {
            return VisibilityState.Unexplored;
        }

        return IsFullMapRevealEnabled ? VisibilityState.Visible : _playerGrid[index];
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
        if (!_initialized)
        {
            MatchController? controller = _match ?? MatchController.FindFor(this);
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
        _localViewerSideOverride = side;
        if (_initialized)
        {
            RefreshVisibility();
        }
    }

    /// <summary>Marks a LAN match; <paramref name="guestView"/> on a Guest, whose enemy proxies are only those the Host let it see.</summary>
    public void SetLanMatch(bool lanMatch, bool guestView = false)
    {
        _isLanMatch = lanMatch;
        _isLanGuestView = lanMatch && guestView;
    }

    /// <summary>True on a LAN Guest in a Seat looking through <paramref name="viewingSide"/>'s Team: the Host filtered enemy proxies for it.</summary>
    private bool IsHostFilteredFor(SideId viewingSide) =>
        _isLanGuestView && _match != null && _match.HoldsSeat && _match.AreAllies(viewingSide, LocalViewerSide);

    public void Initialize(MatchController? controller, bool createOverlayVisual = true)
    {
        if (controller == null)
        {
            return;
        }

        _match = controller;
        _arenaSize = controller.MapSize;
        _arenaOrigin = new Vector2(-_arenaSize.X * 0.5f, -_arenaSize.Y * 0.5f);
        _cellSize = Mathf.Max(0.5f, _cellSize);
        _gridWidth = Mathf.Max(8, Mathf.RoundToInt(_arenaSize.X / _cellSize));
        _gridHeight = Mathf.Max(8, Mathf.RoundToInt(_arenaSize.Y / _cellSize));

        _playerGrid = new VisibilityState[_gridWidth * _gridHeight];
        _textureBytes = new byte[_gridWidth * _gridHeight];
        _hasUploadedTexture = false;
        _textureUploadPending = false;
        _visualVersion++;
        IsFullMapRevealEnabled = false;

        _playerDiscoveredDeposits.Clear();
        _discoveredEnemyBuildings.Clear();
        _revealedEnemies.Clear();
        _buildingSightCache.Clear();
        _buildingScratchGrid = null;
        ResetSpectatorView(controller);

        // Spec: The Bot knows the generated Map, rolled Deposits and the enemy starting HQ locations;
        // the local player's Team doesn't. In LAN matches the Guest is a human player and must NOT
        // start knowing the Host's HQ.
        if (!_isLanMatch)
        {
            foreach (SideId side in _match.Sides)
            {
                if (IsLocalTeam(side))
                {
                    continue;
                }

                foreach (SideId enemy in _match.EnemiesOf(side))
                {
                    Building? enemyHq = _match.GetHq(enemy);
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

        _initialized = true;
        RefreshVisibility();
    }

    public void ExploreWholeMap()
    {
        if (!_initialized || _isLanMatch || _playerGrid == null || _match == null)
        {
            return;
        }

        for (int i = 0; i < _playerGrid.Length; i++)
        {
            if (_playerGrid[i] == VisibilityState.Unexplored)
            {
                _playerGrid[i] = VisibilityState.Explored;
            }
        }

        IReadOnlyList<Deposit> deposits = _match.Deposits;
        for (int i = 0; i < deposits.Count; i++)
        {
            Deposit deposit = deposits[i];
            if (deposit != null && GodotObject.IsInstanceValid(deposit) && !deposit.IsDepleted)
            {
                _playerDiscoveredDeposits.Add(deposit);
            }
        }

        RefreshVisibility();
    }

    public void ToggleFullMapReveal()
    {
        if (!_initialized || _isLanMatch)
        {
            return;
        }

        IsFullMapRevealEnabled = !IsFullMapRevealEnabled;
        RefreshVisibility();
    }

    public void RefreshVisibility()
    {
        if (!_initialized || _match == null || _playerGrid == null)
        {
            return;
        }

        if (_spectatorView != null)
        {
            RefreshSpectatorVisibility();
            return;
        }

        // 1. Downgrade previously visible player cells to Explored (never touches Unexplored).
        for (int i = 0; i < _playerGrid.Length; i++)
        {
            if (_playerGrid[i] == VisibilityState.Visible)
            {
                _playerGrid[i] = VisibilityState.Explored;
            }
        }

        // 2. Stamp the current sight of every Side on the local Team into the local fog grid.
        SideId localSide = LocalViewerSide;
        StampTeamVision(_playerGrid, localSide);

        // 3. Update Deposit visibility for the local player.
        IReadOnlyList<Deposit> deposits = _match.Deposits;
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
                _playerDiscoveredDeposits.Add(deposit);
            }

            deposit.SetPlayerVisibility(discovery, IsFullMapRevealEnabled);
        }

        // 4. Update entity rendering visibility for the local player.
        foreach (SideId side in _match.Sides)
        {
            ApplyPlayerEntityVisibility(side, alwaysVisible: _match.AreAllies(side, localSide));
        }

        // 5. Update the other Teams' building discovery (isolated from player exploration).
        foreach (SideId side in _match.Sides)
        {
            if (!IsLocalTeam(side) && IsFirstOfTeam(side))
            {
                UpdateSideBuildingDiscovery(side);
            }
        }

        foreach (HashSet<Building> discovered in _discoveredEnemyBuildings.Values)
        {
            PruneDeadDiscoveredBuildings(discovered);
        }

        // 6. Upload player fog texture to GPU if active.
        UploadFogTexture();
    }

    /// <summary>True when <paramref name="side"/> is on the local player's Team; never while spectating.</summary>
    private bool IsLocalTeam(SideId side) => _spectatorView == null && MatchController.AreAllied(_match, side, LocalViewerSide);

    /// <summary>True when no Side before <paramref name="side"/> in Seat order is on its Team.</summary>
    private bool IsFirstOfTeam(SideId side) => AlliesOf(side)[0] == side;

    /// <summary>The Sides on <paramref name="side"/>'s Team, itself included.</summary>
    private IReadOnlyList<SideId> AlliesOf(SideId side) => _match != null ? _match.AlliesOf(side) : [side];

    private void StampTeamVision(VisibilityState[] grid, SideId teamSide)
    {
        if (_match == null)
        {
            return;
        }

        IReadOnlyList<SideId> allies = AlliesOf(teamSide);
        StampCachedTeamBuildingVision(grid, TeamOf(teamSide), allies);

        for (int s = 0; s < allies.Count; s++)
        {
            IReadOnlyList<Robot> robots = _match.GetRobots(allies[s]);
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
        if (_match == null)
        {
            return;
        }

        ulong fingerprint = ComputeTeamBuildingFingerprint(allies);
        if (!_buildingSightCache.TryGetValue(team, out TeamBuildingSightCache? cache))
        {
            cache = new TeamBuildingSightCache { Fingerprint = ~fingerprint };
            _buildingSightCache[team] = cache;
        }

        if (cache.Fingerprint != fingerprint)
        {
            int cellCount = _gridWidth * _gridHeight;
            if (_buildingScratchGrid == null || _buildingScratchGrid.Length != cellCount)
            {
                _buildingScratchGrid = new VisibilityState[cellCount];
            }
            else
            {
                System.Array.Clear(_buildingScratchGrid, 0, cellCount);
            }

            for (int s = 0; s < allies.Count; s++)
            {
                IReadOnlyList<Building> buildings = _match.GetBuildings(allies[s]);
                for (int i = 0; i < buildings.Count; i++)
                {
                    Building b = buildings[i];
                    if (b != null && GodotObject.IsInstanceValid(b) && b.IsAlive)
                    {
                        StampCircle(_buildingScratchGrid, GetWorldPosition(b), b.SightRange);
                    }
                }
            }

            _buildingCellsBuffer.Clear();
            for (int i = 0; i < cellCount; i++)
            {
                if (_buildingScratchGrid[i] == VisibilityState.Visible)
                {
                    _buildingCellsBuffer.Add(i);
                }
            }

            cache.VisibleCells = _buildingCellsBuffer.ToArray();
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
            IReadOnlyList<Building> buildings = _match!.GetBuildings(allies[s]);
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
        int minX = Mathf.Max(0, Mathf.FloorToInt((worldCenter.X - radius - _arenaOrigin.X) / _cellSize));
        int maxX = Mathf.Min(_gridWidth - 1, Mathf.CeilToInt((worldCenter.X + radius - _arenaOrigin.X) / _cellSize));
        int minZ = Mathf.Max(0, Mathf.FloorToInt((worldCenter.Z - radius - _arenaOrigin.Y) / _cellSize));
        int maxZ = Mathf.Min(_gridHeight - 1, Mathf.CeilToInt((worldCenter.Z + radius - _arenaOrigin.Y) / _cellSize));

        MapTerrain? terrain = _match?.Map?.Terrain;
        bool checkElevation = terrain != null && terrain.MaxLevel > 0;
        float observerHeight = checkElevation ? terrain!.HeightAt(worldCenter.ToNumerics()) : 0f;
        if (checkElevation && observerHeight >= terrain!.MaxLevel * MapTerrain.LevelHeight - 0.01f)
        {
            checkElevation = false;
        }

        float[]? terrainHeights = checkElevation ? terrain!.CellHeightsIfElevated : null;
        bool alignedWithTerrain = checkElevation
            && terrainHeights != null
            && _gridWidth == terrain!.CellsX
            && _gridHeight == terrain.CellsZ
            && Mathf.IsEqualApprox(_cellSize, MapTerrain.CellSize)
            && _arenaOrigin.IsEqualApprox(terrain.Origin.ToGodot());

        for (int z = minZ; z <= maxZ; z++)
        {
            float cellWorldZ = _arenaOrigin.Y + (z + 0.5f) * _cellSize;
            float dz = cellWorldZ - worldCenter.Z;
            float dzSqr = dz * dz;
            int rowOffset = z * _gridWidth;

            for (int x = minX; x <= maxX; x++)
            {
                int idx = rowOffset + x;
                if (grid[idx] == VisibilityState.Visible)
                {
                    continue;
                }

                float cellWorldX = _arenaOrigin.X + (x + 0.5f) * _cellSize;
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
                        || !terrain!.CrossesCliffUpwardToCell(worldCenter.ToNumerics(), observerHeight, x, z, terrainHeights))
                    {
                        grid[idx] = VisibilityState.Visible;
                    }
                }
                else if (!terrain!.CrossesCliffUpward(worldCenter.ToNumerics(), observerHeight, new System.Numerics.Vector3(cellWorldX, 0f, cellWorldZ)))
                {
                    grid[idx] = VisibilityState.Visible;
                }
            }
        }
    }

    private void ApplyPlayerEntityVisibility(SideId side, bool alwaysVisible)
    {
        if (_match == null)
        {
            return;
        }

        SideId localSide = LocalViewerSide;
        IReadOnlyList<Robot> robots = _match.GetRobots(side);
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

        IReadOnlyList<Building> buildings = _match.GetBuildings(side);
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

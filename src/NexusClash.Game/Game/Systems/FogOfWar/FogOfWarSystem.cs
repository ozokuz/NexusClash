using System.Collections.Generic;
using Godot;
using NexusClash.Entities.Buildings;
using NexusClash.Entities.Deposits;
using NexusClash.Entities.Robots;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Fog;
using NexusClash.World;
using SimulationFog = NexusClash.Simulation.Fog.FogOfWar;

namespace NexusClash.Systems.FogOfWar;

/// <summary>
/// Draws the match's Fog of war (the simulation's <see cref="SimulationFog"/>) for the local viewer:
/// the fog texture from the viewer's Team cells (or, for a Spectator, the chosen <see cref="FogView"/>),
/// and which Deposits, Robots and buildings show. Debug full reveal stays here. The sight questions
/// it answers for nodes go to the match.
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

    private const float RevealFogHoleRadius = 2.5f;

    private int _gridWidth;
    private int _gridHeight;
    private float _cellSize = SimulationFog.CellSize;
    private Vector2 _arenaOrigin;
    private Vector2 _arenaSize;

    private VisibilityState[]? _playerGrid;
    private byte[]? _textureBytes;
    private Image? _fogImage;
    private ImageTexture? _fogTexture;
    private ShaderMaterial? _fogMaterial;
    private MeshInstance3D? _fogVolumeMesh;

    // A LAN Guest's Deposits are views of the Host's: the Guest remembers which it was sent.
    private readonly HashSet<Deposit> _remoteDiscoveredDeposits = new();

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

    /// <summary>The match's Fog of war, once this system is initialized.</summary>
    private SimulationFog? Fog => _initialized ? _match?.Simulation?.Fog : null;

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

    /// <summary>Runs the match's Fog of war for one tick (timed reveals, sight, memory) and redraws it.</summary>
    public void TickFog(float tickSeconds)
    {
        if (!EnsureInitialized())
        {
            return;
        }

        Fog?.Tick(tickSeconds);
        Redraw();
    }

    public void SetLocalViewerSide(SideId? side)
    {
        _localViewerSideOverride = side;
        if (_initialized)
        {
            Redraw();
        }
    }

    /// <summary>Marks a LAN match; <paramref name="guestView"/> on a Guest, whose enemy views are only those the Host let it see.</summary>
    public void SetLanMatch(bool lanMatch, bool guestView = false)
    {
        _isLanMatch = lanMatch;
        _isLanGuestView = lanMatch && guestView;
    }

    /// <summary>True on a LAN Guest in a Seat looking through <paramref name="viewingSide"/>'s Team: the Host filtered the enemy views for it.</summary>
    private bool IsHostFilteredFor(SideId viewingSide) =>
        _isLanGuestView && _match != null && _match.HoldsSeat && _match.AreAllies(viewingSide, LocalViewerSide);

    public void Initialize(MatchController? controller, bool createOverlayVisual = true)
    {
        if (controller?.Simulation == null)
        {
            return;
        }

        _match = controller;
        SimulationFog fog = controller.Simulation.Fog;
        _gridWidth = fog.Width;
        _gridHeight = fog.Height;
        _cellSize = SimulationFog.CellSize;
        _arenaOrigin = fog.Origin.ToGodot();
        _arenaSize = new Vector2(_gridWidth * _cellSize, _gridHeight * _cellSize);

        _playerGrid = new VisibilityState[_gridWidth * _gridHeight];
        _textureBytes = new byte[_gridWidth * _gridHeight];
        _hasUploadedTexture = false;
        _textureUploadPending = false;
        _visualVersion++;
        IsFullMapRevealEnabled = false;
        _remoteDiscoveredDeposits.Clear();
        ResetSpectatorView(controller);

        CleanupRenderingResources();
        if (createOverlayVisual)
        {
            CreateOverlayVisual();
        }

        _initialized = true;
        RefreshVisibility();
    }

    private bool EnsureInitialized()
    {
        if (_initialized)
        {
            return true;
        }

        MatchController? controller = _match ?? MatchController.FindFor(this);
        if (controller != null && controller.IsInitialized)
        {
            Initialize(controller);
        }

        return _initialized;
    }

    /// <summary>Debug: the local Team has explored the whole Map and found every Deposit.</summary>
    public void ExploreWholeMap()
    {
        SimulationFog? fog = Fog;
        if (fog == null || _isLanMatch || _match == null || !IsPlaying(LocalViewerSide))
        {
            return;
        }

        fog.ExploreAll(LocalViewerSide);
        Redraw();
    }

    public void ToggleFullMapReveal()
    {
        if (!_initialized || _isLanMatch)
        {
            return;
        }

        IsFullMapRevealEnabled = !IsFullMapRevealEnabled;
        Redraw();
    }

    /// <summary>
    /// Works the match's sight out again from where things stand now (staging and tests move them
    /// outside a tick), then redraws.
    /// </summary>
    public void RefreshVisibility()
    {
        if (!_initialized || _match == null)
        {
            return;
        }

        if (!_match.IsInTick)
        {
            _match.AdoptStagedRobotPosesOutsideTick();
            Fog?.Refresh();
        }

        Redraw();
    }

    /// <summary>Redraws the fog texture, the Deposits and which Robots and buildings show from the match's fog as it is.</summary>
    public void Redraw()
    {
        if (!_initialized || _match == null || _playerGrid == null)
        {
            return;
        }

        if (_spectatorView != null)
        {
            RedrawSpectatorView();
            return;
        }

        SideId localSide = LocalViewerSide;
        ComposeGrid(IsPlaying(localSide) ? [localSide] : []);

        IReadOnlyList<Deposit> deposits = _match.Deposits;
        for (int i = 0; i < deposits.Count; i++)
        {
            Deposit deposit = deposits[i];
            if (deposit == null || !GodotObject.IsInstanceValid(deposit) || deposit.IsDepleted)
            {
                continue;
            }

            deposit.SetPlayerVisibility(GetDepositPlayerVisibility(deposit), IsFullMapRevealEnabled);
        }

        foreach (SideId side in _match.Sides)
        {
            ApplyPlayerEntityVisibility(side, alwaysVisible: _match.AreAllies(side, localSide));
        }

        UploadFogTexture();
    }

    /// <summary>True when <paramref name="side"/> plays this match, so it has a Team fog.</summary>
    private bool IsPlaying(SideId side)
    {
        if (_match == null)
        {
            return false;
        }

        foreach (SideId playing in _match.Sides)
        {
            if (playing == side)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Draws into the rendered grid the best of what the Teams of <paramref name="sides"/> have of each cell.</summary>
    private void ComposeGrid(IReadOnlyList<SideId> sides)
    {
        if (_playerGrid == null)
        {
            return;
        }

        System.Array.Fill(_playerGrid, VisibilityState.Unexplored);
        SimulationFog? fog = Fog;
        if (fog == null)
        {
            return;
        }

        if (!fog.Enabled)
        {
            System.Array.Fill(_playerGrid, VisibilityState.Visible);
            return;
        }

        HashSet<TeamFog> drawn = new();
        for (int s = 0; s < sides.Count; s++)
        {
            TeamFog team = fog.TeamOf(sides[s]);
            if (!drawn.Add(team))
            {
                continue;
            }

            IReadOnlyList<VisibilityState> cells = team.Cells;
            for (int i = 0; i < _playerGrid.Length; i++)
            {
                if (cells[i] > _playerGrid[i])
                {
                    _playerGrid[i] = cells[i];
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
        }
    }
}

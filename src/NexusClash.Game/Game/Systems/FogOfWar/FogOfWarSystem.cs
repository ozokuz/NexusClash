using System.Collections.Generic;
using Godot;
using NexusClash.Entities.Buildings;
using NexusClash.Entities.Deposits;
using NexusClash.Entities.Units;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Fog;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Views;
using NexusClash.World;
using SimulationFog = NexusClash.Simulation.Fog.FogOfWar;

namespace NexusClash.Systems.FogOfWar;

/// <summary>
/// Draws the Fog of war for the local viewer from its <see cref="MatchController.LastView"/>, the
/// same on a Host, a LAN Guest and a Replay: the fog texture from the view's Team fog, and which
/// Deposits, Units and buildings show from what the view sees. A Spectator, who sees everything,
/// shows the chosen <see cref="FogView"/> from the match's Team fogs (on a LAN Guest, from the Team
/// fogs worked out from the Host's views). Debug full reveal stays here.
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

    private SideId? _localViewerSideOverride;
    private bool _isLanMatch;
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

    /// <summary>The Side of the Seat the local viewer watches from, whichever of its Sides they play now.</summary>
    public SideId LocalViewerSeat => _localViewerSideOverride ?? _match?.SeatSide ?? SideId.Cyan;

    /// <summary>What the local viewer may know of the match, once this system is initialized.</summary>
    private MatchView? View => _initialized ? _match?.LastView : null;

    /// <summary>The match's Fog of war, for the Spectator's views; null on a LAN Guest, which runs no match (<see cref="SpectatedTeamFog"/>).</summary>
    private SimulationFog? MatchFog => _initialized ? _match?.Simulation?.Fog : null;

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

    public void SetLocalViewerSide(SideId? side)
    {
        _localViewerSideOverride = side;
        RefreshVisibility();
    }

    /// <summary>Marks a LAN match, which has no debug reveals.</summary>
    public void SetLanMatch(bool lanMatch)
    {
        _isLanMatch = lanMatch;
    }

    public void Initialize(MatchController? controller, bool createOverlayVisual = true)
    {
        if (controller == null)
        {
            return;
        }

        _match = controller;
        (int width, int height, System.Numerics.Vector2 origin) = SimulationFog.GridFor(controller.MapSize.ToNumerics());
        _gridWidth = width;
        _gridHeight = height;
        _cellSize = SimulationFog.CellSize;
        _arenaOrigin = origin.ToGodot();
        _arenaSize = new Vector2(_gridWidth * _cellSize, _gridHeight * _cellSize);

        _playerGrid = new VisibilityState[_gridWidth * _gridHeight];
        _textureBytes = new byte[_gridWidth * _gridHeight];
        _hasUploadedTexture = false;
        _textureUploadPending = false;
        _visualVersion++;
        IsFullMapRevealEnabled = false;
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

    /// <summary>Debug: the local Team has explored the whole Map and found every Deposit, through a debug order a Replay records.</summary>
    public void ExploreWholeMap()
    {
        if (MatchFog == null || _isLanMatch || _match == null || !IsPlaying(LocalViewerSide))
        {
            return;
        }

        _match.GiveDebugOrder(MatchOrder.DebugExploreMap(LocalViewerSide));
        Redraw();
    }

    public void ToggleFullMapReveal()
    {
        if (!_initialized || _isLanMatch)
        {
            return;
        }

        IsFullMapRevealEnabled = !IsFullMapRevealEnabled;

        // The local viewer watches as a spectator while the map is revealed: the views follow.
        RefreshVisibility();
    }

    /// <summary>
    /// Redraws the fog after a change made between ticks (staging, a test's set-up): a match that
    /// runs here takes a new view first; a LAN Guest's view is the one the Host last sent.
    /// </summary>
    public void RefreshVisibility()
    {
        if (!_initialized || _match == null)
        {
            return;
        }

        _match.RefreshViewBetweenTicks();
        Redraw();
    }

    /// <summary>Redraws the fog texture, the Deposits and which Units and buildings show from the last view.</summary>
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
        DrawViewGrid();

        IReadOnlyList<Deposit> deposits = _match.Deposits;
        for (int i = 0; i < deposits.Count; i++)
        {
            Deposit deposit = deposits[i];
            if (deposit == null || !GodotObject.IsInstanceValid(deposit) || deposit.IsShownDepleted)
            {
                continue;
            }

            ShowDeposit(deposit, GetDepositPlayerVisibility(deposit), IsFullMapRevealEnabled);
        }

        foreach (SideId side in _match.Owners)
        {
            ApplyPlayerEntityVisibility(side, alwaysVisible: _match.AreAllies(side, localSide));
        }

        UploadFogTexture();
    }

    private void ShowDeposit(Deposit deposit, VisibilityState state, bool reveal) => deposit.SetPlayerVisibility(
        state, reveal, View is MatchView view && _match?.Definitions is { } definitions && DepositSites.IsBuiltOver(view, definitions, deposit.Good, GetWorldPosition(deposit).ToNumerics()));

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

    /// <summary>Draws the last view's Team fog into the rendered grid: all of it seen when the match has no fog.</summary>
    private void DrawViewGrid()
    {
        if (_playerGrid == null)
        {
            return;
        }

        MatchView? view = View;
        if (view == null)
        {
            System.Array.Fill(_playerGrid, VisibilityState.Unexplored);
            return;
        }

        if (view.Fog is not TeamFog fog)
        {
            System.Array.Fill(_playerGrid, VisibilityState.Visible);
            return;
        }

        IReadOnlyList<VisibilityState> cells = fog.Cells;
        for (int i = 0; i < _playerGrid.Length && i < cells.Count; i++)
        {
            _playerGrid[i] = cells[i];
        }
    }

    /// <summary>Draws into the rendered grid the best of what the Teams of <paramref name="sides"/> have of each cell (a Spectator's view).</summary>
    private void ComposeGrid(IReadOnlyList<SideId> sides)
    {
        if (_playerGrid == null)
        {
            return;
        }

        System.Array.Fill(_playerGrid, VisibilityState.Unexplored);
        if (MatchFog is { Enabled: false })
        {
            System.Array.Fill(_playerGrid, VisibilityState.Visible);
            return;
        }

        HashSet<TeamFog> drawn = new();
        for (int s = 0; s < sides.Count; s++)
        {
            TeamFog? team = SpectatedTeamFog(sides[s]);
            if (team == null || !drawn.Add(team))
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

    /// <summary>
    /// The fog of <paramref name="side"/>'s Team for a Spectator's view: the match's when it runs
    /// here, else (a LAN Guest) worked out from the views the Host sent; null when none is known.
    /// </summary>
    private TeamFog? SpectatedTeamFog(SideId side)
    {
        if (MatchFog is SimulationFog fog)
        {
            return IsPlaying(side) ? fog.TeamOf(side) : null;
        }

        return _match?.GuestTeamFogOf(side);
    }

    private void ApplyPlayerEntityVisibility(SideId side, bool alwaysVisible)
    {
        if (_match == null)
        {
            return;
        }

        SideId localSide = LocalViewerSide;
        IReadOnlyList<Unit> units = _match.GetUnits(side);
        for (int i = 0; i < units.Count; i++)
        {
            Unit r = units[i];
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

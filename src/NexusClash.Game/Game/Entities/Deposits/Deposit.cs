using System;
using Godot;
using NexusClash.Data;
using NexusClash.Entities.Deposits.Growth;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation;
using NexusClash.Simulation.Fog;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Views;
using NexusClash.Simulation.Goods;
using NexusClash.Systems.Goods;
using NexusClash.World;
using SimulationMatch = NexusClash.Simulation.Matches.Match;

namespace NexusClash.Entities.Deposits;

/// <summary>
/// The view of one Deposit, which shrinks as Workers extract it. It is no node, as a Map may have thousands:
/// <see cref="DepositBatches"/> draws them all, and says which one is under the cursor. Its Yield lives in the
/// simulation's <see cref="SimulationMatch"/> under <see cref="Id"/>, but it shows what the local
/// viewer sees or remembers of it (<see cref="ShowView"/>), so one that grows or comes back out of sight
/// gives nothing away. A LAN Guest's Deposit has no match behind it and knows only what the Host sends.
/// </summary>
public sealed class Deposit : ICastTarget
{
    /// <summary>How large one is drawn that has nothing left, as a share of a full one.</summary>
    private const float EmptyScale = 0.55f;

    private readonly DepositLook _look;
    private Vector3 _position;
    private float _yaw;
    private int _variant;
    private float _appearanceScale = 1f;
    private Transform3D _place;

    // What the view last drew (or, unbound, was made with or shown from a LAN Guest's match view); the match holds the real Yield.
    private DefinitionId _good;
    private int _maxYield;
    private int _remainingYield;
    private bool _isGone;
    private SimulationMatch? _match;
    private EntityId _id;
    private VisibilityState _playerVisibility = VisibilityState.Visible;
    private bool _revealToPlayer;
    private bool _isBuiltOver;
    private DepositYouth _youth;
    private Material? _mark;
    private Material? _outline;

    private Deposit(DefinitionId good, GoodDefinition definition, DepositLook look, int totalYield)
    {
        _good = good;
        Definition = definition;
        _look = look;
        FootprintSize = look.Footprint;
        _maxYield = Mathf.Max(1, totalYield);
        _remainingYield = _maxYield;
        Redraw();
    }

    public GoodDefinition Definition { get; }

    /// <summary>True for a piece of what covers the Maps of the Environment, not a Deposit of a Cluster, one of a special place or one that was planted.</summary>
    public bool IsPartOfFill { get; internal init; }

    /// <summary>True for a piece that is drawn as part of one mass (<see cref="World.Masses.MassView"/>), not by itself.</summary>
    public bool IsPartOfMass { get; internal init; }

    /// <summary>The Deposit's entity id in the match, or none for one that no match holds.</summary>
    public EntityId Id => _id;

    /// <summary>True when a match holds this Deposit's Yield.</summary>
    public bool IsBound => _match != null;

    public DefinitionId Good => State?.Good ?? _good;
    public int MaxYield => State?.MaxYield ?? _maxYield;
    public int RemainingYield => State?.RemainingYield ?? _remainingYield;

    /// <summary>True once nothing of it stands any more. A piece of a fill that gives nothing stands with a Yield of 0.</summary>
    public bool IsDepleted => State?.IsDepleted ?? _isGone;
    public Vector2 FootprintSize { get; private set; }
    public VisibilityState PlayerVisibility => _playerVisibility;
    public bool IsDiscoveredByPlayer => _playerVisibility != VisibilityState.Unexplored;

    /// <summary>True when the local viewer sees or remembers it empty, whatever has become of it since.</summary>
    public bool IsShownDepleted => _isGone;

    /// <summary>True while it is drawn. Only then can it be clicked: a tree nobody has found yet would give itself away.</summary>
    public bool IsRenderedForPlayer => !IsShownDepleted && !_isBuiltOver && (_revealToPlayer || IsDiscoveredByPlayer);

    /// <summary>The middle of its footprint, on the ground.</summary>
    public Vector3 GlobalPosition
    {
        get => _position;
        set
        {
            _position = value;
            Redraw();
        }
    }

    /// <summary>How high it stands as it is drawn now, in metres; 0 while it isn't.</summary>
    public float DrawnHeight => IsRenderedForPlayer ? (_place * Shape.Bounds).End.Y - _position.Y : 0f;

    /// <summary>The step of its growth it is drawn as.</summary>
    public TreeStep GrowthStep { get; private set; }

    /// <summary>Drawn round it, as over a tree that keeps the Storm off somebody; null for none.</summary>
    public Material? Outline
    {
        get => _outline;
        set
        {
            _outline = value;
            Batches?.Show(this);
        }
    }

    /// <summary>Drawn over it while the player picks what to clear, in place of its <see cref="Outline"/>; null for none.</summary>
    public Material? Mark
    {
        get => _mark;
        set
        {
            _mark = value;
            Batches?.Show(this);
        }
    }

    /// <summary>What it is drawn as now.</summary>
    internal DepositShape Shape => _look.ShapeOf(_variant, GrowthStep);

    /// <summary>Where <see cref="Shape"/> stands, how it is turned and how large it is.</summary>
    internal Transform3D Place => _place;

    /// <summary>The room at its foot that a click takes for it, for its position.</summary>
    internal Aabb Foot
    {
        get
        {
            Aabb foot = _look.FootOf(FootprintSize);
            return new Aabb(_position + foot.Position, foot.Size);
        }
    }

    /// <summary>What a pit that fell in on it left; null when none has.</summary>
    internal PackedScene? FallenIn => _youth == DepositYouth.FallenIn ? _look.FallenIn : null;

    /// <summary>What draws it; null while nothing does.</summary>
    internal DepositBatches? Batches { get; set; }

    private DepositState? State => _match != null && _match.TryGetDeposit(_id, out DepositState state) ? state : null;

    public static GoodDefinition GetGoodDefinition(DefinitionId good) =>
        GoodCatalog.GetDefinition(good) ?? throw new InvalidOperationException($"Missing GoodDefinition for {good}.");

    /// <summary>Makes a Deposit that no match holds yet and nothing draws, as its Good's definition has it.</summary>
    public static Deposit Create(DefinitionId good) => Create(good, GetGoodDefinition(good));

    public static Deposit Create(DefinitionId good, GoodDefinition definition)
    {
        ArgumentNullException.ThrowIfNull(definition);
        return Create(good, definition, definition.DepositYield);
    }

    /// <summary>Makes one holding <paramref name="totalYield"/>, such as the Deposit yield Match setting scaled it to; <paramref name="scene"/> replaces the Good's own.</summary>
    public static Deposit Create(DefinitionId good, GoodDefinition definition, int totalYield, PackedScene? scene = null) =>
        Create(good, definition, DepositLook.Of(SceneOf(good, definition, scene)), totalYield);

    internal static Deposit Create(DefinitionId good, GoodDefinition definition, DepositLook look, int totalYield, bool isPartOfFill = false, bool isPartOfMass = false) =>
        new(good, definition, look, totalYield) { IsPartOfFill = isPartOfFill, IsPartOfMass = isPartOfMass };

    /// <summary>What a Deposit of <paramref name="good"/> looks like: <paramref name="scene"/>, or its own.</summary>
    internal static PackedScene SceneOf(DefinitionId good, GoodDefinition definition, PackedScene? scene) =>
        scene ?? definition.DepositScene ?? throw new InvalidOperationException($"Missing DepositScene on GoodDefinition for {good}.");

    internal void SetAppearance(float yawDegrees, float scaleMultiplier)
    {
        _yaw = Mathf.DegToRad(yawDegrees);
        _appearanceScale = Mathf.Clamp(scaleMultiplier, 0.75f, 1.25f);
        _variant = _look.VariantAt(yawDegrees);
        Redraw();
    }

    /// <summary>Makes this a LAN Guest's view of the Host's Deposit, as no match runs behind it.</summary>
    internal void BecomeRemoteView(DepositView view)
    {
        _id = view.Id;
        _maxYield = view.MaxYield;
        FootprintSize = view.Footprint.ToGodot();
        ShowView(view);
        Redraw();
    }

    /// <summary>Makes this the view of Deposit <paramref name="id"/> of <paramref name="match"/>.</summary>
    internal void Bind(SimulationMatch match, EntityId id)
    {
        _match = match;
        _id = id;
        if (State is { } state)
        {
            FootprintSize = state.Footprint.ToGodot();
        }

        SyncView();
        Redraw();
    }

    /// <summary>
    /// Redraws the Deposit from the match: its size, and out of sight once depleted (or back, once it has grown back or a restore refilled it).
    /// The match owns its navmesh footprint.
    /// </summary>
    internal void SyncView()
    {
        if (State is not { } state)
        {
            return;
        }

        _good = state.Good;
        _maxYield = state.MaxYield;
        ShowYield(state.RemainingYield, state.Youth, state.IsDepleted);
    }

    /// <summary>Shows the Yield the local viewer sees or remembers.</summary>
    internal void ShowView(DepositView view) => ShowYield(Mathf.Clamp(view.Yield, 0, _maxYield), view.Youth, view.IsDepleted);

    private void ShowYield(int remaining, DepositYouth youth, bool isGone)
    {
        if (_remainingYield != remaining || _youth != youth || _isGone != isGone)
        {
            (_remainingYield, _youth, _isGone) = (remaining, youth, isGone);
            Redraw();
        }
    }

    /// <param name="state">What the player's Team sees of its spot.</param>
    /// <param name="reveal">True to draw it even where that is nothing.</param>
    /// <param name="isBuiltOver">True to leave it out, as a building stands on it and would have it stick out of the roof.</param>
    public void SetPlayerVisibility(VisibilityState state, bool reveal = false, bool isBuiltOver = false)
    {
        if (_playerVisibility != state || _revealToPlayer != reveal || _isBuiltOver != isBuiltOver)
        {
            (_playerVisibility, _revealToPlayer, _isBuiltOver) = (state, reveal, isBuiltOver);
            Batches?.Show(this);
        }
    }

    public Vector3 GetClosestEdgePoint(Vector3 fromWorldPosition)
    {
        Vector2 half = FootprintSize * 0.5f;
        return new Vector3(
            Mathf.Clamp(fromWorldPosition.X, _position.X - half.X, _position.X + half.X),
            _position.Y,
            Mathf.Clamp(fromWorldPosition.Z, _position.Z - half.Y, _position.Z + half.Y));
    }

    /// <summary>Works out what it looks like now, and has that drawn.</summary>
    private void Redraw()
    {
        GrowthStep = !_look.GrowsUp(_variant) || _youth is not (DepositYouth.Regrown or DepositYouth.Planted) ? TreeStep.Grown
            : _remainingYield >= _maxYield * _look.GrowthSteps.Y ? TreeStep.HalfGrown
            : _remainingYield >= _maxYield * _look.GrowthSteps.X ? TreeStep.Young
            : _youth == DepositYouth.Planted ? TreeStep.SaplingPlanted : TreeStep.Sapling;

        // A young one has a model for each step instead, and what gives nothing has nothing to lose.
        float left = GrowthStep != TreeStep.Grown || _maxYield <= 0 ? 1f : Mathf.Lerp(EmptyScale, 1f, Mathf.Clamp(_remainingYield / (float)_maxYield, 0f, 1f));
        float scale = _look.ScaleOf(_variant, GrowthStep, FootprintSize) * _appearanceScale * left;
        _place = new Transform3D(new Basis(Vector3.Up, _yaw).Scaled(Vector3.One * scale), _position);
        Batches?.Show(this);
    }
}

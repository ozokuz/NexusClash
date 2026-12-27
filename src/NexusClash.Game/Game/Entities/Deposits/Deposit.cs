using System;
using System.Linq;
using Godot;
using NexusClash.Data;
using NexusClash.Entities.Deposits.Growth;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation;
using NexusClash.Simulation.Fog;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Views;
using NexusClash.Systems.FogOfWar;
using NexusClash.Simulation.Goods;
using NexusClash.Systems.Goods;
using NexusClash.World;
using SimulationMatch = NexusClash.Simulation.Matches.Match;

namespace NexusClash.Entities.Deposits;

/// <summary>
/// The view of one Deposit: a visual that shrinks as Workers extract it. Its Yield lives in the
/// simulation's <see cref="SimulationMatch"/> under <see cref="Id"/>, but the node draws what the local
/// viewer sees or remembers of it (<see cref="ShowView"/>), so one that grows or comes back out of sight
/// gives nothing away. A LAN Guest's Deposit has no match behind it and knows only what the Host sends.
/// </summary>
public sealed partial class Deposit : Node3D
{
    // The footprint the Deposit art was modelled for; the prop scales with the real footprint.
    private const float ArtFootprint = 1.3f;

    [Export] private Vector2 _footprintSize;
    [Export] public GoodDefinition? Definition { get; set; }
    [Export] private Node3D _visualRoot = null!;
    [Export] private Node3D _prop = null!;
    [Export] private StaticBody3D _hitBody = null!;
    [Export] private CollisionShape3D _hitShape = null!;

    /// <summary>What it looks like while it is young, as children to take one of; none for a Good that doesn't grow up.</summary>
    [Export] private PackedScene? _growth;

    /// <summary>From how much of its Yield on a young one looks like the second and the third step, not like a sapling.</summary>
    [Export] private Vector2 _growthSteps = new(0.17f, 0.25f);

    /// <summary>The model in the prop that <see cref="_otherModels"/> replace; only a scene that has those needs it.</summary>
    [Export] private Node3D? _model;

    /// <summary>Models to take the place of <see cref="_model"/>, at its size, so that trees next to each other differ; none to keep that one.</summary>
    [Export] private PackedScene[] _otherModels = [];

    /// <summary>What each of <see cref="_otherModels"/> looks like while it is young, in place of <see cref="_growth"/>; none to keep that one.</summary>
    [Export] private PackedScene[] _otherGrowths = [];

    /// <summary>What stays where a Deep Pit fell in on it.</summary>
    [Export] private PackedScene? _fallenIn;

    // What the view last drew (or, unbound, was configured with or shown from a LAN Guest's match view); the match holds the real Yield.
    private DefinitionId _good;
    private int _maxYield;
    private int _remainingYield;
    private SimulationMatch? _match;
    private EntityId _id;
    private VisibilityState _playerVisibility = VisibilityState.Visible;
    private bool _revealToPlayer;
    private bool _isBuiltOver;
    private bool _visibilityInitialized;
    private uint _liveCollisionLayer = 1;
    private uint _liveCollisionMask = 1;
    private float _appearanceScale = 1f;
    private DepositYouth _youth;
    private Node3D? _youngLook;
    private Node3D? _fallenLook;
    private Material? _outline;

    public event Action<Deposit>? Changed;
    public event Action<Deposit>? Depleted;

    /// <summary>The Deposit's entity id in the match, or none for a Deposit no match holds (a LAN Guest's).</summary>
    public EntityId Id => _id;

    /// <summary>True when a match holds this Deposit's Yield.</summary>
    public bool IsBound => _match != null;

    public DefinitionId Good => State?.Good ?? _good;
    public int MaxYield => State?.MaxYield ?? _maxYield;
    public int RemainingYield => State?.RemainingYield ?? _remainingYield;
    public bool IsDepleted => RemainingYield <= 0;
    public Vector2 FootprintSize => _footprintSize;
    public StaticBody3D? HitBody => _hitBody;
    public VisibilityState PlayerVisibility => _playerVisibility;
    public bool IsDiscoveredByPlayer => _playerVisibility != VisibilityState.Unexplored;

    /// <summary>True when the local viewer sees or remembers it empty, whatever has become of it since.</summary>
    public bool IsShownDepleted => _remainingYield <= 0;

    public bool IsRenderedForPlayer => !IsShownDepleted && !_isBuiltOver && (_revealToPlayer || IsDiscoveredByPlayer);

    /// <summary>How high it stands as it is drawn now, in metres.</summary>
    public float DrawnHeight => _prop.FindChildren("*", nameof(MeshInstance3D), owned: false).Cast<MeshInstance3D>().Where(mesh => mesh.IsVisibleInTree())
        .Select(mesh => (mesh.GlobalTransform * mesh.GetAabb()).End.Y - GlobalPosition.Y).DefaultIfEmpty().Max();

    /// <summary>The step of its growth it is drawn as.</summary>
    public TreeStep GrowthStep { get; private set; }

    /// <summary>Drawn round it, as over a tree that keeps the Storm off somebody; null for none.</summary>
    public Material? Outline
    {
        get => _outline;
        set
        {
            _outline = value;
            ShowOutline();
        }
    }

    private DepositState? State => _match != null && _match.TryGetDeposit(_id, out DepositState state) ? state : null;

    public static GoodDefinition GetGoodDefinition(DefinitionId good)
    {
        return GoodCatalog.GetDefinition(good)
            ?? throw new InvalidOperationException($"Missing GoodDefinition for {good}.");
    }

    internal static DepositDefinition GetDefinition(DefinitionId good)
    {
        return GoodCatalog.GetDepositDefinition(good)
            ?? throw new InvalidOperationException($"Missing Deposit definition for {good}.");
    }

    public static Deposit Instantiate(DefinitionId good)
    {
        return Instantiate(good, GetGoodDefinition(good));
    }

    public static Deposit Instantiate(DefinitionId good, GoodDefinition definition)
    {
        return Instantiate(good, definition, definition.DepositYield);
    }

    /// <summary>Instances a Deposit holding <paramref name="totalYield"/>, such as the Deposit yield Match setting scaled it to; <paramref name="scene"/> replaces the Good's own.</summary>
    public static Deposit Instantiate(DefinitionId good, GoodDefinition definition, int totalYield, PackedScene? scene = null)
    {
        scene ??= definition.DepositScene;
        if (scene == null)
        {
            throw new InvalidOperationException($"Missing DepositScene on GoodDefinition for {good}.");
        }

        Deposit deposit = scene.Instantiate<Deposit>();
        deposit.Definition = definition;
        deposit.Configure(good, totalYield, deposit._footprintSize);
        return deposit;
    }

    internal static Deposit Instantiate(DefinitionId good, DepositDefinition definition)
    {
        Deposit deposit = definition.Scene.Instantiate<Deposit>();
        deposit.Definition = GoodCatalog.GetDefinition(good);
        deposit.Configure(good, definition);
        return deposit;
    }

    private void Configure(DefinitionId good, DepositDefinition definition)
    {
        Configure(good, definition.Yield, _footprintSize);
    }

    public void Configure(DefinitionId good, int totalYield, Vector2 footprint)
    {
        _good = good;
        _maxYield = Mathf.Max(1, totalYield);
        _remainingYield = _maxYield;
        _footprintSize = footprint;
        UpdatePropScale();
        UpdateVisualScale();
    }

    internal void SetAppearance(float yawDegrees, float scaleMultiplier)
    {
        _prop.RotationDegrees = new Vector3(0f, yawDegrees, 0f);
        _appearanceScale = Mathf.Clamp(scaleMultiplier, 0.75f, 1.25f);
        UpdatePropScale();
        if (_model is { } old && _otherModels.Length > 0)
        {
            // The turn is as good as luck, and every player draws the same one from the Map seed.
            Transform3D place = old.Transform;
            _prop.RemoveChild(old);
            old.Free();
            int kind = Mathf.PosMod((int)(yawDegrees * 10f), _otherModels.Length);
            _growth = kind < _otherGrowths.Length ? _otherGrowths[kind] : _growth;
            Node3D model = _otherModels[kind].Instantiate<Node3D>();
            model.Name = "Model";
            model.Transform = place;
            _prop.AddChild(model);
            _model = model;
        }
    }

    /// <summary>Sizes the prop to the footprint, times the per-Deposit appearance variation.</summary>
    private void UpdatePropScale()
    {
        if (_prop == null || !GodotObject.IsInstanceValid(_prop) || _footprintSize.X <= 0f)
        {
            return;
        }

        _prop.Scale = Vector3.One * (_footprintSize.X / ArtFootprint * _appearanceScale);
    }

    /// <summary>
    /// Makes this node a LAN Guest's view of the Host's Deposit: its hit box stays centred on the
    /// ground, as no match runs behind it.
    /// </summary>
    internal void BecomeRemoteView(DepositView view)
    {
        _hitBody.Position = Vector3.Zero;
        var shape = (BoxShape3D)_hitShape.Shape!;
        _hitShape.Shape = new BoxShape3D { Size = new Vector3(_footprintSize.X, shape.Size.Y, _footprintSize.Y) };
        Configure(_good, view.MaxYield, _footprintSize);
        ShowView(view);
    }

    /// <summary>Sets the entity id a LAN Guest's unbound Deposit view draws.</summary>
    internal void SetId(EntityId id)
    {
        _id = id;
    }

    /// <summary>Makes this node the view of Deposit <paramref name="id"/> of <paramref name="match"/>.</summary>
    internal void Bind(SimulationMatch match, EntityId id)
    {
        _match = match;
        _id = id;
        SyncView();
    }

    /// <summary>
    /// Redraws the Deposit from the match: its size, and taking it out of collisions and out of
    /// sight once depleted (or back, once it has grown back or a restore refilled it). The match owns its navmesh footprint.
    /// </summary>
    internal void SyncView()
    {
        DepositState? state = State;
        if (state == null)
        {
            return;
        }

        _good = state.Good;
        _maxYield = state.MaxYield;
        ShowYield(state.RemainingYield, state.Youth);
    }

    /// <summary>Shows the Yield the local viewer sees or remembers.</summary>
    internal void ShowView(DepositView view)
    {
        ShowYield(Mathf.Clamp(view.Yield, 0, _maxYield), view.Youth);
    }

    private void ShowYield(int remaining, DepositYouth youth)
    {
        if (_remainingYield == remaining && _youth == youth)
        {
            return;
        }

        bool wasDepleted = _remainingYield <= 0;
        (_remainingYield, _youth) = (remaining, youth);
        ShowGrowth();
        ShowFallenIn();
        UpdateVisualScale();
        bool depleted = _remainingYield <= 0;
        if (wasDepleted && !depleted)
        {
            ApplyDepletedState(depleted: false);
        }

        Changed?.Invoke(this);
        if (depleted && !wasDepleted)
        {
            HandleDepletion();
        }
    }

    /// <param name="state">What the player's Team sees of its spot.</param>
    /// <param name="reveal">True to draw it even where that is nothing.</param>
    /// <param name="isBuiltOver">True to leave it out, as a building stands on it and would have it stick out of the roof.</param>
    public void SetPlayerVisibility(VisibilityState state, bool reveal = false, bool isBuiltOver = false)
    {
        if (_visibilityInitialized && _playerVisibility == state && _revealToPlayer == reveal && _isBuiltOver == isBuiltOver)
        {
            return;
        }

        _visibilityInitialized = true;
        _playerVisibility = state;
        _revealToPlayer = reveal;
        _isBuiltOver = isBuiltOver;

        if (_visualRoot != null)
        {
            _visualRoot.Visible = IsRenderedForPlayer;
        }
    }

    public Vector3 GetClosestEdgePoint(Vector3 fromWorldPosition)
    {
        Vector3 center = IsInsideTree() ? GlobalPosition : Position;
        float halfX = _footprintSize.X * 0.5f;
        float halfZ = _footprintSize.Y * 0.5f;

        float clampedX = Mathf.Clamp(fromWorldPosition.X, center.X - halfX, center.X + halfX);
        float clampedZ = Mathf.Clamp(fromWorldPosition.Z, center.Z - halfZ, center.Z + halfZ);
        return new Vector3(clampedX, center.Y, clampedZ);
    }

    private void UpdateVisualScale()
    {
        if (_visualRoot == null || !GodotObject.IsInstanceValid(_visualRoot) || _maxYield <= 0)
        {
            return;
        }

        float ratio = Mathf.Clamp(_remainingYield / (float)_maxYield, 0f, 1f);
        float scale = _youngLook != null ? 1f : Mathf.Lerp(0.55f, 1f, ratio);
        _visualRoot.Scale = new Vector3(scale, scale, scale);
    }

    /// <summary>Puts the step of its growth in the place of the grown prop, while it is young.</summary>
    private void ShowGrowth()
    {
        TreeStep step = _growth == null || _youth is not (DepositYouth.Regrown or DepositYouth.Planted) ? TreeStep.Grown
            : _remainingYield >= _maxYield * _growthSteps.Y ? TreeStep.HalfGrown
            : _remainingYield >= _maxYield * _growthSteps.X ? TreeStep.Young
            : _youth == DepositYouth.Planted ? TreeStep.SaplingPlanted : TreeStep.Sapling;
        if (step == GrowthStep)
        {
            return;
        }

        GrowthStep = step;
        bool isYoung = step != TreeStep.Grown;
        _youngLook?.Free();
        _youngLook = null;
        foreach (Node3D part in _prop.GetChildren().OfType<Node3D>())
        {
            part.Visible = !isYoung;
        }

        if (isYoung)
        {
            TreeGrowth library = _growth!.Instantiate<TreeGrowth>();
            _youngLook = library.Take(step);
            library.Free();
            _youngLook.Transform = Transform3D.Identity;
            _prop.AddChild(_youngLook);
        }

        ShowOutline();
    }

    /// <summary>Leaves a hole where a pit fell in. It hangs beside the Deposit, which is out of sight as nothing is left of it.</summary>
    private void ShowFallenIn()
    {
        bool hasFallen = _youth == DepositYouth.FallenIn;
        if (hasFallen && _fallenLook == null && _fallenIn != null && GetParent() is Node parent)
        {
            _fallenLook = _fallenIn.Instantiate<Node3D>();
            _fallenLook.Position = Position;
            parent.AddChild(_fallenLook);
        }

        if (_fallenLook != null)
        {
            _fallenLook.Visible = hasFallen;
        }
    }

    private void ShowOutline()
    {
        foreach (MeshInstance3D mesh in _prop.FindChildren("*", nameof(MeshInstance3D), owned: false).Cast<MeshInstance3D>())
        {
            mesh.MaterialOverlay = _outline;
        }
    }

    private void HandleDepletion()
    {
        ApplyDepletedState(depleted: true);
        Depleted?.Invoke(this);
    }

    /// <summary>
    /// Takes a depleted Deposit out of collisions and out of sight, or puts one that grew back (or
    /// a restored keyframe refilled) back.
    /// </summary>
    private void ApplyDepletedState(bool depleted)
    {
        StaticBody3D? body = HitBody;
        if (body != null && GodotObject.IsInstanceValid(body))
        {
            if (depleted && body.CollisionLayer != 0)
            {
                _liveCollisionLayer = body.CollisionLayer;
                _liveCollisionMask = body.CollisionMask;
            }

            body.CollisionLayer = depleted ? 0 : _liveCollisionLayer;
            body.CollisionMask = depleted ? 0 : _liveCollisionMask;
        }

        if (_visualRoot != null && GodotObject.IsInstanceValid(_visualRoot))
        {
            _visualRoot.Visible = !depleted && IsRenderedForPlayer;
        }

        Visible = !depleted;
    }
}

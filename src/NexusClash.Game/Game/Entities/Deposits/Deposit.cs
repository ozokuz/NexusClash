using System;
using Godot;
using NexusClash.Data;
using NexusClash.Simulation;
using NexusClash.Simulation.Matches;
using NexusClash.Systems.FogOfWar;
using NexusClash.Systems.Goods;
using NexusClash.World;
using SimulationMatch = NexusClash.Simulation.Matches.Match;

namespace NexusClash.Entities.Deposits;

/// <summary>
/// The view of one Deposit: a visual that shrinks as Workers extract it. Its Yield lives in the
/// simulation's <see cref="SimulationMatch"/> under <see cref="Id"/>; the node reads it from there
/// and redraws in <see cref="SyncView"/>. A LAN Guest's Deposit has no match behind it and draws
/// the Yield the Host sends instead.
/// </summary>
public sealed partial class Deposit : Node3D
{
    [Export] private Vector2 _footprintSize;
    [Export] public GoodDefinition? Definition { get; set; }
    [Export] private Node3D _visualRoot = null!;
    [Export] private Node3D _prop = null!;
    [Export] private StaticBody3D _hitBody = null!;
    [Export] private CollisionShape3D _hitShape = null!;
    [Export] private NavigationObstacle3D? _navObstacle;

    // What the view last drew (or, unbound, was configured or replicated with); the match holds the real Yield.
    private RawResourceType _resourceType;
    private int _maxYield;
    private int _remainingYield;
    private SimulationMatch? _match;
    private EntityId _id;
    private int _netId;
    private VisibilityState _playerVisibility = VisibilityState.Visible;
    private bool _revealToPlayer;
    private bool _visibilityInitialized;
    private uint _liveCollisionLayer = 1;
    private uint _liveCollisionMask = 1;

    public event Action<Deposit>? Changed;
    public event Action<Deposit>? Depleted;

    public int NetId => _netId;

    /// <summary>The Deposit's entity id in the match, or none for a Deposit no match holds (a LAN Guest's).</summary>
    public EntityId Id => _id;

    /// <summary>True when a match holds this Deposit's Yield.</summary>
    public bool IsBound => _match != null;

    public RawResourceType ResourceType => State?.Good ?? _resourceType;
    public int MaxYield => State?.MaxYield ?? _maxYield;
    public int RemainingYield => State?.RemainingYield ?? _remainingYield;
    public bool IsDepleted => RemainingYield <= 0;
    public Vector2 FootprintSize => _footprintSize;
    public StaticBody3D? HitBody => _hitBody;
    public NavigationObstacle3D? NavObstacle => _navObstacle;
    public VisibilityState PlayerVisibility => _playerVisibility;
    public bool IsDiscoveredByPlayer => _playerVisibility != VisibilityState.Unexplored;
    public bool IsRenderedForPlayer => !IsDepleted && (_revealToPlayer || IsDiscoveredByPlayer);

    private DepositState? State => _match != null && _match.TryGetDeposit(_id, out DepositState state) ? state : null;

    public static GoodDefinition GetGoodDefinition(RawResourceType type)
    {
        return GoodCatalog.GetDefinition(type.ToGoodType())
            ?? throw new InvalidOperationException($"Missing GoodDefinition for {type}.");
    }

    internal static DepositDefinition GetDefinition(RawResourceType type)
    {
        return GoodCatalog.GetDepositDefinition(type.ToGoodType())
            ?? throw new InvalidOperationException($"Missing Deposit definition for {type}.");
    }

    public static Deposit Instantiate(RawResourceType type)
    {
        return Instantiate(type, GetGoodDefinition(type));
    }

    public static Deposit Instantiate(RawResourceType type, GoodDefinition definition)
    {
        return Instantiate(type, definition, definition.DepositYield);
    }

    /// <summary>Instances a Deposit holding <paramref name="totalYield"/>, such as the Deposit yield Match setting scaled it to.</summary>
    public static Deposit Instantiate(RawResourceType type, GoodDefinition definition, int totalYield)
    {
        if (definition.DepositScene == null)
        {
            throw new InvalidOperationException($"Missing DepositScene on GoodDefinition for {type}.");
        }

        Deposit deposit = definition.DepositScene.Instantiate<Deposit>();
        deposit.Definition = definition;
        deposit.Configure(type, totalYield, deposit._footprintSize);
        return deposit;
    }

    internal static Deposit Instantiate(RawResourceType type, DepositDefinition definition)
    {
        Deposit deposit = definition.Scene.Instantiate<Deposit>();
        deposit.Definition = GoodCatalog.GetDefinition(type.ToGoodType());
        deposit.Configure(type, definition);
        return deposit;
    }

    private void Configure(RawResourceType type, DepositDefinition definition)
    {
        Configure(type, definition.Yield, _footprintSize);
    }

    public void Configure(RawResourceType type, int totalYield, Vector2 footprint)
    {
        _resourceType = type;
        _maxYield = Mathf.Max(1, totalYield);
        _remainingYield = _maxYield;
        _footprintSize = footprint;
        UpdateVisualScale();
    }

    internal void SetAppearance(float yawDegrees, float scaleMultiplier)
    {
        _prop.RotationDegrees = new Vector3(0f, yawDegrees, 0f);
        _prop.Scale = Vector3.One * Mathf.Clamp(scaleMultiplier, 0.75f, 1.25f);
    }

    internal void ConfigureProxy(int replicatedMax, Vector2 footprint)
    {
        // Guest Deposits kept their hit box centered on the ground and did not carve navigation.
        if (_navObstacle != null && GodotObject.IsInstanceValid(_navObstacle))
        {
            _navObstacle.Free();
        }
        _navObstacle = null;
        _hitBody.Position = Vector3.Zero;
        var shape = (BoxShape3D)_hitShape.Shape!;
        _hitShape.Shape = new BoxShape3D { Size = new Vector3(footprint.X, shape.Size.Y, footprint.Y) };
        Configure(_resourceType, replicatedMax, footprint);
    }

    internal void SetNetId(int id)
    {
        _netId = id;
    }

    /// <summary>Makes this node the view of Deposit <paramref name="id"/> of <paramref name="match"/>; its NetId becomes the id.</summary>
    internal void Bind(SimulationMatch match, EntityId id)
    {
        _match = match;
        _id = id;
        _netId = id.Value;
        SyncView();
    }

    /// <summary>
    /// Redraws the Deposit from the match: its size, and taking it off the navigation mesh, out of
    /// collisions and out of sight once depleted (or back, after a restore refilled it).
    /// </summary>
    internal void SyncView()
    {
        DepositState? state = State;
        if (state == null)
        {
            return;
        }

        _resourceType = state.Good;
        _maxYield = state.MaxYield;
        ShowYield(state.RemainingYield);
    }

    internal void ApplyReplicatedYield(int replicatedRemaining)
    {
        ShowYield(Mathf.Clamp(replicatedRemaining, 0, _maxYield));
    }

    /// <summary>
    /// Takes up to <paramref name="requestedAmount"/> Yield out of the Deposit in the match and
    /// redraws it; returns how much came out (none when no match holds the Deposit).
    /// </summary>
    public int Extract(int requestedAmount)
    {
        if (_match == null)
        {
            return 0;
        }

        int extracted = _match.ExtractFromDeposit(_id, requestedAmount);
        SyncView();
        return extracted;
    }

    private void ShowYield(int remaining)
    {
        if (_remainingYield == remaining)
        {
            return;
        }

        bool wasDepleted = _remainingYield <= 0;
        _remainingYield = remaining;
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

    public void SetPlayerVisibility(VisibilityState state, bool reveal = false)
    {
        if (_visibilityInitialized && _playerVisibility == state && _revealToPlayer == reveal)
        {
            return;
        }

        _visibilityInitialized = true;
        _playerVisibility = state;
        _revealToPlayer = reveal;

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
        float scale = Mathf.Lerp(0.55f, 1f, ratio);
        _visualRoot.Scale = new Vector3(scale, scale, scale);
    }

    private void HandleDepletion()
    {
        ApplyDepletedState(depleted: true);
        Depleted?.Invoke(this);
    }

    /// <summary>
    /// Takes a depleted Deposit off the navigation mesh, out of collisions and out of sight, or
    /// puts a refilled one (a restored keyframe) back.
    /// </summary>
    private void ApplyDepletedState(bool depleted)
    {
        NavigationObstacle3D? obs = NavObstacle;
        if (obs != null && GodotObject.IsInstanceValid(obs))
        {
            obs.CarveNavigationMesh = !depleted;
            obs.AffectNavigationMesh = !depleted;
            if (depleted && obs.IsInGroup(ArenaBuilder.NavSourceGroup))
            {
                obs.RemoveFromGroup(ArenaBuilder.NavSourceGroup);
            }
            else if (!depleted && !obs.IsInGroup(ArenaBuilder.NavSourceGroup))
            {
                obs.AddToGroup(ArenaBuilder.NavSourceGroup);
            }
        }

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

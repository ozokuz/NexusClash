using System;
using Godot;
using NexusClash.Data;
using NexusClash.Simulation;
using NexusClash.Systems.FogOfWar;
using NexusClash.Systems.Goods;
using NexusClash.World;

namespace NexusClash.Entities.Deposits;

/// <summary>A finite source of one Raw resource, with a visual that shrinks as Workers extract it.</summary>
public sealed partial class Deposit : Node3D
{
    [Export] private Vector2 _footprintSize;
    [Export] public GoodDefinition? Definition { get; set; }
    [Export] private Node3D _visualRoot = null!;
    [Export] private Node3D _prop = null!;
    [Export] private StaticBody3D _hitBody = null!;
    [Export] private CollisionShape3D _hitShape = null!;
    [Export] private NavigationObstacle3D? _navObstacle;

    private RawResourceType _resourceType;
    private int _maxYield;
    private int _remainingYield;
    private int _netId;
    private VisibilityState _playerVisibility = VisibilityState.Visible;
    private bool _revealToPlayer;
    private bool _visibilityInitialized;
    private uint _liveCollisionLayer = 1;
    private uint _liveCollisionMask = 1;

    public event Action<Deposit>? Changed;
    public event Action<Deposit>? Depleted;

    public int NetId => _netId;
    public RawResourceType ResourceType => _resourceType;
    public int MaxYield => _maxYield;
    public int RemainingYield => _remainingYield;
    public bool IsDepleted => _remainingYield <= 0;
    public Vector2 FootprintSize => _footprintSize;
    public StaticBody3D? HitBody => _hitBody;
    public NavigationObstacle3D? NavObstacle => _navObstacle;
    public VisibilityState PlayerVisibility => _playerVisibility;
    public bool IsDiscoveredByPlayer => _playerVisibility != VisibilityState.Unexplored;
    public bool IsRenderedForPlayer => !IsDepleted && (_revealToPlayer || IsDiscoveredByPlayer);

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

    internal void ApplyReplicatedYield(int replicatedRemaining)
    {
        int clamped = Mathf.Clamp(replicatedRemaining, 0, _maxYield);
        if (_remainingYield == clamped)
        {
            return;
        }

        _remainingYield = clamped;
        UpdateVisualScale();
        Changed?.Invoke(this);

        if (_remainingYield <= 0)
        {
            HandleDepletion();
        }
    }

    public int Extract(int requestedAmount)
    {
        if (requestedAmount <= 0 || _remainingYield <= 0)
        {
            return 0;
        }

        int extracted = Mathf.Min(requestedAmount, _remainingYield);
        _remainingYield -= extracted;

        UpdateVisualScale();
        Changed?.Invoke(this);

        if (_remainingYield <= 0)
        {
            HandleDepletion();
        }

        return extracted;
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

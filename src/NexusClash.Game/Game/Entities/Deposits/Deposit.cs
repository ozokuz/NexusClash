using System;
using Godot;
using NexusClash.Data;
using NexusClash.Systems.FogOfWar;
using NexusClash.Systems.Goods;
using NexusClash.World;

namespace NexusClash.Entities.Deposits;

/// <summary>A finite source of one Raw resource, with a visual that shrinks as Workers extract it.</summary>
public sealed partial class Deposit : Node3D
{
    [Export] private Vector2 footprintSize;
    [Export] public GoodDefinition? Definition { get; set; }
    [Export] private Node3D visualRoot = null!;
    [Export] private Node3D prop = null!;
    [Export] private StaticBody3D hitBody = null!;
    [Export] private CollisionShape3D hitShape = null!;
    [Export] private NavigationObstacle3D? navObstacle;

    private RawResourceType resourceType;
    private int maxYield;
    private int remainingYield;
    private int netId;
    private VisibilityState playerVisibility = VisibilityState.Visible;
    private bool revealToPlayer;
    private bool visibilityInitialized;
    private uint liveCollisionLayer = 1;
    private uint liveCollisionMask = 1;

    public event Action<Deposit>? Changed;
    public event Action<Deposit>? Depleted;

    public int NetId => netId;
    public RawResourceType ResourceType => resourceType;
    public int MaxYield => maxYield;
    public int RemainingYield => remainingYield;
    public bool IsDepleted => remainingYield <= 0;
    public Vector2 FootprintSize => footprintSize;
    public StaticBody3D? HitBody => hitBody;
    public NavigationObstacle3D? NavObstacle => navObstacle;
    public VisibilityState PlayerVisibility => playerVisibility;
    public bool IsDiscoveredByPlayer => playerVisibility != VisibilityState.Unexplored;
    public bool IsRenderedForPlayer => !IsDepleted && (revealToPlayer || IsDiscoveredByPlayer);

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
        deposit.Configure(type, totalYield, deposit.footprintSize);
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
        Configure(type, definition.Yield, footprintSize);
    }

    public void Configure(RawResourceType type, int totalYield, Vector2 footprint)
    {
        resourceType = type;
        maxYield = Mathf.Max(1, totalYield);
        remainingYield = maxYield;
        footprintSize = footprint;
        UpdateVisualScale();
    }

    internal void SetAppearance(float yawDegrees, float scaleMultiplier)
    {
        prop.RotationDegrees = new Vector3(0f, yawDegrees, 0f);
        prop.Scale = Vector3.One * Mathf.Clamp(scaleMultiplier, 0.75f, 1.25f);
    }

    internal void ConfigureProxy(int replicatedMax, Vector2 footprint)
    {
        // Guest Deposits kept their hit box centered on the ground and did not carve navigation.
        if (navObstacle != null && GodotObject.IsInstanceValid(navObstacle))
        {
            navObstacle.Free();
        }
        navObstacle = null;
        hitBody.Position = Vector3.Zero;
        var shape = (BoxShape3D)hitShape.Shape!;
        hitShape.Shape = new BoxShape3D { Size = new Vector3(footprint.X, shape.Size.Y, footprint.Y) };
        Configure(resourceType, replicatedMax, footprint);
    }

    internal void SetNetId(int id)
    {
        netId = id;
    }

    internal void ApplyReplicatedYield(int replicatedRemaining)
    {
        int clamped = Mathf.Clamp(replicatedRemaining, 0, maxYield);
        if (remainingYield == clamped)
        {
            return;
        }

        remainingYield = clamped;
        UpdateVisualScale();
        Changed?.Invoke(this);

        if (remainingYield <= 0)
        {
            HandleDepletion();
        }
    }

    public int Extract(int requestedAmount)
    {
        if (requestedAmount <= 0 || remainingYield <= 0)
        {
            return 0;
        }

        int extracted = Mathf.Min(requestedAmount, remainingYield);
        remainingYield -= extracted;

        UpdateVisualScale();
        Changed?.Invoke(this);

        if (remainingYield <= 0)
        {
            HandleDepletion();
        }

        return extracted;
    }

    public void SetPlayerVisibility(VisibilityState state, bool reveal = false)
    {
        if (visibilityInitialized && playerVisibility == state && revealToPlayer == reveal)
        {
            return;
        }

        visibilityInitialized = true;
        playerVisibility = state;
        revealToPlayer = reveal;

        if (visualRoot != null)
        {
            visualRoot.Visible = IsRenderedForPlayer;
        }
    }

    public Vector3 GetClosestEdgePoint(Vector3 fromWorldPosition)
    {
        Vector3 center = IsInsideTree() ? GlobalPosition : Position;
        float halfX = footprintSize.X * 0.5f;
        float halfZ = footprintSize.Y * 0.5f;

        float clampedX = Mathf.Clamp(fromWorldPosition.X, center.X - halfX, center.X + halfX);
        float clampedZ = Mathf.Clamp(fromWorldPosition.Z, center.Z - halfZ, center.Z + halfZ);
        return new Vector3(clampedX, center.Y, clampedZ);
    }

    private void UpdateVisualScale()
    {
        if (visualRoot == null || !GodotObject.IsInstanceValid(visualRoot) || maxYield <= 0)
        {
            return;
        }

        float ratio = Mathf.Clamp(remainingYield / (float)maxYield, 0f, 1f);
        float scale = Mathf.Lerp(0.55f, 1f, ratio);
        visualRoot.Scale = new Vector3(scale, scale, scale);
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
                liveCollisionLayer = body.CollisionLayer;
                liveCollisionMask = body.CollisionMask;
            }

            body.CollisionLayer = depleted ? 0 : liveCollisionLayer;
            body.CollisionMask = depleted ? 0 : liveCollisionMask;
        }

        if (visualRoot != null && GodotObject.IsInstanceValid(visualRoot))
        {
            visualRoot.Visible = !depleted && IsRenderedForPlayer;
        }

        Visible = !depleted;
    }
}

using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Navigation;

namespace NexusClash.Simulation.Economy;

/// <summary>
/// A stake in the ground: <see cref="Side"/> keeps this place for a building and spends a Claim on it. Everybody sees it, and Units
/// walk over it. From <see cref="ExpiresAt"/> on anyone may pull it out; until somebody does it stands and keeps its Claim.
/// </summary>
public sealed class StakeState
{
    private EntityId _id;
    private SideId _side;
    private DefinitionId _building;
    private Vector3 _position;
    private Vector2 _footprint;
    private long _expiresAt;

    internal StakeState()
    {
    }

    internal StakeState(EntityId id, SideId side, DefinitionId building, NavFootprint ground, long expiresAt)
    {
        _id = id;
        _side = side;
        _building = building;
        _position = ground.Center;
        _footprint = ground.Size;
        _expiresAt = expiresAt;
    }

    public EntityId Id => _id;

    public SideId Side => _side;

    /// <summary>What its Side meant to build here. It may build something else on the spot.</summary>
    public DefinitionId Building => _building;

    /// <summary>The middle of the place, on the ground.</summary>
    public Vector3 Position => _position;

    /// <summary>The ground it keeps, X by Z in metres.</summary>
    public Vector2 Footprint => _footprint;

    /// <summary>The first tick in which it is no longer its Side's alone.</summary>
    public long ExpiresAt => _expiresAt;

    /// <summary>Has it stay its Side's alone for a tick longer.</summary>
    internal void PutOff() => _expiresAt++;

    /// <summary>True when a footprint of these half-extents round <paramref name="center"/> would take some of its ground.</summary>
    internal bool Overlaps(Vector3 center, float halfX, float halfZ) => PlacementPreview.FootprintsOverlap(center, halfX, halfZ, _position, _footprint);

    internal void Walk(IStateWalker walker)
    {
        int id = _id.Value;
        int side = (int)_side;
        Vector3 footprint = new(_footprint.X, 0f, _footprint.Y);
        walker.Walk(ref id);
        walker.Walk(ref side);
        walker.Walk(ref _building);
        walker.Walk(ref _position);
        walker.Walk(ref footprint);
        walker.Walk(ref _expiresAt);
        _id = new EntityId(id);
        _side = (SideId)side;
        _footprint = new Vector2(footprint.X, footprint.Z);
    }
}

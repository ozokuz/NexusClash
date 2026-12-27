using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Glades.Relics;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;

namespace NexusClash.Simulation.Glades;

/// <summary>
/// Something out of a Glade that somebody has to carry in both arms, such as an egg or an engine: it is no Good, so it lies in no store and on no Cart.
/// </summary>
public sealed record BurdenRecord(DefinitionId Id)
{
    /// <summary>How fast whoever carries it walks, in thousandths of its pace.</summary>
    public int PacePerMille { get; init; } = 500;

    /// <summary>What it is worth to the Side that has it at home, once: an Order takes it. Empty when it has no such use.</summary>
    public GoodAmounts Gives { get; init; } = [];

    /// <summary>The Unit that comes out of it at home, after <see cref="HatchCycles"/>; null for none.</summary>
    public DefinitionId? Hatches { get; init; }

    /// <summary>How many Weather cycles that takes. Those of one Side hatch one after the other.</summary>
    public int HatchCycles { get; init; } = 1;

    /// <summary>The building it becomes as soon as it is home; null for none.</summary>
    public DefinitionId? Becomes { get; init; }

    /// <summary>What it does while it sits in a building of its owner, as a Relic; null for a thing that is no Relic.</summary>
    public RelicRecord? Relic { get; init; }

    internal bool IsSane => PacePerMille is >= 1 and <= 1000 && HatchCycles >= 1 && (Gives.Count > 0 || Hatches != null || Becomes != null || Relic != null);
}

/// <summary>
/// One such thing in a match. It lies where nobody carries it, and anybody's Worker can pick it up there.
/// </summary>
/// <param name="Carrier">Who carries it or comes for it; none while it only lies somewhere.</param>
/// <param name="IsHeld">True while the carrier has it in its arms.</param>
/// <param name="To">The building it goes to, or lies at once <paramref name="IsThere"/>; none when it just lies there.</param>
/// <param name="HatchesAt">The tick it hatches in; 0 while it doesn't.</param>
internal readonly record struct GladeBurden(EntityId Id, DefinitionId Kind, EntityId Glade, SideId Side, EntityId Carrier, bool IsHeld, Vector3 Position, EntityId To, bool IsThere, long HatchesAt)
{
    /// <summary>The tick in which it came to lie at a building: of several Relics the last one works.</summary>
    public long Since { get; init; }

    /// <summary>The tick in which somebody of another Side who stands at it has it; 0 while nobody does.</summary>
    public long LiftAt { get; init; }

    /// <summary>The tick from which a Relic can do again what it does now and then.</summary>
    public long ReadyAt { get; init; }

    /// <summary>The same for the other thing it does.</summary>
    public long OtherReadyAt { get; init; }

    /// <summary>True for a Relic that anybody may buy.</summary>
    public bool IsForSale { get; init; }

    /// <summary>True while <see cref="Carrier"/> comes to wrap it up, or to look at it at home, and not to take it.</summary>
    public bool IsBeingWrapped { get; init; }

    /// <summary>Who wrapped it up so that it doesn't work; Neutral while nobody did.</summary>
    public SideId WrappedBy { get; init; } = SideId.Neutral;

    /// <summary>The same with nobody who carries it, takes it or wraps it.</summary>
    public GladeBurden LeftAlone() => this with { Carrier = EntityId.None, IsHeld = false, LiftAt = 0, IsBeingWrapped = false };

    public static GladeBurden Walk(IStateWalker walker, GladeBurden burden)
    {
        int id = burden.Id.Value;
        DefinitionId kind = burden.Kind;
        int glade = burden.Glade.Value;
        int side = (int)burden.Side;
        int carrier = burden.Carrier.Value;
        bool isHeld = burden.IsHeld;
        Vector3 position = burden.Position;
        int to = burden.To.Value;
        bool isThere = burden.IsThere;
        long hatchesAt = burden.HatchesAt;
        walker.Walk(ref id);
        walker.Walk(ref kind);
        walker.Walk(ref glade);
        walker.Walk(ref side);
        walker.Walk(ref carrier);
        walker.Walk(ref isHeld);
        walker.Walk(ref position);
        walker.Walk(ref to);
        walker.Walk(ref isThere);
        walker.Walk(ref hatchesAt);
        (long since, long liftAt, long readyAt, long otherReadyAt, bool isForSale) = (burden.Since, burden.LiftAt, burden.ReadyAt, burden.OtherReadyAt, burden.IsForSale);
        walker.Walk(ref since);
        walker.Walk(ref liftAt);
        walker.Walk(ref readyAt);
        walker.Walk(ref otherReadyAt);
        walker.Walk(ref isForSale);
        (bool isBeingWrapped, int wrappedBy) = (burden.IsBeingWrapped, (int)burden.WrappedBy);
        walker.Walk(ref isBeingWrapped);
        walker.Walk(ref wrappedBy);
        return new GladeBurden(new EntityId(id), kind, new EntityId(glade), (SideId)side, new EntityId(carrier), isHeld, position, new EntityId(to), isThere, hatchesAt)
        {
            Since = since,
            LiftAt = liftAt,
            ReadyAt = readyAt,
            OtherReadyAt = otherReadyAt,
            IsForSale = isForSale,
            IsBeingWrapped = isBeingWrapped,
            WrappedBy = (SideId)wrappedBy,
        };
    }
}

/// <summary>How far fighters of <paramref name="Side"/> are with <paramref name="Choice"/>, in ticks.</summary>
internal readonly record struct GladeForce(SideId Side, DefinitionId Choice, int Work)
{
    public static GladeForce Walk(IStateWalker walker, GladeForce force)
    {
        int side = (int)force.Side;
        DefinitionId choice = force.Choice;
        int work = force.Work;
        walker.Walk(ref side);
        walker.Walk(ref choice);
        walker.Walk(ref work);
        return new GladeForce((SideId)side, choice, work);
    }
}

/// <summary>A building that stands still until <paramref name="Until"/>, as something stands in its door or looks through its windows.</summary>
internal readonly record struct HeldUp(EntityId Building, long Until)
{
    public static HeldUp Walk(IStateWalker walker, HeldUp held)
    {
        int building = held.Building.Value;
        long until = held.Until;
        walker.Walk(ref building);
        walker.Walk(ref until);
        return new HeldUp(new EntityId(building), until);
    }
}

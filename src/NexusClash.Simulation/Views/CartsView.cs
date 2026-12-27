using System.Numerics;
using NexusClash.Simulation.Carts;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;

namespace NexusClash.Simulation.Views;

/// <summary>The Carts a viewer knows, with the lines of its Team and where its Team's Carts have to wait. Every list is in the order of its ids or cells.</summary>
/// <param name="Carts">Its Team's, and any other it sees now.</param>
/// <param name="Lines">Its Team's alone: nobody is told where a rival brings what.</param>
/// <param name="Crossings">Those its Team's Carts waited at, and those with a sign it sees.</param>
public sealed record CartsView(ValueList<CartView> Carts, ValueList<LineView> Lines, ValueList<CrossingView> Crossings);

/// <summary>A Cart as anyone sees it.</summary>
/// <param name="Position">The middle of its bed, on the ground.</param>
/// <param name="Load">What is on it: it is an open Cart.</param>
/// <param name="IsWaiting">True while it stands in line although it wants to go on, for the lantern on it.</param>
public sealed record CartView(EntityId Id, SideId Side, Vector3 Position, float Yaw, int Hp, int MaxHp, GoodAmount? Load, bool IsBroken, bool IsWaiting)
{
    /// <summary>The Worker who pulls it; for its own Team also one who only walks to it. None without one.</summary>
    public EntityId Puller { get; init; }

    /// <summary>True when a beast pulls it and nobody has to.</summary>
    public bool HasBeast { get; init; }

    /// <summary>The deal it is on the road for; none when it isn't, or when that is between others.</summary>
    public EntityId Deal { get; init; }

    /// <summary>True for one of a convoy: anyone sees its pennant.</summary>
    public bool IsInConvoy { get; init; }

    /// <summary>True while somebody who took it from its owner drives it home: anyone sees the hook on it.</summary>
    public bool IsTaken { get; init; }

    /// <summary>What it is about; null for another Team's.</summary>
    public CartDetail? Detail { get; init; }
}

/// <summary>What only its own Team knows of a Cart.</summary>
/// <param name="Line">The line it drives on; none for a free one.</param>
/// <param name="Goal">The building it is on its way to; none when it stays.</param>
/// <param name="WaitsAt">The cell of the crossing it stands in line for; -1 for none.</param>
/// <param name="SecondsWaited">How long it has stood still now.</param>
public sealed record CartDetail(EntityId Line, CartActivity Activity, EntityId Goal, int WaitsAt, float SecondsWaited);

/// <summary>A line of the viewer's Team.</summary>
/// <param name="ReturnGood">What its Carts bring back; null when they come back empty.</param>
/// <param name="Wanted">How many Carts its Side wants on it.</param>
/// <param name="Carts">How many it has.</param>
public sealed record LineView(EntityId Id, SideId Side, EntityId From, EntityId To, DefinitionId Good, DefinitionId? ReturnGood, int Wanted, int Carts)
{
    /// <summary>What it brought there in this cycle so far, and in the last whole one.</summary>
    public int Delivered { get; init; }
    public int LastDelivered { get; init; }

    /// <summary>What it brought back in this cycle so far, and in the last whole one.</summary>
    public int Returned { get; init; }
    public int LastReturned { get; init; }

    /// <summary>How often it leaves as a convoy, in seconds; 0 for one that doesn't.</summary>
    public int DepartEvery { get; init; }

    /// <summary>In how many seconds it leaves next.</summary>
    public int LeavesIn { get; init; }

    /// <summary>How many fighters walk along.</summary>
    public int Escorts { get; init; }
}

/// <summary>A crossing by its cell.</summary>
/// <param name="Waiting">How many Carts of the viewer's Team stand in line for it now.</param>
/// <param name="Seconds">How long its Team's last Carts stood in line for it, or those that do have already, whichever is more.</param>
/// <param name="FirstAlongX">Whether those along X or those along Z go first; null without a sign.</param>
public sealed record CrossingView(int Cell, int Waiting, float Seconds, bool? FirstAlongX);

/// <summary>What a Cart Yard makes.</summary>
/// <param name="Wanted">How many Carts it still has to begin.</param>
/// <param name="Progress">How far the one it works on is, from 0 to 1; null while it works on none.</param>
/// <param name="SideCarts">How many Carts its Side has, with those still to be made, of <paramref name="MostCarts"/> it may have.</param>
public sealed record CartYardView(int Wanted, float? Progress, float SecondsLeft, int SideCarts, int MostCarts);

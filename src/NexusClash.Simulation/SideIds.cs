using System.Collections.Generic;
using System.Collections.Immutable;

namespace NexusClash.Simulation;

/// <summary>Facts about every <see cref="SideId"/>, whatever the Format.</summary>
public static class SideIds
{
    /// <summary>
    /// The byte that stands for no Side where a Side travels or is saved as one byte, such as the
    /// winner of a draw.
    /// </summary>
    public const byte NoSideByte = 0xFF;

    private static readonly ImmutableArray<SideId> _all = [SideId.Cyan, SideId.Orange, SideId.Lime, SideId.Magenta];

    /// <summary>Every Side in Seat order: Cyan, Orange, Lime, Magenta.</summary>
    public static IReadOnlyList<SideId> All => _all;
}

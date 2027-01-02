using Godot;
using NexusClash.Simulation.MapGeneration;

namespace NexusClash.World.Environments;

/// <summary>Editor-authored: how Maps are laid out whose low ground a clock closes. <see cref="TimedLandRecord"/> has the rules in full.</summary>
[GlobalClass]
public sealed partial class TimedLandDefinition : Resource
{
    /// <summary>The mark of each Elevation level that closes, one or two, from the lowest up.</summary>
    [Export] public int[] LevelMarks { get; set; } = [];

    /// <summary>How far the hill of an HQ and the one in the middle reach, in metres, and how uneven their edges are, in percent of that.</summary>
    [Export] public float HqHillRadius { get; set; }
    [Export] public float MiddleHillRadius { get; set; }
    [Export] public int UnevenPercent { get; set; }

    /// <summary>How much of a Map other hills cover, in percent, and about how wide they are, in metres.</summary>
    [Export] public int HillPercent { get; set; }
    [Export] public float HillSize { get; set; }

    /// <summary>How wide the dry ways between the hills are, in metres.</summary>
    [Export] public float WayWidth { get; set; }

    /// <summary>How far the lower ground beside the hill of an HQ reaches, in metres, where two levels close.</summary>
    [Export] public float ApronRadius { get; set; }

    /// <summary>One Ramp for each so many metres of Cliff.</summary>
    [Export] public float CliffEdgePerRamp { get; set; }

    /// <summary>How far from an HQ its Starter Clusters may be, in metres.</summary>
    [Export] public float StarterClusterMaxDistance { get; set; }

    /// <summary>The mark of the ground round Deposits that only a Storm lays dry, and how far it reaches from them, in metres; 0 for none.</summary>
    [Export] public int DeepMark { get; set; }
    [Export] public float DeepRadius { get; set; }

    [ExportGroup("Islands")]
    /// <summary>How far a small island reaches from its middle, in metres; 0 for a Map of hills above low ground. The hills above are then the islands that never fall, and the ways are bridges.</summary>
    [Export] public float OuterRadius { get; set; }

    /// <summary>How many small islands there are at most, and how far islands are apart at least, in metres.</summary>
    [Export] public int MostOuter { get; set; }
    [Export] public float Gap { get; set; }

    /// <summary>How far an island reaches at least that is there for a Glade, in metres: one beside that of each HQ and one beside the middle. They never fall. 0 for none.</summary>
    [Export] public float SteadyRadius { get; set; }

    [ExportGroup("Channels")]
    /// <summary>How wide the channels are in place of low ground, in metres; 0 for hills and low ground.</summary>
    [Export] public float ChannelWidth { get; set; }

    /// <summary>How far its own channel passes each HQ, in metres, how long it is, and whether there is only the one in the middle of the Map.</summary>
    [Export] public float ChannelFromHq { get; set; }
    [Export] public float OwnChannelLength { get; set; }
    [Export] public bool OnlyMiddleChannel { get; set; }

    public TimedLandRecord ToRecord() => new()
    {
        LevelMarks = [.. LevelMarks],
        HqHillRadius = HqHillRadius,
        MiddleHillRadius = MiddleHillRadius,
        UnevenPercent = UnevenPercent,
        HillPercent = HillPercent,
        HillSize = HillSize,
        WayWidth = WayWidth,
        ApronRadius = ApronRadius,
        CliffEdgePerRamp = CliffEdgePerRamp,
        StarterClusterMaxDistance = StarterClusterMaxDistance,
        DeepMark = DeepMark,
        DeepRadius = DeepRadius,
        Islands = OuterRadius > 0f ? new IslandsRecord { OuterRadius = OuterRadius, MostOuter = MostOuter, Gap = Gap, SteadyRadius = SteadyRadius } : null,
        Channels = ChannelWidth > 0f ? new ChannelsRecord(ChannelWidth, ChannelFromHq, OwnChannelLength, OnlyMiddleChannel) : null,
    };
}

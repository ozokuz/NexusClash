using NexusClash.Simulation.Definitions;

namespace NexusClash.Simulation.MapGeneration;

/// <summary>
/// How Maps are laid out where a clock closes low ground (<see cref="TimedGroundRecord"/>): a hill for every HQ and some more, all joined by dry ways, and low ground everywhere else. Such a Map has its own Elevation, whatever the
/// Map settings ask for.
/// </summary>
public sealed record TimedLandRecord
{
    /// <summary>The mark of each Elevation level that closes, one or two, from the lowest up. The hills stand one level above the last, and nothing closes them.</summary>
    public required ValueList<int> LevelMarks { get; init; }

    /// <summary>How far the hill of an HQ reaches from it, in metres.</summary>
    public required float HqHillRadius { get; init; }

    /// <summary>The same for the hill in the middle, where the dry ways meet.</summary>
    public required float MiddleHillRadius { get; init; }

    /// <summary>How uneven the edges of the hills are, in percent of their radius.</summary>
    public required int UnevenPercent { get; init; }

    /// <summary>How much of a Map other hills cover, in percent.</summary>
    public required int HillPercent { get; init; }

    /// <summary>About how wide those hills are, in metres.</summary>
    public required float HillSize { get; init; }

    /// <summary>How wide the dry ways between the hills are, in metres.</summary>
    public required float WayWidth { get; init; }

    /// <summary>How far the ground one level below the hill of an HQ reaches round its two places beside that hill, in metres; used where more than one level closes.</summary>
    public float ApronRadius { get; init; }

    /// <summary>One way up from the low ground for each so many metres of Cliff.</summary>
    public required float CliffEdgePerRamp { get; init; }

    /// <summary>How far from an HQ its Starter Clusters may be, in metres: they lie below its hill, so the way to them is longer.</summary>
    public required float StarterClusterMaxDistance { get; init; }

    /// <summary>The mark of the ground round Deposits that only a Storm lays dry (<see cref="RawResourceRules.DeepClusters"/>); 0 for none.</summary>
    public int DeepMark { get; init; }

    /// <summary>How far that ground reaches from those Deposits, in metres.</summary>
    public float DeepRadius { get; init; }

    /// <summary>
    /// Islands with nothing between them, in place of hills above low ground; null for hills. The hills are then the islands of the HQs and the one in the middle, and the dry ways are bridges. <see cref="DepositGround.Low"/> means the small islands that can fall.
    /// </summary>
    public IslandsRecord? Islands { get; init; }

    /// <summary>Channels across flat ground in place of hills above low ground; null for hills.</summary>
    public ChannelsRecord? Channels { get; init; }

    /// <summary>All marks there can be: what is closed when every channel is.</summary>
    internal const int EveryMark = (1 << MapTerrain.MostMarks) - 1;

    /// <summary>False for numbers no Map can be made with.</summary>
    internal bool IsSound => Channels is ChannelsRecord channels
        ? Islands == null && channels is { Width: >= 2f, FromHq: > 0f } && (channels.MiddleOnly || channels.OwnLength >= channels.Width) && HqHillRadius > 0f && channels.FromHq > HqHillRadius + (channels.Width * 0.5f) && MiddleHillRadius > 0f && WayWidth >= 3f
        : (Islands == null ? LevelMarks.Count is 1 or 2 : LevelMarks.Count == 0 && DeepMark == 0 && Islands.IsSound) && HqHillRadius > 0f && MiddleHillRadius > 0f && UnevenPercent is >= 0 and < 100
        && HillPercent is >= 0 and < 100 && HillSize >= 4f && WayWidth >= 3f && (LevelMarks.Count < 2 || ApronRadius >= 6f) && CliffEdgePerRamp > 0f && DeepMark is >= 0 and <= MapTerrain.MostMarks;
}

/// <summary>
/// Channels that wind across a Map: one through its middle from edge to edge with mark <see cref="Middle"/>, and for each Side one of the same length between its HQ and the middle, with the marks from <see cref="Middle"/> + 1 on in Seat order.
/// The ground <see cref="TimedLandRecord.HqHillRadius"/> round an HQ and <see cref="TimedLandRecord.MiddleHillRadius"/> round the middle is never in one, and a dry way leads from each HQ to the middle.
/// </summary>
/// <param name="Width">How wide a channel is, in metres.</param>
/// <param name="FromHq">How far its own channel passes each HQ, in metres.</param>
/// <param name="OwnLength">About how long that channel is, in metres. It changes a little so that all HQs lose about as much.</param>
/// <param name="MiddleOnly">True for only the one in the middle.</param>
public sealed record ChannelsRecord(float Width, float FromHq, float OwnLength = 0f, bool MiddleOnly = false)
{
    public const int Middle = 1;
}

/// <summary>The <paramref name="Land"/> of a Map, and the masks of closed marks it has to be fair with: one for each state its clock and its Storms bring.</summary>
/// <param name="Land">How it is laid out.</param>
/// <param name="States">Every mask that comes up, each once.</param>
/// <param name="ByClock">All that the clock alone ever closes, and the lowest level in any case.</param>
/// <param name="Burns">True when whatever stands on such ground is lost as it closes (<see cref="BurnRecord"/>). No place that is kept free lies there then, closed or not.</param>
public sealed record TimedLandRules(TimedLandRecord Land, ValueList<int> States, int ByClock, bool Burns = false)
{
    /// <summary>All that is ever closed.</summary>
    internal int Ever
    {
        get
        {
            int ever = 0;
            foreach (int state in States)
            {
                ever |= state;
            }

            return ever;
        }
    }
}

/// <summary>On which ground the Clusters of a Raw resource lie on a Map with timed ground (<see cref="TimedLandRecord"/>); on other Maps it makes no difference.</summary>
public enum DepositGround
{
    /// <summary>Anywhere.</summary>
    Any,

    /// <summary>On the lowest ground, or in a channel.</summary>
    Low,

    /// <summary>On ground that its clock never closes, and never on the lowest.</summary>
    Dry,
}

using NexusClash.Simulation.Goods;
using NexusClash.Simulation.MapGeneration;

namespace NexusClash.Simulation.Definitions;

/// <summary>
/// Ground that opens and closes by a clock everybody can read (ADR 0053), such as mud under a tide. The Map has the marks that say which ground that is, and this record when which of them are closed: a
/// mask with bit <c>mark - 1</c> for each. A Storm can have its own say in that (<see cref="FloodRecord"/>).
/// </summary>
public sealed record TimedGroundRecord
{
    /// <summary>What is closed for how long, in turn, and then from the beginning again. A match starts with the first.</summary>
    public required ValueList<GroundTurn> Turns { get; init; }

    /// <summary>How long before ground closes everybody is told, in seconds.</summary>
    public int WarnSeconds { get; init; }

    /// <summary>How much of the HP it has left whoever is out there loses when the ground closes, in percent. Nobody dies of it.</summary>
    public int HarmPercent { get; init; }

    /// <summary>With how much time to spare people at work are back on open ground, in seconds.</summary>
    public int SpareSeconds { get; init; }

    /// <summary>How Maps with such ground are laid out; null where the Map has its marks from elsewhere.</summary>
    public TimedLandRecord? Land { get; init; }

    /// <summary>What holds up those islands of <see cref="TimedLandRecord.Islands"/> that can fall; null where none does.</summary>
    public KeelRecord? Keel { get; init; }

    /// <summary>What lets a building work on while its ground is closed; null for nothing.</summary>
    public StiltsRecord? Stilts { get; init; }

    /// <summary>What ground that burns does; null where nothing but time is lost.</summary>
    public BurnRecord? Burn { get; init; }

    /// <summary>The marks that are closed in some turn; 0 for ground that has hills and low land but no clock.</summary>
    public int EverClosed
    {
        get
        {
            int ever = 0;
            foreach (GroundTurn turn in Turns)
            {
                ever |= turn.Closed;
            }

            return ever;
        }
    }

    /// <summary>The marks nobody builds on: what is closed in every turn, and bridges.</summary>
    public int NoBuilding => AlwaysClosed | (Land?.Islands?.Bridges ?? 0);

    /// <summary>The marks of ground that can go for good, where no HQ may stand.</summary>
    public int CanFall => Land?.Islands is IslandsRecord islands ? ((1 << IslandsRecord.MostMarked) - 1) & ~islands.Bridges : 0;

    /// <summary>The marks that are closed in every turn, so that only a Storm opens them. Nobody builds there.</summary>
    public int AlwaysClosed
    {
        get
        {
            int always = ~0;
            foreach (GroundTurn turn in Turns)
            {
                always &= turn.Closed;
            }

            return always;
        }
    }
}

/// <summary>
/// What holds an island up: the Deposits of <paramref name="Good"/> on it. With less than <paramref name="LeansBelowPercent"/> percent of them left nobody builds there any more, and with none it falls in the next Storm that has its whole Omen ahead.
/// </summary>
public sealed record KeelRecord(DefinitionId Good, int LeansBelowPercent);

/// <summary>For <paramref name="Seconds"/> the ground with the marks in <paramref name="Closed"/> is closed.</summary>
public readonly record struct GroundTurn(int Seconds, int Closed);

/// <summary>
/// What a Storm does to timed ground: in its Omen exactly the marks in <paramref name="OmenClosed"/> are closed, and while it is on those in <paramref name="Closed"/>, whatever the clock of the ground says.
/// They stay closed for <paramref name="LingerSeconds"/> of the Calm after it. Which Storm brings which is up to the turns of its Hazard (<see cref="HazardRecord.Turns"/>).
/// </summary>
public sealed record FloodRecord(int OmenClosed, int Closed, int LingerSeconds = 0);

/// <summary>
/// Ground that burns when it closes, such as a channel that fills with lava (ADR 0058). The lava runs along the channel for <paramref name="FlowSeconds"/>. Whatever stands or lies where it comes is lost, and whoever is still there dies. Each Side with people in a channel
/// is told <paramref name="AlarmSeconds"/> before, and again when it begins. When it opens again, each Deposit there is as new and
/// holds <paramref name="RenewPercent"/> of its usual Yield. Within <paramref name="HeatReach"/> metres of such ground nothing needs fuel.
/// </summary>
public sealed record BurnRecord(int RenewPercent, float HeatReach, int FlowSeconds, int AlarmSeconds, GroundGatesRecord? Gates = null);

/// <summary>
/// A gate at each channel that burns. Whoever stands within <paramref name="Reach"/> metres of it for <paramref name="Seconds"/> shuts or opens it, and to shut one costs <paramref name="Cost"/>. The next Storm takes
/// the channels that are open in place of a shut one, and all of them when every gate is shut. From the Omen on nobody moves a gate, and the Storm opens all of them again.
/// </summary>
public sealed record GroundGatesRecord(GoodAmounts Cost, int Seconds, float Reach);

/// <summary>
/// Stilts under a building: they cost <paramref name="Cost"/> and close it for <paramref name="Seconds"/>, and from then on it works while ground with the marks in <paramref name="Withstands"/> is closed
/// under it. Ground with any other mark still stops it, and so does a Storm that closes more than that.
/// </summary>
public sealed record StiltsRecord(GoodAmounts Cost, int Seconds, int Withstands);

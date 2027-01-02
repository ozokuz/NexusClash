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

/// <summary>What a Storm does to timed ground: in its Omen exactly the marks in <paramref name="OmenClosed"/> are closed, and while it is on those in <paramref name="Closed"/>, whatever the clock of the ground says.</summary>
public sealed record FloodRecord(int OmenClosed, int Closed);

/// <summary>
/// Stilts under a building: they cost <paramref name="Cost"/> and close it for <paramref name="Seconds"/>, and from then on it works while ground with the marks in <paramref name="Withstands"/> is closed
/// under it. Ground with any other mark still stops it, and so does a Storm that closes more than that.
/// </summary>
public sealed record StiltsRecord(GoodAmounts Cost, int Seconds, int Withstands);

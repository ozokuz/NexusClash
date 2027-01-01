using System.Linq;

namespace NexusClash.Simulation.Definitions;

/// <summary>
/// The cold of a world where only warm buildings work. A place is warm where a source covers it (<see cref="CoverRecord"/>), and a building at work that is warm keeps those warm that touch it.
/// Out of the warmth a building first works slower and then freezes shut. That holds for whoever has the need for warmth (<see cref="NeedKind.Warmth"/>); the buildings of any other Faction never freeze.
/// </summary>
public sealed record WarmthRecord
{
    /// <summary>The kind of cover that is warmth (<see cref="CoverKindRecord"/>).</summary>
    public required DefinitionId Kind { get; init; }

    /// <summary>How fast a building in the cold works until it is frozen shut, in percent.</summary>
    public int ColdPercent { get; init; }

    /// <summary>How long a building takes in the cold until it is frozen shut, and in the warmth until it is thawed again, in seconds.</summary>
    public int FreezeSeconds { get; init; }
    public int ThawSeconds { get; init; }

    /// <summary>How wide the gap between two buildings may be for them to touch, in metres.</summary>
    public float TouchMetres { get; init; }

    /// <summary>The building with a fire (<see cref="BuildingRecord.Hearth"/>) that each Side with the need starts with, full of fuel; null for none.</summary>
    public DefinitionId? OpeningHearth { get; init; }

    /// <summary>How far that stands from the edge of the HQ, at least and at most, in metres.</summary>
    public int HearthFromMetres { get; init; }
    public int HearthToMetres { get; init; }

    /// <summary>How much more fuel lies in the HQ of such a Side at the start.</summary>
    public int OpeningFuel { get; init; }

    /// <summary><paramref name="covers"/> as a fire gives them that burns low: its warmth reaches only <paramref name="percent"/> percent as far.</summary>
    public ValueList<CoverRecord> Low(ValueList<CoverRecord> covers, int percent) =>
        [.. covers.Select(cover => cover.Kind == Kind ? cover with { Reach = cover.Reach * percent / 100f } : cover)];
}

/// <summary>
/// The fire of a building: it uses one <paramref name="Good"/> each <paramref name="Seconds"/>, whether anybody is there or not, and what it covers by work is covered only while it burns. Its In-tray
/// keeps <paramref name="Batch"/> for each batch it is sized for.
/// </summary>
public sealed record HearthRecord(DefinitionId Good, int Seconds, int Batch);

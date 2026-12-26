namespace NexusClash.Simulation.Definitions;

/// <summary>What a building does for its Side that somebody keeps watch from, while its crew is in or it needs none.</summary>
public sealed record WatchRecord
{
    /// <summary>How far it sees then, in metres, in place of its <see cref="BuildingRecord.SightRange"/>.</summary>
    public float SightRange { get; init; }

    /// <summary>How many levels of High ground above its own it sees onto.</summary>
    public int LevelsUp { get; init; }

    /// <summary>For how long it is quiet after it warned, in seconds.</summary>
    public float WarnSeconds { get; init; }

    /// <summary>True when it has a lamp its Side can light: with it lit no Hazard shortens its sight (<see cref="HazardRecord.WatchPercent"/>), and everybody sees the building.</summary>
    public bool HasLamp { get; init; }
}

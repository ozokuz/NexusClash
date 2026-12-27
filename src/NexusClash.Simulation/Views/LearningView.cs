using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;

namespace NexusClash.Simulation.Views;

/// <summary>What everyone who sees a building to learn in sees of the work there. The papers it keeps lie in its tray (<see cref="BuildingView.Stores"/>).</summary>
/// <param name="IsDomeOpen">True for an Observatory with an open dome.</param>
/// <param name="IsTesting">True while a test is on, but not what is tested.</param>
public sealed record LearningView(bool IsDomeOpen, bool IsTesting);

/// <summary>What its Team knows of that work. Shares are in percent.</summary>
public sealed record LearningDetail
{
    /// <summary>The technology a paper is being copied on, by its number; null for none.</summary>
    public int? Copying { get; init; }
    public int CopyPercent { get; init; }

    /// <summary>How many technologies its crew can study at once.</summary>
    public int Desks { get; init; } = 1;

    /// <summary>False for the crew of a great building that would learn more with a comfort.</summary>
    public bool HasComforts { get; init; } = true;

    /// <summary>Which of the tests of this kind of building its player chose, by its number.</summary>
    public int Test { get; init; }
    public int TestPercent { get; init; }

    /// <summary>How much of this Omen or Storm its crew has watched.</summary>
    public int WatchedPercent { get; init; }

    /// <summary>The strange place its crew looks at (<see cref="StrangePlaceView.Number"/>); 0 for none.</summary>
    public int Place { get; init; }
    public int PlacePercent { get; init; }

    /// <summary>How far its crew is with packing it, and where they will carry it; null while they don't.</summary>
    public int? PackedPercent { get; init; }
    public BuildPlacement? PackedFor { get; init; }
}

/// <summary>A place where a Field Laboratory finds samples, as the viewer last saw it.</summary>
/// <param name="Number">Which of the match it is.</param>
/// <param name="IsTaken">True when the viewer knows that somebody has found them.</param>
public sealed record StrangePlaceView(int Number, StrangePlaceKind Kind, Vector3 Position, bool IsTaken);

/// <summary>A packed building between the two who carry it, for everyone who sees one of them.</summary>
/// <param name="To">Where they set it up; null for another Team's.</param>
public sealed record CarriedBuildingView(EntityId First, EntityId Second, DefinitionId Building, BuildPlacement? To);

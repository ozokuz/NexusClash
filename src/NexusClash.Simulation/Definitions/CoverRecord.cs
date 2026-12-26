namespace NexusClash.Simulation.Definitions;

/// <summary>
/// A kind of cover a world has: the lee of its Storms, its air, its warmth, its shade. Sources of that kind (<see cref="CoverRecord"/>) cover the
/// ground around them, and a rule asks whether a place is covered (<see cref="Cover.CoverMap"/>). A source of a kind that the world doesn't name covers nothing.
/// </summary>
public sealed record CoverKindRecord
{
    public required DefinitionId Id { get; init; }

    /// <summary>What decides where its sources that cover only one side of themselves throw their cover.</summary>
    public CoverDirection Direction { get; init; }

    /// <summary>Where cover falls with a <see cref="CoverDirection.Fixed"/> direction, as a yaw in radians: 0 along +Z.</summary>
    public float Yaw { get; init; }

    /// <summary>How far from the foot of higher ground that lies towards its origin the ground is covered, in metres; 0 when the ground gives none.</summary>
    public float GroundReach { get; init; }
}

/// <summary>What decides where the cover of a <see cref="CoverShape.Behind"/> source falls.</summary>
public enum CoverDirection
{
    /// <summary>Always the same way, as shade does.</summary>
    Fixed = 0,

    /// <summary>With the wind of the Storm that is on or comes next. Without a Weather cycle there is none of this kind.</summary>
    StormWind = 1,
}

/// <summary>Which ground a source of cover covers.</summary>
public enum CoverShape
{
    /// <summary>What lies behind it, seen from where the wind or the light comes from.</summary>
    Behind = 0,

    /// <summary>Everything around it, corners rounded, and the ground it stands on.</summary>
    Around = 1,
}

/// <summary>The cover something gives while it stands.</summary>
public sealed record CoverRecord
{
    /// <summary>Which <see cref="CoverKindRecord"/> it is.</summary>
    public required DefinitionId Kind { get; init; }

    public CoverShape Shape { get; init; }

    /// <summary>How much of what a place needs one source gives, in percent. Sources add up, and a place is covered from 100 on.</summary>
    public int Share { get; init; }

    /// <summary>How far from its edge it reaches, in metres.</summary>
    public float Reach { get; init; }

    /// <summary>How much further than its own width it covers to each side, in metres, for one that covers what lies <see cref="CoverShape.Behind"/> it.</summary>
    public float Spread { get; init; }

    /// <summary>True for a building that gives it only while it works: with its crew, its power and no damage that stops it. Else standing is enough.</summary>
    public bool NeedsWork { get; init; }

    /// <summary>True when it covers only its own Team; else whoever stands there.</summary>
    public bool IsForTeam { get; init; }
}

/// <summary>A building that is only the work of planting: once finished it makes way for a young Deposit of <paramref name="Good"/>.</summary>
/// <param name="YieldShare">How much that gives once it is full, as a share of what one of the Map does.</param>
public sealed record PlantingRecord(DefinitionId Good, float YieldShare);

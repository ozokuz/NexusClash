namespace NexusClash.Simulation.Definitions;

/// <summary>A building's gameplay values: cost, construction, HP, sight, footprint and the roles it plays.</summary>
public sealed record BuildingRecord
{
    public required DefinitionId Id { get; init; }
    public bool Buildable { get; init; }

    /// <summary>How many of this building (Construction sites included) a Side may have at once; 0 means no limit.</summary>
    public int MaxPerSide { get; init; }
    public ValueList<GoodAmount> Cost { get; init; } = [];
    public float ConstructionSeconds { get; init; }
    public int MaxHp { get; init; }
    public float SightRange { get; init; }

    /// <summary>Footprint size along x before any turn, in Build grid cells (ADR 0014).</summary>
    public int WidthCells { get; init; }

    /// <summary>Footprint size along z before any turn, in Build grid cells (ADR 0014).</summary>
    public int DepthCells { get; init; }

    /// <summary>The Good this building gathers as a Resource Station; null when it is not one.</summary>
    public DefinitionId? StationGood { get; init; }
    /// <summary>True for the HQ: each Side starts with one where the Map puts it, and loses when it has no finished HQ.</summary>
    public bool IsHq { get; init; }
    public bool IsAutomaticFactory { get; init; }
    public bool IsRobotFactory { get; init; }

    /// <summary>True for the Munitions Factory: Combat robots Rearm there from the Side's Ammo.</summary>
    public bool IsMunitionsFactory { get; init; }
    public int WeaponDamage { get; init; }
    public float ShotInterval { get; init; }
    public float WeaponRange { get; init; }
}

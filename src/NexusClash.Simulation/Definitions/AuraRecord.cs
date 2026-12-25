namespace NexusClash.Simulation.Definitions;

/// <summary>
/// What a Unit does for its neighbours just by standing near: every other Unit of its Team that is one of
/// <see cref="Units"/> and within <see cref="Radius"/> has the <see cref="Effects"/>. Two such auras don't
/// add up; the stronger counts. A Unit with one is a Combat unit, with a weapon or without.
/// </summary>
public sealed record AuraRecord
{
    /// <summary>How near the edge of a neighbour must be, in metres.</summary>
    public float Radius { get; init; }

    /// <summary>The Units it works on.</summary>
    public ValueList<DefinitionId> Units { get; init; } = [];

    public ValueList<AuraEffect> Effects { get; init; } = [];

    /// <summary>How far behind the foremost Unit it helps one without a weapon stays on an Attack-move, in metres.</summary>
    public float StandBehind { get; init; }

    /// <summary>How much further than that those it helps must be ahead before one without a weapon that waits walks on, in metres, so it doesn't start for every step of theirs.</summary>
    public float EscortSlack { get; init; }

    /// <summary>How far round it one without a weapon looks for Units to follow on an Attack-move, in radii of the aura.</summary>
    public float EscortReach { get; init; }
}

/// <summary>One thing an aura changes about a Unit near it, by the factor <paramref name="Strength"/>.</summary>
public sealed record AuraEffect(UnitConditionKind Kind, float Strength);

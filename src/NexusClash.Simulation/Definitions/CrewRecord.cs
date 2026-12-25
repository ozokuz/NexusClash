namespace NexusClash.Simulation.Definitions;

/// <summary>
/// How a building works with a crew: which Units can go in to work, and how fast it goes. Its speed is
/// <see cref="EmptySpeed"/> plus the <see cref="CrewMemberRecord.Speed"/> of everyone inside, as a share of what
/// its recipe or weapon says; at 0 it stands still.
/// </summary>
public sealed record CrewRecord
{
    /// <summary>The Units that can crew it, each once.</summary>
    public ValueList<CrewMemberRecord> Members { get; init; } = [];

    /// <summary>Its speed with nobody inside.</summary>
    public float EmptySpeed { get; init; }

    /// <summary>What a <paramref name="unit"/> does in the crew; null when it can't join.</summary>
    public CrewMemberRecord? MemberOf(DefinitionId unit)
    {
        foreach (CrewMemberRecord member in Members)
        {
            if (member.Unit == unit)
            {
                return member;
            }
        }

        return null;
    }
}

/// <summary>A Unit that can crew a building, and the <paramref name="Speed"/> each one inside adds.</summary>
public sealed record CrewMemberRecord(DefinitionId Unit, float Speed);

namespace NexusClash.Simulation.Definitions;

/// <summary>What a Side does to keep an Oath. Resources hold the numbers: append only.</summary>
public enum OathTask
{
    /// <summary>Destroy so many enemy buildings, Construction sites included.</summary>
    DestroyBuildings = 0,

    /// <summary>Defeat so many enemy Combat units.</summary>
    DefeatCombatUnits = 1,

    /// <summary>Lose no Unit until the time is up, and hurt an enemy in it. Losing one breaks it at once.</summary>
    LoseNobody = 2,

    /// <summary>Keep so many Combat units closer to an enemy HQ than to one's own, for <see cref="OathRecord.HoldSeconds"/> without a break.</summary>
    HoldGround = 3,

    /// <summary>Retrain so many Units into Combat units.</summary>
    RetrainFighters = 4,

    /// <summary>Finish so many buildings.</summary>
    FinishBuildings = 5,
}

/// <summary>One Oath a Side may be offered: what to do, how often, in what time and for what reward.</summary>
public sealed record OathRecord
{
    public required DefinitionId Id { get; init; }
    public OathTask Task { get; init; }

    /// <summary>How many it takes; unused by <see cref="OathTask.LoseNobody"/>.</summary>
    public int Count { get; init; } = 1;

    /// <summary>How long the Side has from the moment it swears.</summary>
    public float Seconds { get; init; }

    /// <summary>How long <see cref="OathTask.HoldGround"/> has to last without a break; unused by any other task.</summary>
    public float HoldSeconds { get; init; }

    /// <summary>How much of <see cref="OathsRecord.Good"/> keeping it pays.</summary>
    public int Reward { get; init; }
}

/// <summary>
/// The Oaths rule of a Faction: with a finished <see cref="SwornAt"/> its Sides are offered a few
/// <see cref="Oaths"/> at a time and may swear one, which everyone sees. Keeping it pays, and breaking it
/// weakens the Side's Units for a while.
/// </summary>
public sealed record OathsRecord
{
    /// <summary>What the Rule state of this rule goes by.</summary>
    public static readonly DefinitionId Rule = new("oaths");

    /// <summary>The building a Side needs to be offered Oaths and to swear one; one already sworn goes on without it.</summary>
    public required DefinitionId SwornAt { get; init; }

    /// <summary>The Good a kept Oath pays.</summary>
    public required DefinitionId Good { get; init; }

    /// <summary>The Oaths offers are drawn from.</summary>
    public ValueList<OathRecord> Oaths { get; init; } = [];

    /// <summary>How many different ones are offered at once.</summary>
    public int Offers { get; init; } = 3;

    /// <summary>How long after an Oath ends new ones are offered.</summary>
    public float SecondsBetween { get; init; }

    /// <summary>The factor on the damage the Side's Units deal after a broken Oath.</summary>
    public float BrokenDamageFactor { get; init; } = 1f;

    /// <summary>How long that lasts.</summary>
    public float BrokenSeconds { get; init; }

    /// <summary>The Oath with <paramref name="id"/>; null when the rule has none.</summary>
    public OathRecord? OathOf(DefinitionId? id)
    {
        foreach (OathRecord oath in Oaths)
        {
            if (oath.Id == id)
            {
                return oath;
            }
        }

        return null;
    }
}

using System;
using NexusClash.Factions;
using NexusClash.Research;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Match;

/// <summary>What the technologies of the Match mode played are called and look like. Their rules are in the <see cref="ResearchTree"/> of each Faction.</summary>
public sealed partial class MatchConfig
{
    /// <summary>The authored technology <paramref name="id"/>, one of everybody's or of a Faction that plays; null when there is none such.</summary>
    public TechnologyDefinition? TechnologyOf(DefinitionId id)
    {
        if (Find(FindMode(PlayedMode)?.Research?.Technologies) is TechnologyDefinition shared)
        {
            return shared;
        }

        foreach (DefinitionId faction in SideFactions)
        {
            if (Find(GetFactionDefinition(faction)?.Technologies) is TechnologyDefinition own)
            {
                return own;
            }
        }

        return null;

        TechnologyDefinition? Find(TechnologyDefinition[]? technologies) => Array.Find(technologies ?? [], each => each.Id == id.Value);
    }

    /// <summary>What players call the technology <paramref name="id"/>.</summary>
    public string TechnologyNameOf(DefinitionId id) => TechnologyOf(id)?.DisplayName ?? id.Value;
}

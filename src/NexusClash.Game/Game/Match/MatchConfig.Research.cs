using System;
using System.Linq;
using NexusClash.Cards.Effects;
using NexusClash.Factions;
using NexusClash.Research;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Match;

/// <summary>What the technologies of the Match mode played are called and look like. Their rules are in the <see cref="ResearchTree"/> of each Faction.</summary>
public sealed partial class MatchConfig
{
    /// <summary>What the Match mode played says of research; null where nobody learns anything.</summary>
    public ResearchDefinition? Research => FindMode(PlayedMode)?.Research;

    /// <summary>The authored technology <paramref name="id"/>, one of everybody's or of a Faction that plays; null when there is none such.</summary>
    public TechnologyDefinition? TechnologyOf(DefinitionId id)
    {
        if (Find(Research?.Technologies) is TechnologyDefinition shared)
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

    /// <summary>The words and numbers of the first technology effect of this kind that anybody in the match can learn; null when there is none.</summary>
    public T? TechnologyEffect<T>()
        where T : CardEffectDefinition =>
        (Research?.Technologies ?? []).Concat(Factions.SelectMany(faction => GetFactionDefinition(faction.Id)?.Technologies ?? []))
            .SelectMany(technology => technology.Effects).OfType<T>().FirstOrDefault();
}

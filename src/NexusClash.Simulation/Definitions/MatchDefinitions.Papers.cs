using System.Collections.Generic;
using System.Linq;

namespace NexusClash.Simulation.Definitions;

/// <summary>Papers: in the catalogue one Good for all of them, in a match one for each technology that somebody there can learn (ADR 0036).</summary>
public sealed partial class MatchDefinitions
{
    /// <summary>The Good that a paper on <paramref name="technology"/> is.</summary>
    public static DefinitionId PaperOn(DefinitionId technology) => new($"{PaperPrefix}{technology}");

    /// <summary>The technology that <paramref name="good"/> is a paper on; null for any other Good.</summary>
    public static DefinitionId? TechnologyOn(DefinitionId good) =>
        good.Value.StartsWith(PaperPrefix, System.StringComparison.Ordinal) ? new DefinitionId(good.Value[PaperPrefix.Length..]) : null;

    private const string PaperPrefix = "paper_on_";

    /// <summary>The papers of a match between the <paramref name="played"/> Factions, in the order of its technologies. They stand behind all other Goods, so that whoever counts Goods can leave them out until somebody has written one.</summary>
    private IEnumerable<GoodRecord> PapersOf(ResearchRecord? research, HashSet<DefinitionId> played) =>
        research is not { CopySeconds: > 0 } || Goods.FirstOrDefault(good => good is { IsPaper: true, PaperOn: null }) is not GoodRecord paper ? []
        : research.Technologies.Concat(Factions.Where(faction => played.Contains(faction.Id)).SelectMany(faction => faction.Technologies))
            .Select(technology => technology.Id).Distinct().Select(technology => paper with { Id = PaperOn(technology), PaperOn = technology });
}

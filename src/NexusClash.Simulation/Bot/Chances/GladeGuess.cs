using System.Collections.Generic;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Glades;
using NexusClash.Simulation.Views;

namespace NexusClash.Simulation.Bot.Chances;

/// <summary>
/// What a Bot thinks can be in a Glade: exactly what is there once its Side knows it, and until then whatever everybody can read in the catalogue that fits the white stones and, for one that reads them, the second sign.
/// </summary>
internal static class GladeGuess
{
    public static List<GladeRecord> ContentsOf(GladeView glade, GladesRecord rules, DefinitionId environment, MatchFormat format, BotDaringRecord daring, DefinitionId faction)
    {
        if (glade.Content is GladeContentView known)
        {
            return [ContentOf(known, rules, faction)];
        }

        List<GladeRecord> possible = [];
        foreach (GladeRecord content in rules.Catalogue)
        {
            if (content.Fits(environment, format) && (glade.Danger == null || content.Danger == glade.Danger) && (!daring.ReadsSigns || glade.Sign == null || content.Sign == glade.Sign))
            {
                possible.Add(WholeGlade.Of(content, default, rules.Parts, own => own == faction).Content);
            }
        }

        return possible;
    }

    /// <summary>What a Side whose people play <paramref name="faction"/> knows to be in a Glade, with all its parts and without Choices that only others have.</summary>
    public static GladeRecord ContentOf(GladeContentView known, GladesRecord rules, DefinitionId faction) => WholeGlade.Of(rules.Get(known.Id), known.Parts, rules.Parts, own => own == faction).Content;

    /// <summary>True when it dares go into <paramref name="glade"/>; one whose stones it can't count it takes for the worst.</summary>
    public static bool Dares(GladeView glade, BotDaringRecord daring) => (glade.Danger ?? GladeDanger.Forbidden) <= daring.MostDanger;
}

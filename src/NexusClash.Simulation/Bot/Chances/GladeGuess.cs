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
    public static List<GladeRecord> ContentsOf(GladeView glade, GladesRecord rules, DefinitionId environment, MatchFormat format, BotDaringRecord daring)
    {
        if (glade.Content is GladeContentView known)
        {
            return [rules.Get(known.Id)];
        }

        List<GladeRecord> possible = [];
        foreach (GladeRecord content in rules.Catalogue)
        {
            if (content.Fits(environment, format) && (glade.Danger == null || content.Danger == glade.Danger) && (!daring.ReadsSigns || glade.Sign == null || content.Sign == glade.Sign))
            {
                possible.Add(content);
            }
        }

        return possible;
    }

    /// <summary>True when it dares go into <paramref name="glade"/>; one whose stones it can't count it takes for the worst.</summary>
    public static bool Dares(GladeView glade, BotDaringRecord daring) => (glade.Danger ?? GladeDanger.Forbidden) <= daring.MostDanger;
}

using System.Collections.Generic;
using System.Linq;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.MapGeneration;

namespace NexusClash.Simulation.Glades;

/// <summary>What was drawn for a Glade.</summary>
internal readonly record struct DrawnGlade(DefinitionId Content, GladeParts Parts);

/// <summary>
/// Draws what is inside the Glades of a match, all of it from the Event seed. No Centre comes twice. Those the Host's last matches didn't have come first, and a part of what is drawn is put together from parts, as far as
/// <see cref="GladeFit"/> lets it.
/// </summary>
/// <param name="factions">The Factions in the match.</param>
/// <param name="used">The Centres of earlier matches, the last one last.</param>
internal sealed class GladeGenerator(GladesRecord glades, GladeFit fit, IReadOnlyCollection<DefinitionId> factions, IReadOnlyList<DefinitionId> used, int eventSeed)
{
    /// <summary>How often other parts are tried before a Glade stays whole.</summary>
    private const int Tries = 16;

    private readonly MatchRandom _contents = MatchRandom.ForGlades(eventSeed);
    private readonly MatchRandom _parts = MatchRandom.ForGladeParts(eventSeed);
    private readonly Dictionary<GladeDanger, List<GladeRecord>> _decks = [];

    /// <summary>The next Glade of <paramref name="set"/> that goes behind every one of <paramref name="covers"/>; null when no Centre is left.</summary>
    public DrawnGlade? Draw(GladeSetRecord set, IReadOnlyCollection<GladeCoverRecord> covers)
    {
        if (!_decks.TryGetValue(set.Danger, out List<GladeRecord>? deck))
        {
            _decks.Add(set.Danger, deck = DeckOf(set.Danger));
        }

        List<GladeRecord> fitting = deck.FindAll(centre => fit.WhyNot(set, covers, centre, default) == null);
        if (fitting.Count == 0)
        {
            return null;
        }

        GladeRecord drawn = fitting[0];
        if (glades.Parts is { FavourPercent: > 0 } rules && set.Places.Sharing != PlaceSharing.OnePerSide && _parts.Next(0, 100) < rules.FavourPercent)
        {
            drawn = fitting.Find(centre => centre.Choices.Any(choice => choice.Faction is DefinitionId faction && factions.Contains(faction))) ?? drawn;
        }

        deck.Remove(drawn);
        return new DrawnGlade(drawn.Id, PartsFor(set, covers, drawn));
    }

    /// <summary><paramref name="all"/> in an order of chance.</summary>
    public T[] Shuffled<T>(IEnumerable<T> all)
    {
        T[] shuffled = [.. all];
        _contents.Shuffle(shuffled);
        return shuffled;
    }

    /// <summary>One Glade of each Centre, those that weren't used for the longest time first.</summary>
    private List<GladeRecord> DeckOf(GladeDanger danger)
    {
        GladeRecord[] centres = [.. glades.Catalogue.Where(glade => glade.Danger == danger).GroupBy(glade => glade.Place).Select(centre => centre.ToArray()).Select(centre => centre.Length == 1 ? centre[0] : _contents.Pick(centre))];
        return [.. Shuffled(centres).OrderBy(centre => LastUse(centre.Place))];
    }

    private int LastUse(DefinitionId place)
    {
        for (int i = used.Count - 1; i >= 0; i--)
        {
            if (used[i] == place)
            {
                return i;
            }
        }

        return -1;
    }

    private GladeParts PartsFor(GladeSetRecord set, IReadOnlyCollection<GladeCoverRecord> covers, GladeRecord centre)
    {
        if (glades.Parts is not GladePartsRecord rules || centre.Danger == GladeDanger.Forbidden || _parts.Next(0, 100) >= rules.CombinedPercent)
        {
            return default;
        }

        bool hasTwist = _parts.Next(0, 100) < rules.TwistPercent;
        for (int i = 0; i < Tries; i++)
        {
            GladeParts parts = PartsOnce(rules, centre, hasTwist);
            if (!parts.IsWhole && fit.WhyNot(set, covers, centre, parts) == null)
            {
                return parts;
            }
        }

        return default;
    }

    private GladeParts PartsOnce(GladePartsRecord rules, GladeRecord centre, bool hasTwist)
    {
        GladeTwistRecord? twist = hasTwist ? Pick(rules.Twists) : null;
        GladeTenantRecord? tenant = twist is { HasTenant: true } ? Pick(rules.Tenants) : null;
        DefinitionId[] begun = twist is { BegunPercent: < 100 } ? [.. GladeFit.CanBeBegun(centre, glades.Survey != null).Select(choice => choice.Id)] : [];

        // The sign is made last, from what is there then.
        DefinitionId[] hints = [.. fit.HintsOf(twist, tenant)];
        return new GladeParts
        {
            Twist = twist?.Id,
            Tenant = tenant?.Id,
            Ground = Pick(rules.Grounds)?.Id,
            Prize = Pick(rules.Prizes)?.Id,
            Begun = begun.Length > 0 ? _parts.Pick(begun) : null,
            Hint = hints.Length > 0 ? _parts.Pick(hints) : null,
        };
    }

    private T? Pick<T>(ValueList<T> parts)
        where T : GladePartRecord
    {
        int all = parts.Sum(part => part.Weight);
        int at = all > 0 ? _parts.Next(0, all) : 0;
        foreach (T part in parts)
        {
            at -= part.Weight;
            if (at < 0)
            {
                return part;
            }
        }

        return null;
    }
}

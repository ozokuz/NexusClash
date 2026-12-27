using System.Collections.Generic;
using System.Linq;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Events;
using NexusClash.Simulation.Events.Effects;

namespace NexusClash.Simulation.Glades;

/// <summary>What of a match decides which Glades can be in it.</summary>
/// <param name="Factions">The Factions its Sides play.</param>
/// <param name="Makeable">What every Side can make or fetch there; null where everything counts as that.</param>
/// <param name="CanPair">True when each Side has a rival of its own to share a Glade with.</param>
/// <param name="CampCells">How many cells a Camp covers along each side; 0 where nobody pitches one.</param>
internal sealed record GladeSetting(DefinitionId Environment, MatchFormat Format, ValueList<DefinitionId> Factions, HashSet<DefinitionId>? Makeable, bool CanPair, int CampCells);

/// <summary>
/// The one place that says which parts of a Glade go together (docs/ideas/modes/glades.md, "Rules that keep it sensible"). The generator asks before it puts one together, and tests and the debug listing ask again afterwards.
/// What is simple is data: tags that clash, and values. The rest follows from what the parts do, so a new part needs no new rule.
/// </summary>
internal sealed class GladeFit(GladesRecord glades, GladeSetting setting)
{
    /// <summary>How many cells a Deposit covers along each side.</summary>
    private const int DepositCells = 2;

    private readonly GladePartsRecord _rules = glades.Parts ?? new GladePartsRecord();

    /// <summary>Why a Glade of <paramref name="set"/> can't have <paramref name="centre"/> and <paramref name="parts"/> in it behind any of <paramref name="covers"/>; null when it can.</summary>
    public string? WhyNot(GladeSetRecord set, IReadOnlyCollection<GladeCoverRecord> covers, GladeRecord centre, GladeParts parts)
    {
        if (centre.Danger != set.Danger || !centre.Fits(setting.Environment, setting.Format))
        {
            return "it belongs elsewhere";
        }

        var whole = WholeGlade.Of(centre, parts, _rules, setting.Factions.Contains);
        return WhyNotTogether(covers, centre, whole)
            ?? WhyNotPayable(covers, whole.Content)
            ?? (parts.IsWhole ? parts == default ? null : "a part without its Twist" : WhyNotSplit(centre) ?? WhyNotTwist(set, covers, centre, parts, whole) ?? WhyNotTenant(centre, parts, whole) ?? WhyNotWorth(covers, centre, whole) ?? WhyNotRoom(set, whole));
    }

    /// <summary>What a Glade is worth: its Cover, its Centre and all other parts.</summary>
    public static int ValueOf(GladeCoverRecord cover, GladeRecord centre, WholeGlade whole) => cover.Value + centre.Value + PartsOf(whole).Sum(part => part.Value);

    /// <summary>The Choices that somebody can have begun: a crew's, for whoever comes, once, and with something left to save.</summary>
    public static IEnumerable<GladeChoiceRecord> CanBeBegun(GladeRecord centre, bool isFast) => centre.Choices.Where(choice =>
        choice is { IsPeaceful: true, Faction: null, Times: 1, LeastShare: 0, HoldsToClock: false, KeepsCrew: false } && (isFast ? choice.Price.Any(price => price.Amount > 1) : choice.Seconds > 1));

    /// <summary>The signs that one can have of <paramref name="twist"/> and of <paramref name="tenant"/>.</summary>
    public IEnumerable<DefinitionId> HintsOf(GladeTwistRecord? twist, GladeTenantRecord? tenant) =>
        _rules.Hints.Where(hint => hint.Tags.Any(tag => twist?.Tags.Contains(tag) == true || tenant?.Tags.Contains(tag) == true)).Select(hint => hint.Sign);

    private static IEnumerable<GladePartRecord> PartsOf(WholeGlade whole) => new GladePartRecord?[] { whole.Twist, whole.Tenant, whole.Ground, whole.Prize }.OfType<GladePartRecord>();

    private string? WhyNotTogether(IReadOnlyCollection<GladeCoverRecord> covers, GladeRecord centre, WholeGlade whole)
    {
        if (PartsOf(whole).FirstOrDefault(part => part.Environments.Count > 0 && !part.Environments.Contains(setting.Environment)) is GladePartRecord stranger)
        {
            return $"\"{stranger.Id}\" is not of this world";
        }

        foreach (GladeCoverRecord cover in covers)
        {
            HashSet<DefinitionId> tags = [.. cover.Tags, .. centre.Tags, .. PartsOf(whole).SelectMany(part => part.Tags)];
            if (_rules.Clashes.FirstOrDefault(clash => tags.Contains(clash.One) && tags.Contains(clash.Other)) is GladeClashRecord clash)
            {
                return $"{clash.One} and {clash.Other} don't mix";
            }
        }

        return null;
    }

    private string? WhyNotPayable(IReadOnlyCollection<GladeCoverRecord> covers, GladeRecord content)
    {
        bool IsThere(DefinitionId good) => setting.Makeable == null || setting.Makeable.Contains(good);
        return covers.FirstOrDefault(cover => !cover.CarriesPeople && !cover.Openings.Any(opening => opening.Price is not GoodAmount price || IsThere(price.Good))) is GladeCoverRecord shut ? $"nobody gets through \"{shut.Id}\""
            : content.Choices.FirstOrDefault(choice => choice.Price.Any(price => !IsThere(price.Good) && (price.Otherwise is not GoodAmount certain || !IsThere(certain.Good)))) is GladeChoiceRecord dear ? $"nobody can pay for \"{dear.Id}\""
            : null;
    }

    private static string? WhyNotSplit(GladeRecord centre) => centre.Danger == GladeDanger.Forbidden ? "a Forbidden Glade stays whole" : null;

    private string? WhyNotTwist(GladeSetRecord set, IReadOnlyCollection<GladeCoverRecord> covers, GladeRecord centre, GladeParts parts, WholeGlade whole)
    {
        bool isFast = glades.Survey != null;
        GladeTwistRecord? twist = whole.Twist;
        if ((twist?.BegunPercent < 100) != (parts.Begun != null) || (parts.Begun is DefinitionId begun && !CanBeBegun(centre, isFast).Any(choice => choice.Id == begun)))
        {
            return "nobody can have begun that";
        }

        DefinitionId[] hints = [.. HintsOf(twist, whole.Tenant)];
        if (parts.Hint is DefinitionId hint ? !hints.Contains(hint) : hints.Length > 0 || twist is { HasFallenStone: false })
        {
            return "its sign doesn't fit";
        }

        if (twist == null)
        {
            return null;
        }

        return twist.IsTwin && (isFast || !setting.CanPair || set.Places.Sharing != MapGeneration.PlaceSharing.OnePerSide) ? "nobody has the other one"
            : twist.ClosesAfterSeconds > 0 && (isFast || covers.Any(cover => cover.CarriesPeople || cover.HasGate) || MakesWay(centre)) ? "that Cover doesn't grow"
            : twist.StormSeconds > 0 && (isFast || centre.Clock is { WeatherCycles: 0 } || centre.Choices.Any(choice => choice.StormSeconds > 0 || choice.HoldsToClock)) ? "it can't wait for a Storm"
            : twist.HasFallenStone && centre.Danger == GladeDanger.Quiet ? "one stone alone can't be counted wrong"
            : twist.IsWatched && !(Has(GladeManner.Gentle) && Has(GladeManner.Rude)) ? "nothing to watch"
            : null;

        bool Has(GladeManner manner) => centre.Choices.Any(choice => choice.Manner == manner && choice.Faction == null);
    }

    private static bool MakesWay(GladeRecord centre) => centre.AllEffects.Any(effect => effect is OpenWay);

    private string? WhyNotTenant(GladeRecord centre, GladeParts parts, WholeGlade whole)
    {
        if ((parts.Tenant != null) != (whole.Twist?.HasTenant == true))
        {
            return "nobody moves in without the Twist";
        }

        // The creatures of a Glade all follow one goal, and whoever beats the last of them has given one answer.
        bool HasCreatures(IEnumerable<EventEffect> effects) => effects.SelectMany(effect => effect.WithParts()).Any(effect => effect is SendCreature or DirectCreatures or KeepGuardian);
        if (whole.Tenant is GladeTenantRecord tenant && HasCreatures(tenant.AtOpen) && HasCreatures(centre.AllEffects))
        {
            return "somebody lives there already";
        }

        if (whole.Content.Choices.Select(choice => choice.Id).Distinct().Count() != whole.Content.Choices.Count)
        {
            return "two Choices have one name";
        }

        int most = whole.Content.Choices.Count(choice => choice.Faction == null) + whole.Content.Choices.Where(choice => choice.Faction != null).GroupBy(choice => choice.Faction).Select(own => own.Count()).DefaultIfEmpty().Max();
        return most > _rules.MostChoices ? "too many Choices" : null;
    }

    private string? WhyNotWorth(IReadOnlyCollection<GladeCoverRecord> covers, GladeRecord centre, WholeGlade whole) =>
        covers.Any(cover => ValueOf(cover, centre, whole) is int value && (value < _rules.LeastValue || value > _rules.MostValue)) ? "it is worth too much or too little" : null;

    /// <summary>Room for the Deposits and Camps, put down one after the other as the match and careful players would.</summary>
    private string? WhyNotRoom(GladeSetRecord set, WholeGlade whole)
    {
        int cells = set.Places.Cells - (2 * set.Ring);
        bool[,] taken = new bool[cells, cells];
        (int width, int depth) = (whole.Content.WidthCells, whole.Content.DepthCells);
        Take((cells - width) / 2, (cells - depth) / 2, width, depth);
        int deposits = (whole.Ground?.Deposits ?? []).Concat(whole.Content.AllEffects.OfType<OpenDeposit>().Where(deposit => !deposit.TakesCentre)).Sum(deposit => deposit.Count);
        return Fits(deposits, DepositCells) && Fits(setting.CampCells == 0 ? 0 : _rules.LeastCamps, setting.CampCells) ? null : "there is no room";

        bool Fits(int count, int size)
        {
            for (int i = 0; i < count; i++)
            {
                (int X, int Z)[] free = [.. from x in Enumerable.Range(0, SimMath.Max(0, cells - size + 1)) from z in Enumerable.Range(0, SimMath.Max(0, cells - size + 1)) where IsFree(x, z, size) orderby Away(x, size) + Away(z, size) select (x, z)];
                if (free.Length == 0)
                {
                    return false;
                }

                Take(free[0].X, free[0].Z, size, size);
            }

            return true;
        }

        // Twice the way from the middle, squared: whole numbers.
        int Away(int at, int size) => ((2 * at) + size - cells) * ((2 * at) + size - cells);

        bool IsFree(int left, int top, int size) => !Enumerable.Range(left, size).Any(x => Enumerable.Range(top, size).Any(z => taken[x, z]));

        void Take(int left, int top, int wide, int deep)
        {
            for (int x = left; x < left + wide; x++)
            {
                for (int z = top; z < top + deep; z++)
                {
                    taken[x, z] = true;
                }
            }
        }
    }
}

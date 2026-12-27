using System.Collections.Generic;
using System.Linq;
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
        GladeDanger most = rules.MostDanger;
        foreach (GladeRecord content in rules.Catalogue)
        {
            if (content.Fits(environment, format) && (glade.Danger == null ? content.Danger <= most : content.Danger == glade.Danger) && (!daring.ReadsSigns || glade.Sign == null || content.Sign == glade.Sign))
            {
                possible.Add(WholeGlade.Of(content, default, rules.Parts, own => own == faction).Content);
            }
        }

        return possible;
    }

    /// <summary>
    /// What a Side whose people play <paramref name="faction"/> knows to be in a Glade, with all its parts as they are now and without Choices that only others have: the time that somebody who moved in costs, and no Prize that is gone.
    /// </summary>
    public static GladeRecord ContentOf(GladeContentView known, GladesRecord rules, DefinitionId faction)
    {
        WholeGlade whole = WholeOf(known, rules, faction);
        return whole.ContentNow(IsRidOfTenant(known, whole), rules.Survey != null || !HasAnswer(known, whole, isTenants: false));
    }

    /// <summary>The same once somebody dealt with what moved in; null when nothing did, or somebody has already.</summary>
    public static GladeRecord? WithoutTenant(GladeContentView known, GladesRecord rules, DefinitionId faction) =>
        WholeOf(known, rules, faction) is { Tenant: not null } whole && !IsRidOfTenant(known, whole) ? whole.ContentNow(isRidOfTenant: true, rules.Survey != null || !HasAnswer(known, whole, isTenants: false)) : null;

    /// <summary>True for a Choice that deals with what moved in.</summary>
    public static bool IsAboutTenant(GladeContentView known, GladesRecord rules, DefinitionId choice) => rules.Parts?.TenantOf(known.Parts.Tenant)?.Choices.Any(each => each.Id == choice) == true;

    /// <summary>In how many seconds the Cover of <paramref name="glade"/> closes behind whoever is inside, counted from its opening while it is shut; null when it doesn't, or its Side can't know.</summary>
    public static double? CloseSecondsOf(GladeView glade, GladesRecord rules) => glade.Content is not GladeContentView known ? null
        : glade.IsOpen ? known.CloseSeconds
        : rules.Parts?.TwistOf(known.Parts.Twist) is { ClosesAfterSeconds: > 0 } closing ? closing.ClosesAfterSeconds : null;

    /// <summary>True once its Cover closed again and nobody has cut a new way through it, as far as its Side knows.</summary>
    public static bool HasClosed(GladeView glade, GladesRecord rules) =>
        glade is { IsOpen: true, Content: { CloseSeconds: null } known } && rules.Parts?.TwistOf(known.Parts.Twist) is { ClosesAfterSeconds: > 0 } && !glade.Screen().HasWayIn();

    /// <summary>What a Side keeps of <paramref name="gain"/>: less where a rival has the same place and gets all that is done here as well, once it knows of that.</summary>
    public static double KeptOf(double gain, GladeContentView? known, IValuer values) => known is { Twin.IsNone: false } ? gain * (1d - (values.Guesses.RivalPerMille / 1000d)) : gain;

    /// <summary>True when it dares go into <paramref name="glade"/>; one whose stones it can't count it takes for the worst there can be.</summary>
    public static bool Dares(GladeView glade, GladesRecord rules, BotDaringRecord daring) => (glade.Danger ?? rules.MostDanger) <= daring.MostDanger;

    private static WholeGlade WholeOf(GladeContentView known, GladesRecord rules, DefinitionId faction) => WholeGlade.Of(rules.Get(known.Id), known.Parts, rules.Parts, own => own == faction);

    private static bool IsRidOfTenant(GladeContentView known, WholeGlade whole) => whole.Tenant is not { } tenant || (tenant.GoesWithAnyAnswer && known.Answers.Count > 0) || HasAnswer(known, whole, isTenants: true);

    private static bool HasAnswer(GladeContentView known, WholeGlade whole, bool isTenants)
    {
        foreach (GladeAnswer answer in known.Answers)
        {
            if (whole.IsTenants(answer.Choice) == isTenants)
            {
                return true;
            }
        }

        return false;
    }
}

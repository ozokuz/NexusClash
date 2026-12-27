using System.Collections.Generic;
using System.Linq;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Events;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;

namespace NexusClash.Simulation.Glades;

/// <summary>Which parts a Glade has beside its Cover and its Centre, by their ids; none of them for one that is whole. As secret as its content.</summary>
public readonly record struct GladeParts
{
    public DefinitionId? Twist { get; init; }

    /// <summary>What else lives there.</summary>
    public DefinitionId? Tenant { get; init; }

    public DefinitionId? Ground { get; init; }

    public DefinitionId? Prize { get; init; }

    /// <summary>The Choice that somebody began.</summary>
    public DefinitionId? Begun { get; init; }

    /// <summary>What one can notice of all this at the edge.</summary>
    public DefinitionId? Hint { get; init; }

    public bool IsWhole => Twist == null && Ground == null && Prize == null;

    internal static GladeParts Walk(IStateWalker walker, GladeParts parts)
    {
        (DefinitionId? twist, DefinitionId? tenant, DefinitionId? ground, DefinitionId? prize, DefinitionId? begun, DefinitionId? hint) = (parts.Twist, parts.Tenant, parts.Ground, parts.Prize, parts.Begun, parts.Hint);
        walker.Walk(ref twist);
        walker.Walk(ref tenant);
        walker.Walk(ref ground);
        walker.Walk(ref prize);
        walker.Walk(ref begun);
        walker.Walk(ref hint);
        return new GladeParts { Twist = twist, Tenant = tenant, Ground = ground, Prize = prize, Begun = begun, Hint = hint };
    }
}

/// <summary>
/// A Glade put together: what its Centre is with everything its other parts change about it. It follows from the ids alone and never changes in a match, so whoever asks what is inside, what it costs or what it brings needs to know
/// nothing of parts.
/// </summary>
internal sealed record WholeGlade
{
    public required GladeRecord Content { get; init; }

    public GladeTwistRecord? Twist { get; private init; }

    public GladeTenantRecord? Tenant { get; private init; }

    public GladeGroundRecord? Ground { get; private init; }

    public GladePrizeRecord? Prize { get; private init; }

    /// <summary>Puts <paramref name="centre"/> together with <paramref name="parts"/> of <paramref name="rules"/>. Choices of Factions for which <paramref name="plays"/> is false aren't there.</summary>
    public static WholeGlade Of(GladeRecord centre, GladeParts parts, GladePartsRecord? rules, System.Predicate<DefinitionId> plays)
    {
        GladeTwistRecord? twist = rules?.TwistOf(parts.Twist);
        GladeTenantRecord? tenant = rules?.TenantOf(parts.Tenant);
        GladePrizeRecord? prize = rules?.PrizeOf(parts.Prize);
        GladeChoiceRecord[] own = [.. centre.Choices.Where(choice => choice.Faction is not DefinitionId faction || plays(faction))];
        if (parts.IsWhole)
        {
            return new WholeGlade { Content = own.Length == centre.Choices.Count ? centre : centre with { Choices = [.. own] } };
        }

        return new WholeGlade
        {
            Content = centre with
            {
                Choices = [.. own.Select(Changed), .. (tenant?.Choices ?? []).Select(InStorm)],
                AtOpen = [.. centre.AtOpen, .. tenant?.AtOpen ?? []],
            },
            Twist = twist,
            Tenant = tenant,
            Ground = rules?.GroundOf(parts.Ground),
            Prize = prize,
        };

        GladeChoiceRecord InStorm(GladeChoiceRecord choice) => twist is { StormSeconds: > 0 } && choice.IsPeaceful ? choice with { StormSeconds = twist.StormSeconds } : choice;

        GladeChoiceRecord Changed(GladeChoiceRecord choice)
        {
            ValueList<EventEffect> seen = choice.Manner switch
            {
                GladeManner.Gentle => twist?.ForGentle ?? [],
                GladeManner.Rude => twist?.ForRude ?? [],
                _ => [],
            };
            choice = InStorm(choice) with { Effects = [.. choice.Effects, .. seen, .. tenant?.Bothers ?? [], .. prize?.Gives ?? []] };
            return choice.Id == parts.Begun ? choice with
            {
                Seconds = PartOf(choice.Seconds, twist!.BegunPercent),
                Price = [.. choice.Price.Select(price => price with
                {
                    Amount = PartOf(price.Amount, twist.BegunPercent),
                    Otherwise = price.Otherwise is GoodAmount certain ? certain with { Amount = PartOf(certain.Amount, twist.BegunPercent) } : null,
                })],
            }
            : choice;
        }
    }

    public bool IsTenants(DefinitionId choice) => Tenant?.Choices.Any(each => each.Id == choice) == true;

    /// <summary>What giving <paramref name="choice"/> brings now: without what a second danger adds once that is gone, and without the Prize for whoever comes too late for it.</summary>
    public IEnumerable<EventEffect> EffectsOf(GladeChoiceRecord choice, bool isRidOfTenant, bool hasPrize)
    {
        if (IsTenants(choice.Id))
        {
            return choice.Effects;
        }

        int bothers = Tenant?.Bothers.Count ?? 0;
        int prize = Prize?.Gives.Count ?? 0;
        int own = choice.Effects.Count - bothers - prize;
        return choice.Effects.Where((_, i) => i < own || (i < own + bothers ? !isRidOfTenant : hasPrize));
    }

    /// <summary>How long a crew takes for <paramref name="choice"/>, in seconds: longer while what else lives there is in the way.</summary>
    public int SecondsOf(GladeChoiceRecord choice, bool isRidOfTenant) =>
        Tenant is { TimePercent: not 100 } tenant && !isRidOfTenant && !IsTenants(choice.Id) ? choice.Seconds * tenant.TimePercent / 100 : choice.Seconds;

    /// <summary>What is inside with the times and effects its Choices have now (<see cref="SecondsOf"/>, <see cref="EffectsOf"/>).</summary>
    public GladeRecord ContentNow(bool isRidOfTenant, bool hasPrize) => Tenant == null && (hasPrize || Prize == null)
        ? Content
        : Content with { Choices = [.. Content.Choices.Select(choice => choice with { Seconds = SecondsOf(choice, isRidOfTenant), Effects = [.. EffectsOf(choice, isRidOfTenant, hasPrize)] })] };

    private static int PartOf(int amount, int percent) => (int)((((long)amount * percent) + 99) / 100);
}

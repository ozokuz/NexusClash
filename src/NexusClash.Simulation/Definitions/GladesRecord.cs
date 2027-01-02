using System;
using System.Collections.Generic;
using System.Linq;
using NexusClash.Simulation.Events;
using NexusClash.Simulation.Glades;
using NexusClash.Simulation.MapGeneration;

namespace NexusClash.Simulation.Definitions;

/// <summary>How dangerous a Glade is, as many white stones stand at its edge. Resources hold the numbers: append only.</summary>
public enum GladeDanger
{
    Quiet = 1,
    Perilous = 2,
    Forbidden = 3,
}

/// <summary>How many Glades a Map has. Saved and sent: append only.</summary>
public enum GladeAmount
{
    Normal = 0,
    Off = 1,
    Few = 2,
    Many = 3,
}

/// <summary>How dangerous the Glades of a Map may be. Saved and sent: append only.</summary>
public enum GladeDangers
{
    /// <summary>All there are in the mode.</summary>
    All = 0,

    /// <summary>None that changes something for everybody when it is opened.</summary>
    NoForbidden = 1,

    /// <summary>None that starts a clock or lets a creature out.</summary>
    OnlyQuiet = 2,
}

/// <summary>
/// The Glades of a Match mode: where they are, what grows round them, what can be inside, and how they are answered: from a <see cref="Camp"/> or by <see cref="Survey"/> parties, one of the two. A mode without it has
/// no Glades, and holds and walks nothing of them.
/// </summary>
public sealed record GladesRecord
{
    /// <summary>The matched sets of places, in the order the Map looks for them.</summary>
    public ValueList<GladeSetRecord> Sets { get; init; } = [];

    public ValueList<GladeCoverRecord> Covers { get; init; } = [];

    /// <summary>Everything that can be inside one in this mode, whatever world or Format it needs.</summary>
    public ValueList<GladeRecord> Catalogue { get; init; } = [];

    /// <summary>What Glades can be put together from beside those of the <see cref="Catalogue"/>; null when they all stay as they were made.</summary>
    public GladePartsRecord? Parts { get; init; }

    /// <summary>The worst that one can be in this match, as everybody reads in its settings.</summary>
    public GladeDanger MostDanger => Sets.Count == 0 ? GladeDanger.Forbidden : Sets.Max(set => set.Danger);

    /// <summary>Every Choice there can be in one.</summary>
    internal IEnumerable<GladeChoiceRecord> EveryChoice => Catalogue.SelectMany(glade => glade.Choices).Concat(Parts?.Choices ?? []);

    /// <summary>Everything that one can do.</summary>
    internal IEnumerable<EventEffect> EveryEffect => Catalogue.SelectMany(glade => glade.AllEffects).Concat(Parts?.AllEffects ?? []);

    /// <summary>How long a Worker listens at the edge for the second sign, in seconds; 0 when one hears it without.</summary>
    public int ListenSeconds { get; init; }

    /// <summary>What a Worker brings to the edge to name exactly what is inside; null when nothing does.</summary>
    public GoodAmount? NamePrice { get; init; }

    /// <summary>How many Workers can cut at one lane at once.</summary>
    public int MostAtLane { get; init; } = 1;

    /// <summary>How far from what stands in the middle a fighter still counts, in metres.</summary>
    public float ForceReach { get; init; }

    /// <summary>For how many meals of its guardian a post asks its haulers.</summary>
    public int MealsAtPost { get; init; }

    /// <summary>How fast a giant walks that got up, in metres a second.</summary>
    public float GiantSpeed { get; init; }

    /// <summary>How far from its middle it tramples what is there, in metres.</summary>
    public float GiantReach { get; init; }

    /// <summary>How fast a star drifts that got loose, in metres a second.</summary>
    public float StarSpeed { get; init; }

    public GladeCampRecord? Camp { get; init; }

    public GladeSurveyRecord? Survey { get; init; }

    /// <summary>What is inside a Glade called <paramref name="id"/>. Throws when the mode has none.</summary>
    public GladeRecord Get(DefinitionId id) => Catalogue.FirstOrDefault(each => each.Id == id) ?? throw new ArgumentException($"The mode has no Glade \"{id}\".", nameof(id));

    public GladeCoverRecord GetCover(DefinitionId id) => Covers.FirstOrDefault(each => each.Id == id) ?? throw new ArgumentException($"The mode has no Glade Cover \"{id}\".", nameof(id));

    /// <summary>The thing <paramref name="id"/> that comes out of one of them; null when none does.</summary>
    public BurdenRecord? FindBurden(DefinitionId id) => EveryEffect.SelectMany(effect => effect.Burdens).FirstOrDefault(burden => burden.Id == id);

    /// <summary>The card <paramref name="id"/> that a Choice plays; null when none does.</summary>
    public CardRecord? FindCard(DefinitionId id) => EveryEffect.SelectMany(effect => effect.Cards).FirstOrDefault(card => card.Id == id);

    /// <summary>The least time it takes to get into a Glade as dangerous as <paramref name="danger"/>, in seconds.</summary>
    public int LeastOpenSecondsOf(GladeDanger danger) => Sets.Where(set => set.Danger == danger).Select(set => set.LeastOpenSeconds).DefaultIfEmpty().Max();

    /// <summary>
    /// The same without what makes no sense in <paramref name="economy"/>, such as Claims where nobody needs any: that falls away from what a Choice brings and from what a clock does, then each Choice that brings
    /// nothing any more, and then each Glade no crew can answer.
    /// </summary>
    internal GladesRecord For(EconomyRecord economy)
    {
        ValueList<EventEffect> Suited(ValueList<EventEffect> effects) => [.. effects.Where(effect => effect.WithParts().All(part => part.Suits(economy)))];
        GladeRecord Trimmed(GladeRecord glade)
        {
            ValueList<GladeChoiceRecord> choices = [.. glade.Choices.Select(choice => (Was: choice, Now: choice with { Effects = Suited(choice.Effects) }))
                .Where(each => each.Was.Effects.Count == 0 || each.Now.Effects.Count > 0).Select(each => each.Now)];
            return glade with
            {
                Choices = choices,
                AtOpen = Suited(glade.AtOpen),
                Clock = glade.Clock is GladeClockRecord clock ? clock with { AtEnd = Suited(clock.AtEnd), Leaves = [.. clock.Leaves.Where(left => choices.Any(choice => choice.Id == left))] } : null,
            };
        }

        return this with
        {
            Catalogue = [.. Catalogue.Select(Trimmed).Where(glade => glade.Choices.Any(choice => choice.IsPeaceful))],
            Parts = Parts is GladePartsRecord parts ? parts with { Twists = Suiting(parts.Twists), Tenants = Suiting(parts.Tenants), Grounds = Suiting(parts.Grounds), Prizes = Suiting(parts.Prizes) } : null,
        };

        ValueList<T> Suiting<T>(ValueList<T> all)
            where T : GladePartRecord => [.. all.Select(part => part.With(effect => effect.WithParts().All(each => each.Suits(economy)))).OfType<T>()];
    }

    /// <summary>The same with as many Glades as <paramref name="amount"/> says; null for none.</summary>
    public GladesRecord? With(GladeAmount amount) => amount switch
    {
        GladeAmount.Off => null,
        GladeAmount.Few => this with { Sets = [.. Sets.Select(set => set.With(set.Few)).OfType<GladeSetRecord>()] },
        GladeAmount.Many => this with { Sets = [.. Sets.Select(set => set.With(set.Many)).OfType<GladeSetRecord>()] },
        _ => this,
    };

    /// <summary>The same with none that is more dangerous than <paramref name="dangers"/> allows.</summary>
    public GladesRecord With(GladeDangers dangers) => dangers switch
    {
        GladeDangers.NoForbidden => this with { Sets = [.. Sets.Where(set => set.Danger < GladeDanger.Forbidden)] },
        GladeDangers.OnlyQuiet => this with { Sets = [.. Sets.Where(set => set.Danger == GladeDanger.Quiet)] },
        _ => this,
    };

    /// <summary><paramref name="mode"/> as it is played with <paramref name="amount"/> of its Glades, none more dangerous than <paramref name="dangers"/> allows.</summary>
    public static MatchModeRecord Apply(MatchModeRecord mode, GladeAmount amount, GladeDangers dangers)
    {
        ArgumentNullException.ThrowIfNull(mode);
        return mode.Glades is not GladesRecord glades || (amount == GladeAmount.Normal && dangers == GladeDangers.All) ? mode : mode with { Glades = glades.With(amount)?.With(dangers) };
    }
}

/// <summary>One kind of matched set: places that are fair to each other, all with the same danger.</summary>
public sealed record GladeSetRecord
{
    public GladeDanger Danger { get; init; } = GladeDanger.Quiet;

    /// <summary>Where they are. <see cref="PlaceSetRules.Cells"/> is the whole Glade with its Cover.</summary>
    public required PlaceSetRules Places { get; init; }

    /// <summary>How many cells thick the Cover is.</summary>
    public int Ring { get; init; }

    /// <summary>How many sets a match with few Glades has, and one with many.</summary>
    public int Few { get; init; }

    /// <summary>See <see cref="Few"/>.</summary>
    public int Many { get; init; }

    /// <summary>How long it takes at least to get in by whatever way, in seconds: time for whoever lives beside it to see it and come.</summary>
    public int LeastOpenSeconds { get; init; }

    internal GladeSetRecord? With(int sets) => sets < 1 ? null : this with { Places = Places with { Sets = sets, LeastSets = SimMath.Min(Places.LeastSets, sets) } };
}

/// <summary>What stands round a Glade: nobody walks or sees through it until a lane is open. How one opens it are the <see cref="Openings"/>, each a type of its own in Glades/Openings.</summary>
public sealed record GladeCoverRecord
{
    public required DefinitionId Id { get; init; }

    /// <summary>The worlds it grows in; empty for all.</summary>
    public ValueList<DefinitionId> Environments { get; init; } = [];

    /// <summary>What it is like, for what goes together (<see cref="GladePartsRecord.Clashes"/>).</summary>
    public ValueList<DefinitionId> Tags { get; init; } = [];

    /// <summary>What it is worth beside other Covers, in points: more for one that is easy to get through.</summary>
    public int Value { get; init; }

    /// <summary>The ways to open it, the plain one first.</summary>
    public ValueList<GladeOpening> Openings { get; init; } = [];

    /// <summary>True when people walk over it and only hide behind it from eyes: whoever goes in opens the Glade. No road can lie on it, so no Cart gets in.</summary>
    public bool CarriesPeople { get; init; }

    /// <summary>True when a Storm closes it again, wherever it was opened in another way than one that <see cref="GladeOpening.HoldsOpen"/>, with whoever is inside.</summary>
    public bool ClosesInStorm { get; init; }

    /// <summary>True when there is a gate in it (<see cref="GladeWay.GateCells"/>) that anybody can shut again once it was opened.</summary>
    public bool HasGate { get; init; }

    public GladeOpening? Find(DefinitionId? opening) => opening is DefinitionId id ? Openings.FirstOrDefault(each => each.Id == id) : Openings.FirstOrDefault();
}

/// <summary>How a crew answers a Glade: it pitches a Camp inside, and the first bar to fill wins.</summary>
public sealed record GladeCampRecord
{
    /// <summary>The building that is the Camp. It stands only in open Glades.</summary>
    public required DefinitionId Building { get; init; }

    /// <summary>How many of a crew make the bar fill faster.</summary>
    public int MostAtWork { get; init; } = 1;

    /// <summary>How long a bar stays as it is when its crew has left, in seconds. Then it goes down as fast as one crew filled it.</summary>
    public int StandsSeconds { get; init; }
}

/// <summary>How Survey parties answer Glades: each is called, one party of every Side goes with a loaded cart, and they choose in the order they arrive.</summary>
public sealed record GladeSurveyRecord
{
    /// <summary>When the first Glade is called, in seconds of match time.</summary>
    public int FirstSeconds { get; init; }

    /// <summary>How long from one call to the next, in seconds.</summary>
    public int EverySeconds { get; init; }

    /// <summary>How long before the call everybody hears which Glade it is, in seconds: time to load.</summary>
    public int NoticeSeconds { get; init; }

    /// <summary>How long after the call the last party can arrive, in seconds.</summary>
    public int StaySeconds { get; init; }

    /// <summary>How long the first party takes to open it, in seconds.</summary>
    public int OpenSeconds { get; init; }

    /// <summary>How long a party has to choose once it is its turn, in seconds.</summary>
    public int TurnSeconds { get; init; }

    /// <summary>How many parties get to choose.</summary>
    public int MostAnswers { get; init; }

    /// <summary>The most Goods on one cart.</summary>
    public int CartLoad { get; init; }

    /// <summary>How far a call and its notice stay from other news, in seconds.</summary>
    public int QuietSeconds { get; init; }

    /// <summary>How long before the Closing Bell the last one is over, in seconds.</summary>
    public int ClearBeforeBellSeconds { get; init; }
}

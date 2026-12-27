using System.Collections.Generic;
using System.Linq;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Events;
using NexusClash.Simulation.Events.Effects;

namespace NexusClash.Simulation.Glades;

/// <summary>
/// The parts that a Glade can be put together from, beside its Cover and its Centre (a <see cref="GladeRecord"/>), and how often that happens. Each part has tags and a value in points. What goes together is decided in one place
/// (<see cref="GladeFit"/>), from these and from what the parts do. A mode without it has only whole Glades.
/// </summary>
public sealed record GladePartsRecord
{
    /// <summary>How many of a hundred Glades are put together. The others stay as they were made, and Forbidden ones always do.</summary>
    public int CombinedPercent { get; init; }

    /// <summary>How many of a hundred of those have a Twist.</summary>
    public int TwistPercent { get; init; }

    /// <summary>How often in a hundred a Glade that is the same way for everybody gets a Centre with a Choice for a Faction in the match first.</summary>
    public int FavourPercent { get; init; }

    /// <summary>What all parts of a Glade are worth together at least, in points.</summary>
    public int LeastValue { get; init; }

    /// <summary>See <see cref="LeastValue"/>.</summary>
    public int MostValue { get; init; }

    /// <summary>How many Choices one Side can be shown: as many as fit on the card.</summary>
    public int MostChoices { get; init; } = 6;

    /// <summary>How many Camps have to find room beside what stands and lies in it.</summary>
    public int LeastCamps { get; init; } = 2;

    /// <summary>What can't be together.</summary>
    public ValueList<GladeClashRecord> Clashes { get; init; } = [];

    /// <summary>What one can notice at the edge of a changed Glade, whatever changed it.</summary>
    public ValueList<GladeHintRecord> Hints { get; init; } = [];

    public ValueList<GladeTwistRecord> Twists { get; init; } = [];

    public ValueList<GladeTenantRecord> Tenants { get; init; } = [];

    public ValueList<GladeGroundRecord> Grounds { get; init; } = [];

    public ValueList<GladePrizeRecord> Prizes { get; init; } = [];

    internal IEnumerable<GladePartRecord> All => [.. Twists, .. Tenants, .. Grounds, .. Prizes];

    internal IEnumerable<GladeChoiceRecord> Choices => Tenants.SelectMany(tenant => tenant.Choices);

    internal IEnumerable<EventEffect> AllEffects => All.SelectMany(part => part.Effects).Concat(Choices.SelectMany(choice => choice.Effects)).SelectMany(effect => effect.WithParts());

    internal GladeTwistRecord? TwistOf(DefinitionId? id) => Find(Twists, id);

    internal GladeTenantRecord? TenantOf(DefinitionId? id) => Find(Tenants, id);

    internal GladeGroundRecord? GroundOf(DefinitionId? id) => Find(Grounds, id);

    internal GladePrizeRecord? PrizeOf(DefinitionId? id) => Find(Prizes, id);

    private static T? Find<T>(ValueList<T> parts, DefinitionId? id)
        where T : GladePartRecord => id == null ? null : parts.FirstOrDefault(part => part.Id == id) ?? throw new System.ArgumentException($"The mode has no Glade part \"{id}\".", nameof(id));
}

/// <summary>Two tags that no Glade has at once.</summary>
public sealed record GladeClashRecord(DefinitionId One, DefinitionId Other);

/// <summary>A sign that something is different in a Glade. It is there for every part with one of its <paramref name="Tags"/>, so it tells nobody which it is.</summary>
public sealed record GladeHintRecord(DefinitionId Sign, ValueList<DefinitionId> Tags);

/// <summary>A part of a Glade.</summary>
public abstract record GladePartRecord
{
    public required DefinitionId Id { get; init; }

    public ValueList<DefinitionId> Tags { get; init; } = [];

    /// <summary>What it is worth, in points; below 0 for what makes a Glade worse.</summary>
    public int Value { get; init; }

    /// <summary>How likely it is beside the others of its kind; 0 for never.</summary>
    public int Weight { get; init; } = 1;

    /// <summary>The worlds it is in; empty for all.</summary>
    public ValueList<DefinitionId> Environments { get; init; } = [];

    /// <summary>All it does, beside its own Choices.</summary>
    internal abstract IEnumerable<EventEffect> Effects { get; }

    /// <summary>The same with only the effects for which <paramref name="suits"/> is true; null when nothing is left of it.</summary>
    internal abstract GladePartRecord? With(System.Func<EventEffect, bool> suits);
}

/// <summary>One changed rule. It has one of these, and the rest as they are when nothing is changed.</summary>
public sealed record GladeTwistRecord : GladePartRecord
{
    /// <summary>What one Choice still costs, and how much of its time it takes, in hundredths, as somebody began it; 100 when nobody did.</summary>
    public int BegunPercent { get; init; } = 100;

    /// <summary>True when the Glade is one with that of a rival: whatever is chosen, runs out or wakes in one does so in the other.</summary>
    public bool IsTwin { get; init; }

    /// <summary>How long after it was opened the Cover closes again, once, in seconds; 0 for never.</summary>
    public int ClosesAfterSeconds { get; init; }

    /// <summary>For how long after a Storm began crews can work there, in seconds; 0 for always.</summary>
    public int StormSeconds { get; init; }

    /// <summary>True when one of its white stones lies in the grass: whoever counts those that stand counts one too few.</summary>
    public bool HasFallenStone { get; init; }

    /// <summary>True when something else lives there too (<see cref="GladePartsRecord.Tenants"/>).</summary>
    public bool HasTenant { get; init; }

    /// <summary>What a gentle Choice brings as well, as somebody watches.</summary>
    public ValueList<EventEffect> ForGentle { get; init; } = [];

    /// <summary>What a rude Choice brings as well.</summary>
    public ValueList<EventEffect> ForRude { get; init; } = [];

    internal bool IsWatched => ForGentle.Count > 0 || ForRude.Count > 0;

    internal override IEnumerable<EventEffect> Effects => ForGentle.Concat(ForRude);

    internal override GladePartRecord? With(System.Func<EventEffect, bool> suits) =>
        !IsWatched ? this : this with { ForGentle = [.. ForGentle.Where(suits)], ForRude = [.. ForRude.Where(suits)] } is { IsWatched: true } left ? left : null;
}

/// <summary>A second, smaller danger that lives in a Glade. It has answers of its own, which leave the others, and goes when somebody gives one of those.</summary>
public sealed record GladeTenantRecord : GladePartRecord
{
    /// <summary>What happens as soon as the Glade is open.</summary>
    public ValueList<EventEffect> AtOpen { get; init; } = [];

    /// <summary>Its own Choices: whoever gives one of them is rid of it.</summary>
    public ValueList<GladeChoiceRecord> Choices { get; init; } = [];

    /// <summary>What every other Choice brings as well while it lives there.</summary>
    public ValueList<EventEffect> Bothers { get; init; } = [];

    /// <summary>True for creatures that any answer drives off, also one that leaves the other Choices.</summary>
    internal bool GoesWithAnyAnswer => Bothers.Any(effect => effect is DirectCreatures);

    /// <summary>How long a crew takes for every other Choice while it lives there, in hundredths of the usual time.</summary>
    public int TimePercent { get; init; } = 100;

    internal override IEnumerable<EventEffect> Effects => AtOpen.Concat(Bothers);

    internal override GladePartRecord? With(System.Func<EventEffect, bool> suits) => this with
    {
        AtOpen = [.. AtOpen.Where(suits)],
        Bothers = [.. Bothers.Where(suits)],
        Choices = [.. Choices.Select(choice => choice with { Effects = [.. choice.Effects.Where(suits)] }).Where(choice => choice.Effects.Count > 0)],
    } is { Choices.Count: > 0 } left ? left : null;
}

/// <summary>What lies open on the ground of a Glade from the start, whoever answers it.</summary>
public sealed record GladeGroundRecord : GladePartRecord
{
    public ValueList<Events.Effects.OpenDeposit> Deposits { get; init; } = [];

    internal override IEnumerable<EventEffect> Effects => Deposits;

    internal override GladePartRecord? With(System.Func<EventEffect, bool> suits) => this with { Deposits = [.. Deposits.Where(deposit => suits(deposit))] } is { Deposits.Count: > 0 } left ? left : null;
}

/// <summary>A small extra that comes with every Choice.</summary>
public sealed record GladePrizeRecord : GladePartRecord
{
    public ValueList<EventEffect> Gives { get; init; } = [];

    internal override IEnumerable<EventEffect> Effects => Gives;

    internal override GladePartRecord? With(System.Func<EventEffect, bool> suits) => this with { Gives = [.. Gives.Where(suits)] } is { Gives.Count: > 0 } left ? left : null;
}

/// <summary>How a Choice looks to whoever lives beside the Glade.</summary>
public enum GladeManner
{
    None = 0,
    Gentle = 1,
    Rude = 2,
}

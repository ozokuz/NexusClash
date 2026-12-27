using System.Collections.Generic;
using System.Linq;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Events;
using NexusClash.Simulation.Goods;

namespace NexusClash.Simulation.Glades;

/// <summary>
/// What is inside a Glade: how dangerous it is, the second sign one can hear outside, the Choices, and what happens when nobody answers. It is put together from parts, so a new one is data wherever its parts exist;
/// nothing compares its <see cref="Id"/>.
/// </summary>
public sealed record GladeRecord
{
    public required DefinitionId Id { get; init; }

    /// <summary>How many white stones stand at its edge. It is only put where a set of that danger is.</summary>
    public GladeDanger Danger { get; init; } = GladeDanger.Quiet;

    /// <summary>What stands in its middle, where several Glades of the catalogue are the same place with something else inside: only one of them is drawn, and they are as likely together as any other Glade. Null for one that is a place of its own.</summary>
    public DefinitionId? Centre { get; init; }

    /// <summary>What it is like, for what goes together (<see cref="GladePartsRecord.Clashes"/>).</summary>
    public ValueList<DefinitionId> Tags { get; init; } = [];

    /// <summary>What it is worth beside others of its danger, in points.</summary>
    public int Value { get; init; }

    /// <summary>The place it is, whatever is inside: none comes twice in a match.</summary>
    internal DefinitionId Place => Centre ?? Id;

    /// <summary>How many parties can answer it, where Survey parties are called; 0 for what the mode says.</summary>
    public int MostAnswers { get; init; }

    /// <summary>The second sign. Several Glades can have the same one.</summary>
    public DefinitionId Sign { get; init; }

    /// <summary>How many cells what stands in its middle covers along x and along z; 0 when nothing is in the way.</summary>
    public int WidthCells { get; init; }

    /// <summary>See <see cref="WidthCells"/>.</summary>
    public int DepthCells { get; init; }

    public ValueList<GladeChoiceRecord> Choices { get; init; } = [];

    /// <summary>What happens some time after it was opened, unless somebody answers before; null for one that waits for ever.</summary>
    public GladeClockRecord? Clock { get; init; }

    /// <summary>True when what is inside shows the way to the nearest Perilous Glade.</summary>
    public bool PointsToPeril { get; init; }

    /// <summary>What happens as soon as it is open.</summary>
    public ValueList<EventEffect> AtOpen { get; init; } = [];

    /// <summary>The worlds it is in; empty for all.</summary>
    public ValueList<DefinitionId> Environments { get; init; } = [];

    /// <summary>The Formats it is in; empty for all.</summary>
    public ValueList<MatchFormat> Formats { get; init; } = [];

    public bool Fits(DefinitionId environment, MatchFormat format) => (Environments.Count == 0 || Environments.Contains(environment)) && (Formats.Count == 0 || Formats.Contains(format));

    /// <summary>The place of <paramref name="choice"/> in <see cref="Choices"/>; -1 when it isn't one of them.</summary>
    internal int NumberOf(DefinitionId choice)
    {
        for (int i = 0; i < Choices.Count; i++)
        {
            if (Choices[i].Id == choice)
            {
                return i;
            }
        }

        return -1;
    }

    public GladeChoiceRecord? Find(DefinitionId? choice) => Choices.FirstOrDefault(each => each.Id == choice);

    internal IEnumerable<EventEffect> AllEffects => AtOpen.Concat(Choices.SelectMany(choice => choice.Effects)).Concat(Clock?.AtEnd ?? []).SelectMany(effect => effect.WithParts());
}

/// <summary>One answer to a Glade. Only one can be given, or as many as the mode lets parties give.</summary>
public sealed record GladeChoiceRecord
{
    public required DefinitionId Id { get; init; }

    /// <summary>How many it takes at the Camp. A Survey party is always enough.</summary>
    public int Crew { get; init; }

    /// <summary>How long that many take, in seconds.</summary>
    public int Seconds { get; init; }

    public ValueList<GladePriceRecord> Price { get; init; } = [];

    /// <summary>The Faction that alone sees this Choice and can make it; null for one that everybody can.</summary>
    public DefinitionId? Faction { get; init; }

    /// <summary>How it looks to whoever lives beside the Glade (<see cref="GladeTwistRecord.ForGentle"/>).</summary>
    public GladeManner Manner { get; init; }

    /// <summary>
    /// The least of the price a Survey party can put down for it, or all that is missing; 0 when the first has to pay all. Several Sides pay for such a Choice one after the other, whoever paid gets all of what it brings, and what was
    /// put down for one that nobody finished comes home.
    /// </summary>
    public int LeastShare { get; init; }

    /// <summary>True when two Sides can give it together: each pays half and gets half.</summary>
    public bool CanShare { get; init; }

    /// <summary>The kind of people one deals with here. A Side those don't talk to can't choose it. Null when nobody is asked.</summary>
    public DefinitionId? TalksTo { get; init; }

    /// <summary>How many fighters it takes in place of a crew, all of one Side, who stand in the Glade for its <see cref="Seconds"/> without a Camp; 0 for an answer without force.</summary>
    public int Fighters { get; init; }

    /// <summary>How far from the Glade those can stand, in metres.</summary>
    public float FightersReach { get; init; }

    /// <summary>True for the answer of whoever beats the last creature of the Glade. Nobody chooses it at a Camp.</summary>
    public bool BeatsCreatures { get; init; }

    /// <summary>True when the crew has to stay from when its bar is full until the clock runs out, and only then has given its answer.</summary>
    public bool HoldsToClock { get; init; }

    /// <summary>True for an answer without force: a crew at a Camp or a Survey party can give it.</summary>
    public bool IsPeaceful => Fighters == 0 && !BeatsCreatures;

    /// <summary>True when one and the same crew has to be there from start to end: the bar is empty as soon as it isn't, and more people don't help.</summary>
    public bool KeepsCrew { get; init; }

    /// <summary>True when the clock runs out at once if anybody moves inside the Glade while a crew works for it.</summary>
    public bool NeedsStillness { get; init; }

    /// <summary>For how long after a Storm began its bar fills, in seconds; 0 for always.</summary>
    public int StormSeconds { get; init; }

    /// <summary>True when it can only be chosen once there are two lanes.</summary>
    public bool NeedsSecondLane { get; init; }

    /// <summary>How many can be at work for it unharmed: whoever is one too many comes out hurt. 0 for no limit.</summary>
    public int MostCrew { get; init; }

    /// <summary>True when the other Choices are left after it.</summary>
    public bool LeavesOthers { get; init; }

    /// <summary>How often it can be given: by one crew after another in one Camp, or by as many parties.</summary>
    public int Times { get; init; } = 1;

    /// <summary>What it brings, each a type of its own (<see cref="EventEffect"/>).</summary>
    public ValueList<EventEffect> Effects { get; init; } = [];
}

/// <summary>What a Choice costs: a Good, and a certain second one for a Map on which not every Side can make the first.</summary>
public sealed record GladePriceRecord(DefinitionId Good, int Amount)
{
    public GoodAmount? Otherwise { get; init; }

    /// <summary>Of which Goods it is the one that the Side has least of when it makes the Choice, in place of a Good that is the same for everybody; empty for one that is.</summary>
    public ValueList<DefinitionId> Scarcest { get; init; } = [];
}

/// <summary>What happens to an open Glade that nobody answers. Where Survey parties are called it is what happens when none of them does, and needs no time of its own.</summary>
public sealed record GladeClockRecord
{
    /// <summary>How long after it was opened, in seconds.</summary>
    public int Seconds { get; init; }

    /// <summary>The same in whole Weather cycles, for a mode that has them.</summary>
    public int WeatherCycles { get; init; }

    /// <summary>True when it runs out with the first Storm that begins after that time.</summary>
    public bool AtStorm { get; init; }

    public ValueList<EventEffect> AtEnd { get; init; } = [];

    /// <summary>The Choices that are left then; none when it is over.</summary>
    public ValueList<DefinitionId> Leaves { get; init; } = [];
}

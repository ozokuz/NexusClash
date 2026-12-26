using NexusClash.Simulation.Goods;

namespace NexusClash.Simulation.Definitions;

/// <summary>
/// What a Side can do for a Breakthrough: what happens, which is all that the rules report (Match.Deeds.cs). How often, how much, in what time and where are the other fields of its
/// <see cref="DeedRecord"/>. Each says what is counted, and in brackets what "one of" means and what tells different ones apart. Resources hold the numbers: append only.
/// </summary>
public enum DeedKind
{
    None = 0,

    /// <summary>How many of its production buildings stand still for want of Goods, every second.</summary>
    StandWithoutGoods = 1,

    /// <summary>It took the last of a Deposit.</summary>
    EmptyDeposit = 2,

    /// <summary>How many of its buildings that use power work while no Generator of its own burns anything, every second.</summary>
    WorkWithoutGenerators = 3,

    /// <summary>A building of its own burned down or blew up.</summary>
    LoseToFire = 4,

    /// <summary>An enemy or a Storm damaged a building of its own (one of: whoever did it; different: the building).</summary>
    HaveBuildingDamaged = 5,

    /// <summary>How many finished production buildings it has of the type it has most of, every second.</summary>
    OwnOfOneType = 6,

    /// <summary>A crew works, every second (one of: the building; it is another once anybody leaves).</summary>
    KeepCrew = 7,

    /// <summary>A production building works, every second (one of: the building).</summary>
    KeepWorking = 8,

    /// <summary>A Worker brought a load: how far from where it took it, in percent of the longer side of the Map.</summary>
    CarryFar = 9,

    /// <summary>A Cart was destroyed with a load, or a road was cut under one.</summary>
    LoseLoadedCart = 10,

    /// <summary>Robbers took the load of a Cart, or destroyed the Cart with it.</summary>
    LoseLoadToRobbers = 11,

    /// <summary>A Worker brought a load (different: the Worker).</summary>
    BringLoad = 12,

    /// <summary>How many levels of the ground its roads join on which it has buildings, every second.</summary>
    JoinLevels = 13,

    /// <summary>Goods came to a place of its own that no road reaches.</summary>
    SupplyWithoutRoad = 14,

    /// <summary>A building used up Goods that were carried in by hand: how many (one of: the building and the Good). A Cart that brings any starts it anew.</summary>
    UseWhatWasCarried = 15,

    /// <summary>How many different Goods it has, every second.</summary>
    HoldGoods = 16,

    /// <summary>It finished a building soon after it placed it: how many different Goods that took.</summary>
    BuildQuickly = 17,

    /// <summary>Those who eat found nothing to eat.</summary>
    RunOutOfFood = 18,

    /// <summary>The battery of one of its Units ran flat (different: the Unit).</summary>
    RunOutOfPower = 19,

    /// <summary>It lost a Unit, however that happened.</summary>
    LoseUnit = 20,

    /// <summary>An enemy killed a Unit of its own.</summary>
    LoseUnitInFight = 21,

    /// <summary>A Storm hit a building of its own (different: the building).</summary>
    HaveBuildingHitByStorm = 22,

    /// <summary>A Storm destroyed a building of its own.</summary>
    LoseBuildingToStorm = 23,

    /// <summary>It gathered Goods from a Deposit outside the circle of every HQ of its own: how many.</summary>
    GatherOutside = 24,

    /// <summary>A Storm ended that found none of its people in the open and damaged none of its buildings.</summary>
    PassStormUnharmed = 25,

    /// <summary>It emptied something that catches what a Storm brings.</summary>
    EmptyCatcher = 26,

    /// <summary>A Storm ended that had caught Units in the open: how many of them still live.</summary>
    StayInTheOpen = 27,

    /// <summary>It found a Deposit that lies nearer to an enemy's first HQ than to its own.</summary>
    FindFarDeposit = 28,

    /// <summary>How many of its Units are more than half the Map away from its HQ, every second.</summary>
    StayFarAway = 29,

    /// <summary>It gave another Side or a Trader Goods for something (different: the Good).</summary>
    TradeGood = 30,

    /// <summary>It made a deal with somebody (different: with whom).</summary>
    TradeWith = 31,

    /// <summary>An enemy fighter is within sight of its HQ.</summary>
    SeeEnemyFromHq = 32,

    /// <summary>A place far from its HQ was attacked and still stands (one of: the place).</summary>
    HoldFarPlace = 33,

    /// <summary>An enemy destroyed a building of its own.</summary>
    LoseBuildingToEnemy = 34,

    /// <summary>It sees into a building of a rival's colony (one of: the rival).</summary>
    SeeRivalColony = 35,

    /// <summary>It destroyed a Cart with a load (one of: whose it was).</summary>
    DestroyLoadedCart = 36,

    /// <summary>It opened a Glade.</summary>
    OpenGlade = 37,

    /// <summary>It answered a Perilous Glade in time, and nobody was hurt.</summary>
    AnswerGladeUnharmed = 38,

    /// <summary>It carried something out of a Glade in which a rival has a Camp.</summary>
    CarryFromRivalsGlade = 39,

    /// <summary>It brought what a Perilous Glade eats or burns, and left without attacking.</summary>
    FeedGlade = 40,

    /// <summary>It emptied a Glade: 1, and enough for any Breakthrough when it is the first that anybody emptied of the worst.</summary>
    EmptyGlade = 41,

    /// <summary>It helped a settlement that asked.</summary>
    HelpSettlement = 42,

    /// <summary>It is better known than every other Side, every second.</summary>
    LeadRenown = 43,
}

/// <summary>How what is reported of a deed adds up. Resources hold the numbers: append only.</summary>
public enum DeedTally
{
    /// <summary>All of it together.</summary>
    Sum = 0,

    /// <summary>Only the most at one time.</summary>
    Most = 1,

    /// <summary>How many different ones, however often each.</summary>
    Different = 2,
}

/// <summary>In what time a deed has to be done. Resources hold the numbers: append only.</summary>
public enum DeedSpan
{
    /// <summary>At any time since the match began.</summary>
    Match = 0,

    /// <summary>In any <see cref="DeedRecord.Seconds"/>.</summary>
    Within = 1,

    /// <summary>For <see cref="DeedRecord.Seconds"/> on end, for what is reported every second.</summary>
    Held = 2,

    /// <summary>In one Storm.</summary>
    Storm = 3,

    /// <summary>In one Storm, of buildings that still stand when it is over.</summary>
    StormSurvived = 4,
}

/// <summary>
/// A deed that brings a Side a Breakthrough: "lose two Units in one Storm" is <see cref="DeedKind.LoseUnit"/>, 2, <see cref="DeedSpan.Storm"/>. It counts from the first tick of the
/// match. What a Side does to itself or its Team never counts.
/// </summary>
/// <param name="Kind">What happens.</param>
/// <param name="Amount">How much of it is enough.</param>
public sealed record DeedRecord(DeedKind Kind, int Amount = 1)
{
    public DeedTally Tally { get; init; }

    public DeedSpan Span { get; init; }

    /// <summary>For <see cref="DeedSpan.Within"/> and <see cref="DeedSpan.Held"/>, and how long <see cref="DeedKind.BuildQuickly"/> may take.</summary>
    public int Seconds { get; init; }

    /// <summary>All of it has to come from one: one building, one Unit, one rival, as the <see cref="Kind"/> says.</summary>
    public bool IsOfOne { get; init; }

    /// <summary>Two of the same one count as two only when it was left in peace for so many seconds between them; 0 for no such rule.</summary>
    public int SecondsApart { get; init; }

    /// <summary>For <see cref="DeedKind.StayFarAway"/>: farther than so much of the longer side of the Map, in percent.</summary>
    public int AwayPercent { get; init; }

    /// <summary>Only with one of these Goods; empty for any, and for a deed without Goods.</summary>
    public ValueList<DefinitionId> Goods { get; init; } = [];

    /// <summary>What a counter of it goes up to.</summary>
    public int Goal => Span == DeedSpan.Held ? Seconds : Amount;
}

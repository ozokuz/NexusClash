using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Tests.Shared.Scenarios;
using NexusClash.Simulation.Views;
using Xunit;

namespace NexusClash.Simulation.Tests.Shared;

/// <summary>A <see cref="TestColonies"/> match with a tree of its own, which takes seconds to study, and what a player does with it.</summary>
internal static class TestResearch
{
    public static readonly DefinitionId Hall = new("study_hall");
    public static readonly DefinitionId Granary = new("granary");
    public static readonly DefinitionId Shelter = new("shelter");
    public static readonly DefinitionId First = new("first");
    public static readonly DefinitionId Second = new("second");
    public static readonly DefinitionId Third = new("third");

    public static readonly DefinitionId Observatory = new("observatory");
    public static readonly DefinitionId Range = new("testing_range");
    public static readonly DefinitionId Vault = new("archive_vault");
    public static readonly DefinitionId Laboratory = new("field_laboratory");
    public static readonly DefinitionId Sample = new("sample");

    /// <summary>The Knowledge of each technology here: with the test's pace, that of this many seconds with a whole crew.</summary>
    public const int Knowledge = 10;

    /// <summary>What makes a technology cheaper here: the shipped shares, and Hearsay after five seconds.</summary>
    public static readonly ResearchRecord Rules = new()
    {
        AnnouncedFromTier = LongTiers.Capital,
        BreakthroughPerMille = 500,
        Hearsay = new HearsayRecord(Seconds: 5, PerMille: 250, Sides: 2),
        OldAfterTiers = 2,
        OldSpeedPerMille = 2000,
        CopySeconds = 5,
        Samples = new SampleRecord(Sample, Knowledge: 4, Room: 3),
    };

    /// <summary>What every paper is like.</summary>
    private static readonly GoodRecord _paper = new() { Id = new DefinitionId("paper"), IsPaper = true };

    /// <summary>Two ways at a fork, which open a Granary and a Shelter, and a third that needs the second.</summary>
    public static TechnologyRecord[] Fork() =>
        [Technology(First, Granary) with { ForkPartner = Second }, Technology(Second, Shelter) with { ForkPartner = First }, Technology(Third, TestColonies.Depot, Second)];

    /// <summary>A technology of the first Tier that opens a <paramref name="building"/>, without Goods.</summary>
    public static TechnologyRecord Technology(DefinitionId id, DefinitionId building, params DefinitionId[] needs) =>
        new() { Id = id, Knowledge = Knowledge, Needs = [.. needs], Effects = [new OpenContent([building])] };

    /// <summary>Two that open something, and a third that needs the first.</summary>
    public static TechnologyRecord[] Three() =>
        [Technology(First, Granary), Technology(Second, Shelter), Technology(Third, TestColonies.Depot, First)];

    /// <summary>A colony where everybody can learn <paramref name="technologies"/>, the last Tier is announced, and its Faction has <paramref name="own"/> too.</summary>
    public static Match Begin(IReadOnlyList<TechnologyRecord> technologies, IReadOnlyList<TechnologyRecord>? own = null, int tier = LongTiers.Outpost, bool fogOfWar = false) =>
        TestColonies.BeginWith(whole => With(whole, technologies, own), tier: tier, fogOfWar: fogOfWar);

    public static MatchDefinitions With(MatchDefinitions whole, IReadOnlyList<TechnologyRecord> technologies, IReadOnlyList<TechnologyRecord>? own = null) => whole.With(
        goods: [.. whole.Goods.Where(good => !good.IsPaper && good.Id != Sample), _paper, new GoodRecord { Id = Sample }],
        buildings: [.. whole.Buildings.Where(building => building.Id != Hall && !_learning.Contains(building.Id)), .. LearningBuildings(whole.GetBuilding(Hall))],
        modes: [.. whole.Modes.Select(mode => mode.Id == TestColonies.Mode ? mode with { Buildings = [.. mode.Buildings.Where(id => !_learning.Contains(id)), .. _learning], Research = Rules with { Technologies = [.. technologies] } } : mode)],
        factions: [.. whole.Factions.Select(faction => faction.Id == ShippedElarans.Id ? faction with { Technologies = [.. own ?? []] } : faction)]);

    private static readonly DefinitionId[] _learning = [Observatory, Range, Vault, Laboratory];

    /// <summary>A hall that a whole crew learns a Knowledge a second in, twice that when it is great, and the other buildings to learn from, made of the hall with numbers of their own.</summary>
    private static BuildingRecord[] LearningBuildings(BuildingRecord hall) =>
    [
        hall with { Study = new StudyRecord(60f) { Greater = new GreatStudyRecord { Seconds = 1, KnowledgePerMinute = 120f, Places = 2, Desks = 2, ComfortSeconds = 4, DullPerMille = 500 } } },
        hall with { Id = Observatory, Study = null, Sky = new SkyRecord(OmenKnowledge: 6, StormKnowledge: 20, HitPerMille: 1000, HitHarm: 40) },
        hall with { Id = Range, Study = new StudyRecord(0f) { Tests = [new(ShippedGoods.Mana, 5, Seconds: 5, Knowledge: 5), new(ShippedGoods.Metal, 1, Seconds: 5, Knowledge: 20)] } },
        hall with { Id = Vault, Study = null, Crew = null, Places = 0, Archive = new ArchiveRecord(8) },
        hall with { Id = Laboratory, Study = null, Expedition = new ExpeditionRecord(Reach: 6f, Seconds: 5, PackSeconds: 1, CarrySpeed: 0.6f, SetUpCells: 16) },
    ];

    /// <summary>A finished hall of Cyan's with a whole crew in it.</summary>
    public static EntityId CrewedHall(Match match, float z = 0f, float x = -4f)
    {
        EntityId hall = match.AddBuilding(SideId.Cyan, Hall, new Vector3(x, 0f, z));
        TestColonies.Crew(match, hall);
        return hall;
    }

    public static OrderRejection Study(Match match, EntityId hall, DefinitionId technology) => Give(match, MatchOrder.Study(SideId.Cyan, hall, technology));

    public static OrderRejection Queue(Match match, DefinitionId technology) => Give(match, MatchOrder.QueueStudy(SideId.Cyan, technology));

    public static OrderRejection Give(Match match, MatchOrder order) => TestMatches.Order(match, SideId.Cyan, order).Rejection;

    public static ResearchNotesView NotesOf(Match match) => TestTiers.SideAsSeenBy(match, SideId.Cyan).Research!.Notes!;

    /// <summary>What Cyan pays for <paramref name="technology"/> and how far it is with its Breakthrough.</summary>
    public static TechnologyNoteView NoteOf(Match match, DefinitionId technology) => NotesOf(match).Of(match.RightsOf(SideId.Cyan).Research!, NumberOf(match, technology));

    /// <summary>Cyan loses one of its Workers, by nobody's hand.</summary>
    public static void LoseWorker(Match match) => Assert.Equal(OrderRejection.None, Give(match, MatchOrder.DebugDestroy(SideId.Cyan, TestColonies.WorkersOf(match)[0])));

    public static bool Knows(Match match, DefinitionId technology) => NotesOf(match).Known.Contains(NumberOf(match, technology));

    /// <summary>What Cyan has begun of <paramref name="technology"/>; null for nothing.</summary>
    public static StudyView? StudyOf(Match match, DefinitionId technology) => NotesOf(match).Studies.FirstOrDefault(study => study.Technology == NumberOf(match, technology));

    /// <summary>What the queue holds, by name.</summary>
    public static DefinitionId[] QueueOf(Match match) => [.. NotesOf(match).Queue.Select(number => match.RightsOf(SideId.Cyan).Research![number].Id)];

    public static int NumberOf(Match match, DefinitionId technology) => match.RightsOf(SideId.Cyan).Research!.NumberOf(technology)!.Value;

    /// <summary>What placing a <paramref name="building"/> is refused with.</summary>
    public static OrderRejection Place(Match match, DefinitionId building) => TestMatches.Place(match, SideId.Cyan, building, new Vector3(-20f, 0f, 20f)).Rejection;

    public static void Run(Match match, int seconds) => TestMatches.RunTicks(match, seconds * TickRate.TicksPerSecond);
}

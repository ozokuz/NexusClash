using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using NexusClash.App;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Events;
using NexusClash.Simulation.Events.Contests;
using NexusClash.Simulation.Events.Contests.Egg;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Roads;
using NexusClash.Simulation.Views;
using NexusClash.Simulation.Weather;
using NexusClash.Ui.Hud.Panels;
using NexusClash.World;

namespace NexusClash.Tools;

/// <summary>Stages each Map event of Long Combined for the parity screenshot set (see <see cref="ParityShotStaging"/>), in the middle of what one does there.</summary>
internal static partial class LongEventStaging
{
    public const string ShotPrefix = "hud_long_event_";

    /// <summary>What a shot of the end of an event is called after its id.</summary>
    private const string EndSuffix = "_end";

    /// <summary>The one event that opens in the Omen and is over with its Storm.</summary>
    private const string ComesInOmen = "egg_mother_in_town";

    private static readonly DefinitionId _depot = new("depot");
    private static readonly DefinitionId _worker = new("human_worker");

    /// <summary>From what a shot shows to its middle, so that the event's card doesn't lie over it.</summary>
    private static readonly Vector3 _besideTheCard = new(5f, 0f, 0f);

    /// <summary>Plays each event on from its Call, and returns where to look.</summary>
    private static readonly SortedDictionary<string, Func<MatchController, Vector3, Vector3>> _events = new(StringComparer.Ordinal)
    {
        ["boar_year"] = PlayHerd,
        ["champions_ring"] = PlayRing,
        ["company_bankrupt_long"] = PlayAuction,
        ["company_better_offer_long"] = (match, place) => MeetWhoComes(match, place, 5),
        ["company_leaves_long"] = FetchCrate,
        ["company_sells_plots_long"] = LookAtPlot,
        ["company_shops_long"] = LookAtPlot,
        ["company_town_long"] = LookAtPlot,
        ["egg_hatches_at_home"] = (match, place) => BringTo(match, place, "meat", 25, "meat", 10, 40),
        ["egg_hatches_in_crater"] = (_, place) => place,
        ["egg_mother_and_owners"] = (match, place) => MeetWhoComes(match, place, 20),
        ["egg_mother_at_crater"] = (match, place) => MeetWhoComes(match, place, 5),
        [ComesInOmen] = (match, place) => MeetWhoComes(match, place, 40),
        ["egg_offered_back"] = (match, place) => BringTo(match, place, "planks", 5, "planks", 5, 20),
        ["cracked_dam"] = (match, place) => BringTo(match, place, "stone", 25, "stone", 10, 40),
        ["heir_and_envoys"] = (match, place) => MeetWhoComes(match, place, 30),
        ["heir_and_host"] = (match, place) => MeetWhoComes(match, place, 15),
        ["heir_crowned"] = SeeCoronation,
        ["heir_finds_host"] = MeetHeir,
        ["heir_judged"] = (match, place) => MeetWhoComes(match, place, 30),
        ["heir_opens_shop"] = (match, place) => BringTo(match, place, "planks", 6, "planks", 2, 25),
        ["keep_in_the_weather"] = PlayKeep,
        ["paymasters_wagon"] = PlayWagons,
        ["question_machine"] = PlayMachine,
        ["refugee_column"] = PlayRefugees,
        [RoadEater] = PlayRoadEater,
        ["singing_seam"] = PlaySeam,
        ["stalled_colossus"] = PlayColossus,
        ["the_company_long"] = Sign,
        ["the_egg"] = PlayEgg,
        ["the_heir"] = PlayHeir,
        ["truce_fair"] = PlayFair,
        ["two_keys"] = PlayKeys,
        ["walking_oak"] = PlayOak,
    };

    /// <summary>The ends worth a look of their own.</summary>
    private static readonly string[] _ends = ["cracked_dam", "singing_seam"];

    public static string[] Shots => [.. _events.Keys.Select(id => ShotPrefix + id), .. _ends.Select(id => ShotPrefix + id + EndSuffix)];

    private static string EventOf(string shotId) => shotId[ShotPrefix.Length..].Replace(EndSuffix, string.Empty, StringComparison.Ordinal);

    private const string RoadEater = "road_eater";

    /// <summary>An Event seed with which <paramref name="mapEvent"/> is the first card of a match in <paramref name="format"/>; any for a step of a story, which is never first.</summary>
    public static int SeedFor(string mapEvent, DefinitionId environment, MatchFormat format = MatchFormat.OneVsOne)
    {
        MapEventsRecord events = Events;
        if (IsOfStory(new DefinitionId(mapEvent)))
        {
            return 1;
        }

        return Enumerable.Range(1, 5000).First(seed => events.Shuffled(environment, format, seed)[0].Id.Value == mapEvent);
    }

    private static MapEventsRecord Events => MatchConfig.FindMode(LongCombinedStaging.Mode)!.Events!.ToRecord();

    private static bool IsOfStory(DefinitionId mapEvent) => Events.Stories.Any(story => story.First == mapEvent || story.Later.Contains(mapEvent));

    public static void ChooseMatch(string shotId) => Choose(EventOf(shotId));

    /// <summary>Has the next match scene play Long Combined with <paramref name="mapEvent"/> as its first event.</summary>
    public static void Choose(string mapEvent)
    {
        MatchSettings settings = LongCombinedStaging.SettingsFor(onMineralPlanet: mapEvent == "singing_seam");
        if (mapEvent == RoadEater)
        {
            // It takes two Teams to send it away, so it never comes to a match of two.
            const MatchFormat format = MatchFormat.FreeForAllThree;
            settings = settings with { Format = format, Seats = MatchSeats.DefaultFor(format) };
        }

        SceneRoutes.EventSeed = SeedFor(mapEvent, settings.Environment, settings.Format);
        // Both have the Hero of the shot in the ring.
        DefinitionId elarans = new("elarans");
        LongCombinedStaging.Play(settings with { Factions = [.. MatchFormats.Sides(settings.Format).Select(_ => elarans)] });
    }

    public static Vector3 Stage(ArenaBuildResult arena, string shotId)
    {
        MatchController match = arena.MatchController;
        string id = EventOf(shotId);
        foreach (SideId side in new[] { SideId.Cyan, SideId.Orange })
        {
            // The machine explains only what another Side is a Tier ahead with.
            MatchStaging.SetTier(match, side, id == "question_machine" && side == SideId.Cyan ? TierStaging.Last - 1 : TierStaging.Last);
        }

        if (id == RoadEater)
        {
            LayRoad(match);
        }

        DefinitionId mapEvent = new(id);
        if (IsOfStory(mapEvent))
        {
            match.Simulation!.StageStory(mapEvent, SideId.Cyan, match.LastView!.Events!.Grounds[0].Position);
        }

        if (id == ComesInOmen)
        {
            // A child that has eaten, or she takes it away at once.
            MatchStaging.AddGoods(match, match.PlayerHq!.Id, StoreRole.Depot, [new GoodAmount(new DefinitionId("meat"), 60)]);
        }

        CallFirst(match, id == ComesInOmen);
        Vector3 place = PlaceOf(match);
        Vector3 at = _events[id](match, place);
        if (shotId.EndsWith(EndSuffix, StringComparison.Ordinal))
        {
            MatchStaging.SetWeather(match, WeatherPhase.Omen, 1f, match.LastView!.Weather!.Number);
            RunUntil(match, () => ContestOf(match) is not { Phase: 0 }, 400);
            match.RunTicks(4 * TickRate.TicksPerSecond);
        }

        return at + _besideTheCard;
    }

    public static void Settle(NavSceneRoot nav, string shotId)
    {
        nav.Hud!.Panels.Open(HudPanelTable.Events);
        nav.Hud.Notices.Refresh();
    }

    /// <summary>Plays the Weather on until the first event is open.</summary>
    /// <param name="inOmen">It opens in the Omen and is over with the Storm.</param>
    public static void CallFirst(MatchController match, bool inOmen = false)
    {
        int first = match.LastView!.Weather!.Number;
        for (int storm = first; storm < first + 4 && match.LastView!.Events!.Current == null; storm++)
        {
            // Of a Storm before the Rumour nothing: it would catch the people of the shot outside.
            MatchStaging.SetWeather(match, WeatherPhase.Omen, 60f, storm);
            RunUntil(match, () => match.LastView!.Events!.Current != null || match.LastView!.Weather!.Phase == WeatherPhase.Storm, 62);
        }

        MatchStaging.SetWeather(match, inOmen ? WeatherPhase.Calm : WeatherPhase.Storm, 2f, match.LastView!.Weather!.Number);
        RunUntil(match, () => ContestOf(match) != null, 900);
        match.RunTicks(2);
    }

    private static MapEventView? EventIn(MatchController match) => match.LastView!.Events!.Current ?? match.LastView!.Events!.LeftOpen;

    public static FieldView? ContestOf(MatchController match) => EventIn(match)?.Contest as FieldView;

    private static Vector3 PlaceOf(MatchController match) => match.LastView!.Events!.Grounds[EventIn(match)!.Grounds[0]].Position.ToGodot();

    public static void RunUntil(MatchController match, Func<bool> isThere, int seconds) => GladeStaging.RunUntil(match, isThere, seconds);

    /// <summary>So many of <paramref name="unit"/> near <paramref name="place"/>, each Side on its own edge.</summary>
    private static EntityId[] People(MatchController match, SideId side, Vector3 place, int count, DefinitionId? unit = null) =>
        [.. Enumerable.Range(0, count).Select(n => MatchStaging.SpawnUnit(match, side, unit ?? _worker, place + new Vector3(side == SideId.Cyan ? -3f : 3f, 0f, n + 2f)))];

    private static void Attend(MatchController match, SideId side, int spot, Vector3 place, int count, DefinitionId? unit = null) =>
        match.Submit(MatchOrder.AttendEvent(side, People(match, side, place, count, unit), EventIn(match)!.Id, spot));

    /// <summary>Puts a Depot of <paramref name="side"/> with <paramref name="amount"/> of <paramref name="good"/> beside <paramref name="place"/>, and has three Workers bring it over.</summary>
    private static void Bring(MatchController match, SideId side, Vector3 place, string good, int amount)
    {
        DefinitionId id = new(good);
        EntityId depot = MatchStaging.AddFinished(match, side, _depot, place + new Vector3(side == SideId.Cyan ? -10f : 10f, 0f, 6f));
        MatchStaging.AddGoods(match, depot, StoreRole.Depot, [new GoodAmount(id, amount)]);
        match.Submit(MatchOrder.DeliverToEvent(side, People(match, side, place + new Vector3(side == SideId.Cyan ? -4f : 4f, 0f, 4f), 3), EventIn(match)!.Id, id));
    }

    private static Vector3 BringTo(MatchController match, Vector3 place, string cyans, int cyan, string oranges, int orange, int seconds)
    {
        Bring(match, SideId.Cyan, place, cyans, cyan);
        Bring(match, SideId.Orange, place, oranges, orange);
        match.RunTicks(seconds * TickRate.TicksPerSecond);
        return place;
    }

    private static void Say(MatchController match, SideId side, int choice, Vector3 point = default) => match.Submit(MatchOrder.ChooseAtEvent(side, EventIn(match)!.Id, choice, point.ToNumerics()));

    private static Vector3 PlayHerd(MatchController match, Vector3 place)
    {
        Vector3 herd = ContestOf(match)!.Parts[0].Place.ToGodot();
        Attend(match, SideId.Cyan, TurnHerd.Herd, herd, 5);
        RunUntil(match, () => ContestOf(match) is not { Phase: (int)HerdPhase.Roams }, 60);
        match.RunTicks(24 * TickRate.TicksPerSecond);
        Say(match, SideId.Cyan, TurnHerd.Drive, Vector3.Zero);
        match.RunTicks(4 * TickRate.TicksPerSecond);
        return ContestOf(match)!.Parts[0].Place.ToGodot();
    }

    private static Vector3 PlayRing(MatchController match, Vector3 place)
    {
        DefinitionId hero = new("maren_vale");
        People(match, SideId.Cyan, place, 1, hero);
        People(match, SideId.Orange, place, 1, hero);
        match.RunTicks(6 * TickRate.TicksPerSecond);
        return place;
    }

    private static Vector3 PlayKeep(MatchController match, Vector3 place)
    {
        MatchStaging.SetWeather(match, WeatherPhase.Calm, 1f, match.LastView!.Weather!.Number);
        RunUntil(match, () => ContestOf(match) != null, 60);
        People(match, SideId.Cyan, place, 6);
        MatchStaging.SetWeather(match, WeatherPhase.Omen, 3f, match.LastView!.Weather!.Number);
        match.RunTicks(12 * TickRate.TicksPerSecond);
        return place;
    }

    private static Vector3 PlayWagons(MatchController match, Vector3 place)
    {
        match.RunTicks(40 * TickRate.TicksPerSecond);
        Vector3 wagon = ContestOf(match)!.Parts[0].Place.ToGodot();
        People(match, SideId.Cyan, wagon, 3);
        match.RunTicks(TickRate.TicksPerSecond);
        return wagon;
    }

    private static Vector3 PlayMachine(MatchController match, Vector3 place)
    {
        match.RunTicks(TickRate.TicksPerSecond);
        string food = ContestOf(match)!.Parts[1].Good!.Value.Value;
        string stones = ContestOf(match)!.Parts[2].Good!.Value.Value;
        return BringTo(match, place, food, 10, stones, 5, 25);
    }

    private static Vector3 PlayRefugees(MatchController match, Vector3 place)
    {
        match.RunTicks(TickRate.TicksPerSecond);
        Say(match, SideId.Cyan, 10);
        Say(match, SideId.Orange, 20);
        match.RunTicks(5 * TickRate.TicksPerSecond);
        return ContestOf(match)!.Parts[0].Place.ToGodot();
    }

    private static void LayRoad(MatchController match)
    {
        Vector3 hq = match.GetHq(SideId.Cyan)!.GlobalPosition;
        Vector3 inward = new(hq.X < 0f ? 1f : -1f, 0f, hq.Z < 0f ? 1f : -1f);
        EntityId home = match.PlayerHq!.Id;
        EntityId east = MatchStaging.AddFinished(match, SideId.Cyan, _depot, hq + (inward * new Vector3(20f, 0f, 0f)));
        MatchStaging.AddGoods(match, home, StoreRole.Depot, [new GoodAmount(new DefinitionId("planks"), 180)]);
        RoadStaging.LayFinished(match, RoadKind.Dirt, hq, hq + (inward * new Vector3(20f, 0f, 0f)));
        MatchStaging.AddLine(match, SideId.Cyan, home, east, new DefinitionId("planks"), null, 3);
        for (int i = 0; i < 4; i++)
        {
            MatchStaging.SpawnUnit(match, SideId.Cyan, _worker, hq + (inward * new Vector3(6f + i, 0f, 5f)));
            MatchStaging.AddCart(match, SideId.Cyan, home);
        }

        match.RunTicks(12 * TickRate.TicksPerSecond);
    }

    private static Vector3 PlayRoadEater(MatchController match, Vector3 place)
    {
        Attend(match, SideId.Cyan, 1, ContestOf(match)!.Parts[1].Place.ToGodot(), 4);
        RunUntil(match, () => ContestOf(match)!.Parts[0].State == 1, 90);
        match.RunTicks(TickRate.TicksPerSecond);
        // Past the worm, seen from the HQ, so that it stands below the offer card and not behind it.
        Vector3 worm = ContestOf(match)!.Parts[0].Place.ToGodot();
        return worm + ((worm - match.GetHq(SideId.Cyan)!.GlobalPosition) with { Y = 0f }).Normalized() * 9f;
    }

    private static Vector3 PlaySeam(MatchController match, Vector3 place)
    {
        Attend(match, SideId.Cyan, 0, place, 3);
        Attend(match, SideId.Orange, 0, place, 2);
        match.RunTicks(35 * TickRate.TicksPerSecond);
        return place;
    }

    private static Vector3 PlayColossus(MatchController match, Vector3 place)
    {
        BringTo(match, place, "coal", 30, "coal", 10, 10);
        RunUntil(match, () => ContestOf(match) is not { Phase: (int)HulkPhase.Cold }, 120);
        Say(match, SideId.Cyan, DriveHulk.GoThere, place + new Vector3(14f, 0f, 4f));
        match.RunTicks(1);
        Say(match, SideId.Cyan, DriveHulk.GoThere, place + new Vector3(14f, 0f, -14f));
        match.RunTicks(1);
        Say(match, SideId.Cyan, DriveHulk.SetOut);
        match.RunTicks(6 * TickRate.TicksPerSecond);
        return ContestOf(match)!.Parts[0].Place.ToGodot();
    }

    private static Vector3 PlayEgg(MatchController match, Vector3 place)
    {
        Attend(match, SideId.Cyan, LieInCrater.Ropes, place, 8);
        match.RunTicks(20 * TickRate.TicksPerSecond);
        return ContestOf(match)!.Parts[0].Place.ToGodot();
    }

    /// <summary>Lets whoever comes walk for so many seconds, and looks at them.</summary>
    private static Vector3 MeetWhoComes(MatchController match, Vector3 place, int seconds)
    {
        match.RunTicks(seconds * TickRate.TicksPerSecond);
        return ContestOf(match)!.Parts[0].Place.ToGodot();
    }

    private static Vector3 PlayFair(MatchController match, Vector3 place)
    {
        FieldPart[] wares = [.. ContestOf(match)!.Parts.Where(part => part.State == 0)];
        BringTo(match, place, wares[0].Good!.Value.Value, 15, wares[1].Good!.Value.Value, 10, 40);
        Say(match, SideId.Cyan, 1);
        match.RunTicks(TickRate.TicksPerSecond);
        return place;
    }

    private static Vector3 PlayKeys(MatchController match, Vector3 place)
    {
        Attend(match, SideId.Cyan, 0, ContestOf(match)!.Parts[0].Place.ToGodot(), 1);
        Attend(match, SideId.Orange, 1, ContestOf(match)!.Parts[1].Place.ToGodot(), 1);
        match.RunTicks(4 * TickRate.TicksPerSecond);
        return place;
    }

    private static Vector3 PlayOak(MatchController match, Vector3 place)
    {
        BringTo(match, place, "water", 20, "water", 10, 30);
        RunUntil(match, () => ContestOf(match) is { Phase: (int)WalkerPhase.Walks }, 200);
        match.RunTicks(5 * TickRate.TicksPerSecond);
        return ContestOf(match)!.Parts[0].Place.ToGodot();
    }
}

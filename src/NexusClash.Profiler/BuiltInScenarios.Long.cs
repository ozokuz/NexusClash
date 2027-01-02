using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Events;
using NexusClash.Simulation.Glades;
using NexusClash.Simulation.MapGeneration;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Navigation;
using NexusClash.Simulation.Net;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Replays;
using NexusClash.Simulation.Runner;
using NexusClash.Simulation.Weather;
using NexusClash.Simulation.Tests.Shared.Scenarios;
using NexusClash.Simulation.Units;
using NexusClash.Simulation.Victory;
using NexusClash.Simulation.Views;

namespace NexusClash.Profiler;

/// <summary>The large Long matches of <see cref="LargeLongMatch"/>, in the sizes the performance budget is worked out from (docs/research/large-long-match-cost.md).</summary>
public static partial class BuiltInScenarios
{
    /// <summary>
    /// Until everybody who has nothing to do stands still. After 300 ticks the armies were still finding their places in a crowd on some Maps, which made the slowest ticks there twice as long as elsewhere.
    /// </summary>
    private const int LongWarmupTicks = 900;

    /// <summary>Until the armies are about to meet in the middle of the largest Map.</summary>
    private const int BattleWarmupTicks = 900;

    private const int TownWarmupTicks = 3 * 60 * TickRate.TicksPerSecond;

    private const int StateSamples = 9;

    /// <summary>In thousandths, just under where a Robot leaves to charge.</summary>
    private const int LowBattery = 190;

    /// <summary>The name of the large scenario on each world but the first. Made on each call, as the list of all scenarios is made before the fields of this file.</summary>
    private static (string Name, DefinitionId World)[] LargeWorlds() =>
    [
        ("long_4_mineral", LargeLongMatch.MineralPlanet),
        ("long_4_frost", LargeLongMatch.LongFrost),
        ("long_4_breaker", LargeLongMatch.BreakerFields),
        ("long_4_dunes", LargeLongMatch.RestlessDunes),
        ("long_4_moor", LargeLongMatch.DrownedMoor),
        ("long_4_hollow", LargeLongMatch.HollowBelow),
        ("long_4_sky", LargeLongMatch.BrokenSky),
        ("long_4_cinder", LargeLongMatch.CinderReach),
        ("long_4_wanderer", LargeLongMatch.OldWanderer),
    ];

    private static IEnumerable<ProfileScenario> LongMatches()
    {
        LargeLongMatchSize full = new();
        yield return Long("long_4", "4 Sides of 80 Units and 15 Carts", MatchFormat.FreeForAllFour, full);
        yield return Long("long_4_no_carts", "4 Sides of 80 Units", MatchFormat.FreeForAllFour, full with { Carts = 0 });
        yield return Long("long_4_half", "4 Sides of 40 Units and 15 Carts", MatchFormat.FreeForAllFour, full with { Units = 40 });
        yield return Long("long_4_roads", "4 Sides of 80 Units and 15 Carts, with a net of roads in every Capital", MatchFormat.FreeForAllFour, full with { HasRoads = true });
        yield return Long("long_4_power", "4 Sides of 80 Units and 15 Carts, with Generators, Pylons and an Accumulator in every Capital", MatchFormat.FreeForAllFour, full with { HasPower = true });
        yield return Long("long_4_battle", "4 Sides of 80 Units and 15 Carts, every fighter in one battle", MatchFormat.FreeForAllFour, full with { IsBattle = true });
        yield return Long("long_4_omen", "4 Sides of 80 Units and 15 Carts in an Omen, before anybody rings the bell", MatchFormat.FreeForAllFour, full, weather: WeatherPhase.Omen);
        yield return Long("long_4_storm", "4 Sides of 80 Units and 15 Carts in a Storm that finds everybody outside", MatchFormat.FreeForAllFour, full, weather: WeatherPhase.Storm);
        foreach ((string name, DefinitionId world) in LargeWorlds())
        {
            yield return Long(name, $"4 Sides of 80 Units and 15 Carts on {world} (with --ticks 11000 the clock of its ground comes round)", MatchFormat.FreeForAllFour, full, world);
        }

        yield return Long("long_4_low", "4 Sides of 80 Robots and 15 Carts, every battery low at once", MatchFormat.FreeForAllFour, full, stage: EmptyBatteries);
        yield return Long("long_4_glades", "4 Sides of 80 Units and 15 Carts, every Glade open and awake", MatchFormat.FreeForAllFour, full, stage: WakeGlades);
        yield return Long("long_4_tales", "4 Sides of 80 Units and 15 Carts, every Glade open and awake, three peoples, and the child of the Egg walking about with 12 Workers of each Side around it", MatchFormat.FreeForAllFour, full, stage: TellTales);
        LargeLongMatchSize boars = full with { FirstEvent = new DefinitionId("boar_year") };
        yield return Long("long_4_event", "4 Sides of 80 Units and 15 Carts, with a Map event that sends out a herd, and 12 Workers of each Side after it", MatchFormat.FreeForAllFour, boars, stage: match => CrowdAnEvent(match, takesPart: true));
        yield return Long("long_4_event_idle", "the same event and Workers, who only stand there", MatchFormat.FreeForAllFour, boars, stage: match => CrowdAnEvent(match, takesPart: false));
        yield return Long("long_4_elarans", "4 Sides of 80 Elarans, who eat, with crews in their machines, and 15 Carts", MatchFormat.FreeForAllFour, LivingLongMatch.Size);
        yield return Long("long_4_elarans_frost", "the same on the Long Frost, where they freeze", MatchFormat.FreeForAllFour, LivingLongMatch.Size, LargeLongMatch.LongFrost);
        foreach ((string name, DefinitionId world) in new[] { ("long_4_people", LargeLongMatch.Forest), ("long_4_people_mineral", LargeLongMatch.MineralPlanet) })
        {
            // The Omen is measured from before its bell until everybody is inside, the Storm once nearly everybody is.
            yield return People(name, "in the Calm", world, WeatherPhase.Calm, 0f, LongWarmupTicks);
            yield return People(name + "_omen", "in an Omen, while the bell rings", world, WeatherPhase.Omen, 62f, 40 * TickRate.TicksPerSecond, RingAgain);
            yield return People(name + "_storm", "in a Storm, nearly everybody inside", world, WeatherPhase.Omen, 62f, 70 * TickRate.TicksPerSecond);
        }

        yield return Long("long_4_research", "long_4_power, with every Side studying and using what it knows", MatchFormat.FreeForAllFour, full with { HasPower = true, HasResearch = true });
        yield return Long("long_4_research_idle", "long_4_research with the same buildings and Units, but nobody knows, studies or uses anything", MatchFormat.FreeForAllFour, full with { HasPower = true, IsResearchIdle = true });
        yield return Long("long_3", "3 Sides of 80 Units and 15 Carts", MatchFormat.FreeForAllThree, full);
        yield return Long("long_3_battle", "3 Sides of 80 Units and 15 Carts, every fighter in one battle", MatchFormat.FreeForAllThree, full with { IsBattle = true });
        yield return Long("long_2", "2 Sides of 80 Units and 15 Carts", MatchFormat.OneVsOne, full);
        yield return Long("long_2_battle", "2 Sides of 80 Units and 15 Carts, every fighter in one battle", MatchFormat.OneVsOne, full with { IsBattle = true });
        yield return Town("town_forest", LargeLongMatch.Forest);
        yield return Town("town_mineral", LargeLongMatch.MineralPlanet);
    }

    /// <summary>The towns that work by themselves for an hour (<see cref="RunningColony"/>), measured once their trays are full.</summary>
    private static ProfileScenario Town(string name, DefinitionId world)
    {
        string description = $"Long Combined: two towns with power and Rail-bed in the {world}";
        return new ProfileScenario(name, description, DefaultTicks: 1800, StageScenarios.DefaultSeed, (ticks, warmup, seed) =>
            ExecuteMeasured(name, description, seed, ticks, Math.Max(warmup, TownWarmupTicks), 0, 0, RunningColony.Town(world).Build().Runner, onTick: null));
    }

    private static ProfileScenario Long(string name, string what, MatchFormat format, LargeLongMatchSize size, DefinitionId? world = null, WeatherPhase weather = WeatherPhase.Calm, Action<Match>? stage = null)
    {
        string description = $"Long Combined on the largest Map: {what}";
        return new ProfileScenario(name, description, DefaultTicks: 900, StageScenarios.DefaultSeed, (ticks, warmup, seed) =>
        {
            StagedMatch staged = LargeLongMatch.Declare(format, seed, size, world).Build();
            if (weather != WeatherPhase.Calm)
            {
                staged.Match.StageWeather(weather);
            }

            GeneratedMap map = staged.Match.Map!;

            // Staging takes both from a cache, so they are made once more to time them.
            long mapStart = Stopwatch.GetTimestamp();
            LargeLongMatch.GenerateMap(LargeLongMatch.Map, format, seed, world ?? LargeLongMatch.Forest);
            double mapGenMs = Stopwatch.GetElapsedTime(mapStart).TotalMilliseconds;
            long navStart = Stopwatch.GetTimestamp();
            _ = new DotRecastPathfinder(map.Terrain);
            double navInitMs = Stopwatch.GetElapsedTime(navStart).TotalMilliseconds;

            stage?.Invoke(staged.Match);
            int settle = Math.Max(warmup, size.IsBattle ? BattleWarmupTicks : LongWarmupTicks);
            return ExecuteMeasured(name, description, seed, ticks, settle, mapGenMs, navInitMs, staged.Runner, onTick: null);
        });
    }

    /// <summary>The four Capitals of <see cref="LivingLongMatch"/>, with homes, meals, comforts, the hurt, deals and the Weather all at once. The same without them is <c>long_4_elarans</c>.</summary>
    private static ProfileScenario People(string name, string what, DefinitionId world, WeatherPhase phase, float secondsLeft, int settleTicks, Action<Match, int>? stage = null)
    {
        string description = $"Long Combined on the largest Map: four Capitals of the living in the {world} with all that people need, {what}";
        return new ProfileScenario(name, description, DefaultTicks: 900, StageScenarios.DefaultSeed, (ticks, warmup, seed) =>
        {
            MatchRunner runner = LivingLongMatch.Declare(seed, world, phase, secondsLeft).Build().Runner;
            return ExecuteMeasured(name, description, seed, ticks, Math.Max(warmup, settleTicks), 0, 0, runner, tick => stage?.Invoke(runner.Match, tick));
        });
    }

    /// <summary>Ends an Omen in which the bell rang a while ago and begins the next, so that what is measured isn't the first bell of the program, which costs the compiler more than the match.</summary>
    private static void RingAgain(Match match, int tick)
    {
        if (tick == 15 * TickRate.TicksPerSecond)
        {
            foreach (SideId side in MatchFormats.Sides(match.Settings.Format))
            {
                match.Submit(side, MatchOrder.Bell(side, rings: false));
            }

            match.StageWeather(WeatherPhase.Omen, 90f, number: 3);
        }
    }

    /// <summary>Opens the first Map event of <paramref name="match"/> with a dozen Workers of every Side around its first place.</summary>
    private static void CrowdAnEvent(Match match, bool takesPart)
    {
        CallEventWithoutStorm(match);
        MapEventRun run = match.CurrentEvent!;
        foreach (SideId side in MatchFormats.Sides(match.Settings.Format))
        {
            IReadOnlyList<EntityId> people = ScenarioStaging.SpawnNear(match, side, LargeLongMatch.WorkerOf(match, side), 12, match.GroundsForEvents[run.Grounds[0]].Position, 2.5f);
            if (takesPart)
            {
                match.Submit(side, MatchOrder.AttendEvent(side, people, run.Id, 0));
            }
        }
    }

    /// <summary>Opens the next Map event as a Calm begins that no Storm came before: that would find everybody outside, and take half the match.</summary>
    private static void CallEventWithoutStorm(Match match)
    {
        int cycle = match.Weather!.Number;
        bool isCalm = false;
        match.StageWeather(WeatherPhase.Omen, 60f, cycle);
        for (int tick = 0; match.CurrentEvent?.Contest == null; tick++)
        {
            if (tick == 400 * TickRate.TicksPerSecond)
            {
                throw new InvalidOperationException("No Map event came.");
            }

            if (!isCalm && match.CurrentEvent is { } next && match.Tick >= next.RumourAt)
            {
                isCalm = true;
                match.StageWeather(WeatherPhase.Calm, 0f, cycle + 1);
            }

            match.Step();
        }
    }

    /// <summary>Every Glade of the Map is open at once, with another Perilous one in each: their creatures, clocks, songs and calls all go on.</summary>
    private static void WakeGlades(Match match)
    {
        DefinitionId[] perilous = [.. match.Mode.Glades!.Catalogue.Where(glade => glade.Danger == GladeDanger.Perilous).Select(glade => glade.Id)];
        EntityId[] glades = [.. match.GladesWith(GladeDanger.Quiet), .. match.GladesWith(GladeDanger.Perilous)];
        for (int i = 0; i < glades.Length; i++)
        {
            match.StageOpenGlade(glades[i], perilous[i % perilous.Length]);
        }
    }

    /// <summary>All that is neither a Side's nor the Weather's at once: Glades, peoples and a story in its second step.</summary>
    private static void TellTales(Match match)
    {
        // Two or three live here already. The others move in beside the places of events.
        Vector3[] places = [.. match.GroundsForEvents.Select(ground => ground.Position)];
        DefinitionId[] others = [.. match.Mode.Events!.Peoples!.Catalogue.Where(people => people.River == null && match.Peoples.All(living => living.Event != people.Id)).Select(people => people.Id)];
        for (int i = 0; match.Peoples.Count < 3; i++)
        {
            match.StagePeople(others[i % others.Length], places[i % places.Length] + new Vector3(12f, 0f, 12f));
        }

        WakeGlades(match);
        match.StageStory(new DefinitionId("egg_hatches_at_home"), SideId.Cyan, match.GroundsForEvents[0].Position);
        CrowdAnEvent(match, takesPart: true);
    }

    /// <summary>The worst a tick with batteries gets: every Robot looks for a place to charge from the next tick on.</summary>
    private static void EmptyBatteries(Match match)
    {
        foreach (UnitState unit in match.Units)
        {
            match.SetBattery(unit.Id, LowBattery);
        }
    }

    /// <summary>
    /// A Replay file of <c>long_4</c>, or of the <paramref name="scenario"/> of another world, <paramref name="ticks"/> long, for the game to draw. Its staging is in no Order, so it plays only
    /// from its first Keyframe, and its header lacks the game's own Match settings.
    /// </summary>
    internal static byte[] RecordLongMatch(int ticks, string scenario)
    {
        DefinitionId world = scenario == "long_4" ? LargeLongMatch.Forest : LargeWorlds().Single(large => large.Name == scenario).World;
        StagedMatch staged = LargeLongMatch.Declare(MatchFormat.FreeForAllFour, StageScenarios.DefaultSeed, new LargeLongMatchSize(), world).Build();
        MatchRunner recording = new(staged.Match, staged.Runner.Sources, record: true, keyframeIntervalTicks: LongWarmupTicks);
        recording.Run(ticks);
        ReplayHeader header = new(SimulationVersion.Current, MapGenerator.Version, string.Empty, 0, [], ticks, Finished: false, Winner: null, MatchEndReason.None);
        return ReplayCodec.Encode(recording.Recorder!.Finish(header));
    }

    private static StateReport MeasureStates(MatchRunner runner, Viewer viewer)
    {
        Match match = runner.Match;
        SimulationKeyframe keyframe = match.CaptureKeyframe();
        MatchView view = Observer.Observe(match, viewer);
        double keyframeMs = MedianMs(() => match, captured => captured.CaptureKeyframe());
        double compressMs = MedianMs(match.CaptureKeyframe, captured => captured.Compressed());
        double restoreMs = MedianMs(() => match, restored => restored.RestoreKeyframe(keyframe));
        double encodeMs = MedianMs(() => view, sent => MatchSnapshot.Encode(sent, []));

        // A building that goes up or falls: its tiles are made again, and in the next tick everybody under way asks for a new path.
        IPathfinder pathfinder = match.Pathfinder;
        EntityId obstacle = new(int.MaxValue);
        BuildingState hq = match.GetBuilding(match.StartingHqOf(SideId.Cyan));
        NavFootprint footprint = new(hq.Position + new Vector3(0f, 0f, 8f), new Vector2(2f, 2f));
        void Toggle(IPathfinder changed)
        {
            if (!changed.RemoveFootprint(obstacle))
            {
                changed.SetFootprint(obstacle, footprint);
            }

            changed.ApplyChanges();
        }

        double rebuildMs = MedianMs(() => pathfinder, Toggle);
        double repathMs = MedianMs(
            () =>
            {
                Toggle(pathfinder);
                return runner;
            },
            next => next.Step());
        return new StateReport(
            keyframeMs,
            keyframe.StateLength,
            compressMs,
            keyframe.Compressed().Length,
            restoreMs,
            encodeMs,
            MatchSnapshot.Encode(view, []).Length,
            rebuildMs,
            repathMs);
    }

    private static double MedianMs<T>(Func<T> prepare, Action<T> measured)
    {
        double[] times = new double[StateSamples];
        for (int i = 0; i < times.Length; i++)
        {
            T prepared = prepare();
            long start = Stopwatch.GetTimestamp();
            measured(prepared);
            times[i] = Stopwatch.GetElapsedTime(start).TotalMilliseconds;
        }

        Array.Sort(times);
        return times[times.Length / 2];
    }
}

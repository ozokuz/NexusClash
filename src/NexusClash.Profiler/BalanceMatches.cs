using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using NexusClash.Simulation;
using NexusClash.Simulation.Bot;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.MapGeneration;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Navigation;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Runner;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Units;
using NexusClash.Simulation.Views;

namespace NexusClash.Profiler;

/// <summary>
/// Plays whole matches between Bots for tools/balance.py, several at once, and prints each as a line of
/// JSON when it ends. A match that nobody has won after <see cref="MaxMinutes"/> is given up.
/// </summary>
internal static class BalanceMatches
{
    private const int MaxMinutes = 60;
    private const int TicksPerMinute = 60 * TickRate.TicksPerSecond;

    private static readonly JsonSerializerOptions _json = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };

    /// <summary>
    /// A match to play: its Map seed, the Faction in each Seat, and the numbers to change for it (<see cref="DefinitionOverrides"/>). In a
    /// <paramref name="Mode"/> that is won on the Market it is played by <see cref="BusinessMatches"/>, with the Bots' <paramref name="Characters"/> in Seat order,
    /// and the Side in <paramref name="PatentSeat"/> may be given a <paramref name="Patent"/>. With <paramref name="NoAuctions"/> nobody gets any other.
    /// </summary>
    internal sealed record Job(
        string Variant, int Seed, string[] Factions, string[] Set, string? Mode = null, string? Environment = null, bool Teams = false, string[]? Characters = null, bool Trace = false,
        string? Patent = null, int PatentSeat = 0, bool NoAuctions = false, int Minutes = MaxMinutes)
    {
        public MatchFormat Format => Factions.Length switch
        {
            2 => MatchFormat.OneVsOne,
            3 => MatchFormat.FreeForAllThree,
            _ => Teams ? MatchFormat.TwoVsTwo : MatchFormat.FreeForAllFour,
        };
    }

    /// <summary>One Side of a match that ended.</summary>
    private sealed record SideReport(
        string Faction, string[] Heroes, int HeroDeaths, int Waves, float FirstWaveSeconds, Dictionary<string, int> Orders,
        Dictionary<string, int> Casts, Dictionary<string, int> Goods, int[] FightersByMinute, int[] UnitsByMinute, int[] HqHpByMinute,
        float[] HqNeighbourShareByMinute, Dictionary<string, float> TopNeighbourShares);

    private sealed record Result(string Variant, int Seed, int? WinningSeat, long Seconds, SideReport[] Sides);

    /// <summary>Plays the jobs listed in the JSON file at <paramref name="path"/>, <paramref name="parallel"/> at once.</summary>
    public static int Run(string path, int parallel)
    {
        Job[] jobs = JsonSerializer.Deserialize<Job[]>(File.ReadAllText(path), _json)!;
        try
        {
            // A mistake in the numbers shows at once, not after the first match.
            foreach (string[] set in jobs.Select(job => job.Set).DistinctBy(set => string.Join('\n', set)))
            {
                DefinitionOverrides.With(ShippedDefinitions.Create(), set);
            }
        }
        catch (ArgumentException error)
        {
            Console.Error.WriteLine(error.Message);
            return 2;
        }

        // One job at a time to each thread, as matches differ much in length.
        Parallel.ForEach(
            Partitioner.Create(jobs, EnumerablePartitionerOptions.NoBuffering),
            new ParallelOptions { MaxDegreeOfParallelism = parallel },
            job =>
            {
                string line = job.Mode == null ? JsonSerializer.Serialize(Play(job), _json)
                    : CatalogueOf(job).ModeOrDefault(new DefinitionId(job.Mode)).BusinessBot == null ? JsonSerializer.Serialize(ColonyMatches.Play(job), _json)
                    : JsonSerializer.Serialize(BusinessMatches.Play(job), _json);
                lock (_json)
                {
                    Console.WriteLine(line);
                }
            });
        return 0;
    }

    private static Result Play(Job job)
    {
        MatchFormat format = job.Format;
        MatchBot[] bots = [.. MatchFormats.Sides(format).Select(side => new MatchBot(side))];
        MatchRunner runner = new(CreateMatch(job), bots, record: false);
        Match match = runner.Match;
        Tally[] tallies = [.. bots.Select(_ => new Tally())];
        for (int tick = 0; tick < MaxMinutes * TicksPerMinute && !match.Outcome.IsOver; tick++)
        {
            TickResult result = runner.Step();
            for (int seat = 0; seat < bots.Length; seat++)
            {
                tallies[seat].Note(match, bots[seat].Side, result, isMinute: tick % TicksPerMinute == 0);
            }
        }

        int? winner = match.Outcome is { IsOver: true, WinningTeam: TeamId team }
            ? Array.FindIndex(bots, bot => MatchFormats.TeamOf(format, bot.Side) == team)
            : null;
        return new Result(job.Variant, job.Seed, winner, match.Tick / TickRate.TicksPerSecond, [.. bots.Select((bot, seat) => tallies[seat].Report(match, bot))]);
    }

    /// <summary>The match the game would start: a Standard Map with Fog of war, and Bots that know the enemy starting HQs.</summary>
    internal static Match CreateMatch(Job job)
    {
        return StandardMatches.Create(
            job.Seed,
            job.Format,
            [.. job.Factions.Select(faction => new DefinitionId(faction))],
            ownGround: true,
            environment: job.Environment is string place ? new DefinitionId(place) : null,
            catalogue: job.NoAuctions ? WithoutAuctions(CatalogueOf(job)) : CatalogueOf(job),
            mode: job.Mode is string id ? new DefinitionId(id) : null);
    }

    /// <summary>The shipped numbers with those <paramref name="job"/> changes.</summary>
    internal static MatchDefinitions CatalogueOf(Job job) => DefinitionOverrides.With(ShippedDefinitions.Create(), job.Set);

    /// <summary>The Auction House still has its Patents, but the first thing it sells comes long after the end.</summary>
    private static MatchDefinitions WithoutAuctions(MatchDefinitions definitions) => definitions.With(modes:
    [
        .. definitions.Modes.Select(mode => mode.Economy is { Patents: PatentsRecord patents } economy
            ? mode with { Economy = economy with { Patents = patents with { Lots = [new LotRecord((MaxMinutes + 1) * 60, LotKind.Claim)] } } } : mode),
    ]);

    /// <summary>What one Side did, counted while its match runs.</summary>
    private sealed class Tally
    {
        private readonly HashSet<string> _heroes = [];
        private readonly Dictionary<string, int> _orders = [];
        private readonly Dictionary<string, int> _casts = [];
        private readonly List<int> _fighters = [];
        private readonly List<int> _units = [];
        private readonly List<int> _hqHp = [];
        private readonly List<float> _hqNeighbours = [];
        private readonly Dictionary<string, float> _topNeighbours = [];
        private int _heroDeaths;
        private bool _heroWasAlive;

        public void Note(Match match, SideId side, TickResult result, bool isMinute)
        {
            foreach (AppliedOrder applied in result.Applied)
            {
                if (applied.Order.Side == side)
                {
                    Count(_orders, applied.Order.Kind.ToString());
                }
            }

            foreach (AbilityCast cast in result.Events.OfType<AbilityCast>())
            {
                if (cast.Side == side)
                {
                    Count(_casts, cast.Ability.Value);
                }
            }

            bool isAlive = match.HeroOf(side).IsAlive;
            _heroDeaths += _heroWasAlive && !isAlive ? 1 : 0;
            if (isAlive && !_heroWasAlive && match.TryGetUnit(match.HeroOf(side).Unit, out UnitState hero))
            {
                _heroes.Add(hero.HeroDefinition.Value);
            }

            _heroWasAlive = isAlive;
            if (isMinute)
            {
                UnitRecord[] alive = [.. match.Units.Where(unit => unit.IsAlive && unit.Side == side).Select(unit => match.Definitions.GetUnit(unit.Definition))];
                _units.Add(alive.Length);
                _hqHp.Add(match.Buildings.Where(building => building.IsAlive && building.Side == side && match.Definitions.GetBuilding(building.Definition).IsHq).Sum(hq => hq.Hp));
                _fighters.Add(alive.Where(unit => unit is { Hero: null, Weapon.PicksTargets: true }).Sum(unit => unit.HalfPlaces) / 2);
                NoteNeighbours(match, side);
            }
        }

        /// <summary>What the Side's buildings get from those they touch: that of its best-placed HQ now, and the most each kind ever had.</summary>
        private void NoteNeighbours(Match match, SideId side)
        {
            if (match.FactionOf(side).Neighbours == null)
            {
                return;
            }

            float hq = 0f;
            foreach (BuildingView building in Observer.Observe(match, Viewer.Of(side)).Buildings)
            {
                if (building.Side == side && building.Detail?.Neighbours is NeighbourBonus bonus)
                {
                    string kind = building.Definition.Value;
                    _topNeighbours[kind] = Math.Max(_topNeighbours.GetValueOrDefault(kind), bonus.Share);
                    hq = match.Definitions.GetBuilding(building.Definition).IsHq ? Math.Max(hq, bonus.Share) : hq;
                }
            }

            _hqNeighbours.Add(hq);
        }

        public SideReport Report(Match match, MatchBot bot) => new(
            match.FactionOf(bot.Side).Id.Value, [.. _heroes], _heroDeaths, bot.LaunchCount, bot.FirstAttackLaunchSeconds, _orders, _casts,
            match.Goods.Available(bot.Side, NexusClash.Simulation.Goods.GoodsContext.SideWide).ToDictionary(amount => amount.Good.Value, amount => amount.Amount),
            [.. _fighters], [.. _units], [.. _hqHp], [.. _hqNeighbours], _topNeighbours);

        private static void Count(Dictionary<string, int> counts, string key) => counts[key] = counts.GetValueOrDefault(key) + 1;
    }
}

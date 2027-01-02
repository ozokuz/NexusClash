using System;
using System.Collections.Generic;
using NexusClash.Simulation.Matches;

namespace NexusClash.Simulation;

/// <summary>
/// A source of gameplay randomness (ADR 0009): a SplitMix64 stream. A match has two that go on: one seeded from the
/// Map seed, and one from the Event seed for neutral things and events only (<see cref="ForEvents"/>). For what must not depend on other draws it starts short ones from the Map seed. The same seeds
/// and orders give the same match. Cosmetic randomness such as
/// tracer offsets must use its own generator so it never shifts gameplay draws.
/// </summary>
public sealed class MatchRandom
{
    private const ulong SeedSalt = 0x6D61746368524E47UL;
    private const ulong EventSeedSalt = 0x6576656E74524E47UL;

    private const ulong BotSeedSalt = 0x626F74736D6E6447UL;
    private const ulong StormSeedSalt = 0x53746F726D524E47UL;

    private const ulong MapEventSeedSalt = 0x4D617045766E7447UL;

    private const ulong GladeSeedSalt = 0x476C616465524E47UL;

    private const ulong GladeLookSeedSalt = 0x476C6164654C4F4FUL;

    private const ulong SurveySeedSalt = 0x537572766579524EUL;

    private const ulong StorySeedSalt = 0x53746F7279524E47UL;

    private const ulong GladePartSeedSalt = 0x476C61646550414EUL;

    private const ulong GroundSeedSalt = 0x47726F756E644E47UL;

    private const ulong DomeSeedSalt = 0x446F6D65524E4753UL;

    private const ulong AnimalSeedSalt = 0x416E696D616C524EUL;

    private const ulong ComingSeedSalt = 0x436F6D696E67524EUL;

    private const ulong MovingSeedSalt = 0x4D6F76696E67524EUL;

    private ulong _state;

    /// <summary>Starts the stream for a match on the Map with <paramref name="seed"/>.</summary>
    public MatchRandom(int seed)
        : this(seed, SeedSalt)
    {
    }

    private MatchRandom(int seed, ulong salt)
    {
        _state = ((ulong)(uint)seed * 0x9E3779B97F4A7C15UL) ^ salt;
    }

    /// <summary>Starts the stream for neutral things and events; an Event seed equal to the Map seed still gives other draws.</summary>
    public static MatchRandom ForEvents(int eventSeed) => new(eventSeed, EventSeedSalt);

    /// <summary>
    /// Starts the stream for how long the Bot of <paramref name="side"/> takes to notice things and what it misses. It is the Bot's own, as a Replay plays the Orders of the Bots without them: a draw from
    /// the match's stream would be missing there. It never comes from the Event seed, which is a secret.
    /// </summary>
    internal static MatchRandom ForBot(int mapSeed, SideId side) => new(mapSeed, BotSeedSalt + ((ulong)side * 0xD6E8FEB86659FD93UL));

    /// <summary>Starts a stream of its own for Storm number <paramref name="number"/> on the Map with <paramref name="mapSeed"/>: what else is drawn in the match never changes it.</summary>
    public static MatchRandom ForStorm(int mapSeed, int number) => new(mapSeed, StormSeedSalt * (ulong)(uint)number);

    /// <summary>
    /// Starts a stream of its own for the deck of Map events (<paramref name="number"/> 0) or for the event numbered so, from 1: what else is drawn in the match never changes it. It comes from the Event seed, which is a secret.
    /// </summary>
    internal static MatchRandom ForMapEvent(int eventSeed, int number) => new(eventSeed, MapEventSeedSalt + ((ulong)(uint)number * 0xD6E8FEB86659FD93UL));

    /// <summary>Starts a stream of its own for what is inside the Glades. It comes from the Event seed, which is a secret.</summary>
    internal static MatchRandom ForGlades(int eventSeed) => new(eventSeed, GladeSeedSalt);

    /// <summary>Starts a stream of its own for what everybody may see of the Glades from outside. It comes from the Map seed, so that it tells nothing about what is inside.</summary>
    internal static MatchRandom ForGladeLooks(int mapSeed) => new(mapSeed, GladeLookSeedSalt);

    /// <summary>Starts a stream of its own for the order in which Glades are called, from the Event seed.</summary>
    internal static MatchRandom ForSurveys(int eventSeed) => new(eventSeed, SurveySeedSalt);

    /// <summary>Starts a stream of its own for what the chain of Map events decides where no event has a stream, from the Event seed.</summary>
    internal static MatchRandom ForStory(int eventSeed) => new(eventSeed, StorySeedSalt);

    /// <summary>Starts a stream of its own for the parts that Glades are put together from, from the Event seed: which Centres come doesn't change with them.</summary>
    internal static MatchRandom ForGladeParts(int eventSeed) => new(eventSeed, GladePartSeedSalt);

    /// <summary>Starts a stream of its own for what lies under square <paramref name="cell"/> of the Map with <paramref name="mapSeed"/>.</summary>
    internal static MatchRandom ForGround(int mapSeed, int cell) => new(mapSeed, GroundSeedSalt * ((ulong)(uint)cell + 1UL));

    /// <summary>Starts a stream of its own for whether Storm number <paramref name="number"/> hits the open dome of <paramref name="building"/> on the Map with <paramref name="mapSeed"/>.</summary>
    internal static MatchRandom ForDome(int mapSeed, int number, EntityId building) =>
        new(mapSeed, (DomeSeedSalt * (ulong)(uint)number) + ((ulong)(uint)building.Value * 0xD6E8FEB86659FD93UL));

    /// <summary>Starts a stream of its own for animals: from the Map seed for where they live, which anybody may find out, and from the Event seed for what nobody can know before.</summary>
    internal static MatchRandom ForAnimals(int seed, int number) => new(seed, AnimalSeedSalt + ((ulong)(uint)number * 0xD6E8FEB86659FD93UL));

    /// <summary>Starts a stream of its own for the Deposits that come with Storm number <paramref name="number"/>, or below 0 with the others, from the Event seed: nobody knows a place before it is announced.</summary>
    internal static MatchRandom ForComingDeposits(int eventSeed, int number) => new(eventSeed, ComingSeedSalt + ((ulong)(uint)number * 0xD6E8FEB86659FD93UL));

    /// <summary>Starts a stream of its own for the pieces of a fill that move: where they go with Storm number <paramref name="number"/>, and with 0 where they lie when the match begins.</summary>
    internal static MatchRandom ForMovingFill(int seed, int number) => new(seed, MovingSeedSalt + ((ulong)(uint)number * 0xD6E8FEB86659FD93UL));

    /// <summary>The generator's whole state; the state hash covers it.</summary>
    public ulong State => _state;

    /// <summary>Puts the generator back to <paramref name="restored"/>, a <see cref="State"/> read earlier.</summary>
    public void Restore(ulong restored) => _state = restored;

    /// <summary>The next 64 uniformly random bits.</summary>
    public ulong NextUInt64()
    {
        _state += 0x9E3779B97F4A7C15UL;
        ulong z = _state;
        z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
        z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
        return z ^ (z >> 31);
    }

    /// <summary>A uniform double in [0, 1).</summary>
    public double NextDouble()
    {
        return (NextUInt64() >> 11) * (1.0 / (1UL << 53));
    }

    /// <summary>A uniform whole number from <paramref name="minInclusive"/> up to but without <paramref name="maxExclusive"/>.</summary>
    public int Next(int minInclusive, int maxExclusive)
    {
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(minInclusive, maxExclusive);
        return (int)(minInclusive + (long)(NextUInt64() % (ulong)((long)maxExclusive - minInclusive)));
    }

    /// <summary>Puts <paramref name="items"/> in an order of chance, each as likely as another.</summary>
    public void Shuffle<T>(IList<T> items)
    {
        ArgumentNullException.ThrowIfNull(items);
        for (int i = items.Count - 1; i > 0; i--)
        {
            int j = Next(0, i + 1);
            (items[i], items[j]) = (items[j], items[i]);
        }
    }

    /// <summary>One of <paramref name="items"/>, each as likely as another.</summary>
    public T Pick<T>(IReadOnlyList<T> items)
    {
        ArgumentNullException.ThrowIfNull(items);
        return items[Next(0, items.Count)];
    }
}

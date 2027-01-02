using System;
using System.Collections.Generic;
using System.Linq;
using NexusClash.Simulation.MapGeneration;

namespace NexusClash.Simulation.Definitions;

/// <summary>What a Host can change about the world of one match. Saved and sent: append only.</summary>
public enum WorldModifierKind
{
    /// <summary>It has the Storm of another world.</summary>
    BorrowedStorm = 0,

    /// <summary>What lives in it grows back twice as fast.</summary>
    SecondSpring = 1,

    /// <summary>Its finite Deposits hold half as much, and there are twice as many.</summary>
    ThinGround = 2,

    /// <summary>No Trader comes, and no neutral people lives there.</summary>
    NoMansWorld = 3,

    /// <summary>Any of three Storms comes, its own and those of two other worlds, and the Omen doesn't say which.</summary>
    SilentOmen = 4,

    /// <summary>One Raw resource is only in the middle of the Map, in one huge Cluster.</summary>
    OneVein = 5,
}

/// <summary>One change to the world of a match; <paramref name="Of"/> is the world a <see cref="WorldModifierKind.BorrowedStorm"/> is from or the Good of a <see cref="WorldModifierKind.OneVein"/>, and null for every other kind.</summary>
public readonly record struct WorldModifier(WorldModifierKind Kind, DefinitionId? Of = null)
{
    /// <summary>True when it can be meant; what comes over LAN or from a file may not be.</summary>
    public bool IsSound => Enum.IsDefined(Kind) && Kind is WorldModifierKind.BorrowedStorm or WorldModifierKind.OneVein == (Of != null);
}

/// <summary>
/// What the modifiers of a match do to its world and its Match mode. They are put into both before the match is made, so the match, its Map, its Bots and every Guest
/// go by them without knowing (ADR 0060).
/// </summary>
public static class WorldModifiers
{
    /// <summary>The most a match can have.</summary>
    public const int Most = 2;

    /// <summary>After how many Storms the draws of a <see cref="WorldModifierKind.SilentOmen"/> begin again: more than a match has. No tuning, as nobody is told.</summary>
    private const int DrawnStorms = 24;

    /// <summary>True when a match can have all of <paramref name="modifiers"/> together: each kind once at most.</summary>
    public static bool AreSound(ValueList<WorldModifier> modifiers) =>
        modifiers.Count <= Most && modifiers.All(modifier => modifier.IsSound) && modifiers.Select(modifier => modifier.Kind).Distinct().Count() == modifiers.Count;

    /// <summary><paramref name="mode"/> with what <paramref name="modifiers"/> change about it; the same one when that is nothing.</summary>
    public static MatchModeRecord Apply(MatchModeRecord mode, ValueList<WorldModifier> modifiers)
    {
        ArgumentNullException.ThrowIfNull(mode);
        foreach (WorldModifier modifier in modifiers)
        {
            mode = modifier.Kind switch
            {
                WorldModifierKind.SecondSpring when mode.DepositGrowth is DepositGrowthRecord growth => mode with
                {
                    DepositGrowth = growth with { RefillSeconds = growth.RefillSeconds / 2f, SlowRefillSeconds = growth.SlowRefillSeconds / 2f, ReturnSeconds = growth.ReturnSeconds / 2f },
                },
                WorldModifierKind.NoMansWorld => WithNobody(mode),
                _ => mode,
            };
        }

        return mode;
    }

    /// <summary>
    /// <paramref name="world"/> as a match in <paramref name="mode"/> is played in it with <paramref name="modifiers"/>; the same one, for every mode, when there are none.
    /// </summary>
    /// <param name="world">The world of the match.</param>
    /// <param name="modifiers">What the Host chose.</param>
    /// <param name="mode">The Match mode, whether or not <see cref="Apply(MatchModeRecord, ValueList{WorldModifier})"/> changed it.</param>
    /// <param name="goods">Every Good, for what its Deposits hold.</param>
    /// <param name="worlds">Every world there is, to borrow Storms of.</param>
    /// <param name="seed">The Map seed of the match, for what nobody is told beforehand.</param>
    public static EnvironmentRecord Apply(EnvironmentRecord world, ValueList<WorldModifier> modifiers, MatchModeRecord mode, IReadOnlyCollection<GoodRecord> goods, IReadOnlyCollection<EnvironmentRecord> worlds, int seed)
    {
        ArgumentNullException.ThrowIfNull(world);
        ArgumentNullException.ThrowIfNull(mode);
        ArgumentNullException.ThrowIfNull(goods);
        ArgumentNullException.ThrowIfNull(worlds);
        if (modifiers.Count == 0)
        {
            return world;
        }

        EnvironmentRecord played = world.PlayedIn(mode.Id);

        // In the order of their kinds: a Silent Omen takes the borrowed Storm for the world's own.
        foreach (WorldModifier modifier in modifiers.OrderBy(modifier => modifier.Kind))
        {
            played = modifier.Kind switch
            {
                WorldModifierKind.BorrowedStorm when worlds.FirstOrDefault(each => each.Id == modifier.Of)?.PlayedIn(mode.Id) is EnvironmentRecord lender => WithStormOf(played, lender, mode),
                WorldModifierKind.SecondSpring => played with
                {
                    Fills = [.. played.Fills.Select(fill => fill.Returns == FillReturn.GrowsBack ? fill with { ReturnSeconds = fill.ReturnSeconds / 2f } : fill)],
                    Wildlife = [.. played.Wildlife.Select(animal => animal with { Young = animal.Young * 2 })],
                },
                WorldModifierKind.ThinGround => played with { RawResources = [.. played.RawResources.Select(raw => IsThinned(raw, mode, goods) ? Thinned(raw, goods) : raw)] },
                WorldModifierKind.SilentOmen => WithSilentOmen(played, mode, worlds, seed),
                WorldModifierKind.OneVein => played with { RawResources = [.. played.RawResources.Select(raw => raw.Good == modifier.Of && MayBeVein(played, raw, mode, goods) ? raw with { IsOneVein = true } : raw)] },
                _ => played,
            };
        }

        // The other modes stay as they are, and this one has nothing of its own any more that would undo it.
        return played with { Modes = [.. world.Modes.Where(own => own.Mode != mode.Id)] };
    }

    /// <summary>
    /// Every modifier that changes something in <paramref name="world"/> in a match in <paramref name="mode"/>, in the order of their kinds: a Storm that would bring nothing, or no more than the world has already, isn't among them,
    /// nor is one for what lives where nothing does.
    /// </summary>
    /// <param name="world">The world of the match.</param>
    /// <param name="mode">The Match mode, before modifiers.</param>
    /// <param name="goods">Every Good.</param>
    /// <param name="worlds">Every world there is, in the order their Storms are named in.</param>
    public static IEnumerable<WorldModifier> OfferedIn(EnvironmentRecord world, MatchModeRecord mode, IReadOnlyCollection<GoodRecord> goods, IReadOnlyCollection<EnvironmentRecord> worlds)
    {
        ArgumentNullException.ThrowIfNull(world);
        ArgumentNullException.ThrowIfNull(mode);
        ArgumentNullException.ThrowIfNull(goods);
        ArgumentNullException.ThrowIfNull(worlds);
        EnvironmentRecord played = world.PlayedIn(mode.Id);
        foreach (EnvironmentRecord lender in worlds)
        {
            if (lender.Id != world.Id && Lent(lender.PlayedIn(mode.Id), mode).Count > 0 && played.Storm != null && (played.Weather ?? mode.Weather) != null && WithStormOf(played, lender.PlayedIn(mode.Id), mode) != played)
            {
                yield return new WorldModifier(WorldModifierKind.BorrowedStorm, lender.Id);
            }
        }

        if (mode.DepositGrowth != null && (played.Fills.Any(fill => fill.Returns == FillReturn.GrowsBack) || played.Wildlife.Any(animal => animal.BreedsFrom > 0)
            || played.RawResources.Any(raw => !raw.IsLifeless && GoodOf(raw, goods)?.DepositKind == DepositKind.Renewable)))
        {
            yield return new WorldModifier(WorldModifierKind.SecondSpring);
        }

        if (played.RawResources.Any(raw => IsThinned(raw, mode, goods)))
        {
            yield return new WorldModifier(WorldModifierKind.ThinGround);
        }

        if (WithNobody(mode) != mode)
        {
            yield return new WorldModifier(WorldModifierKind.NoMansWorld);
        }

        if ((played.Weather ?? mode.Weather) != null && WithSilentOmen(played, mode, worlds, 0) != played)
        {
            yield return new WorldModifier(WorldModifierKind.SilentOmen);
        }

        foreach (RawResourceRules raw in played.RawResources)
        {
            if (MayBeVein(played, raw, mode, goods))
            {
                yield return new WorldModifier(WorldModifierKind.OneVein, raw.Good);
            }
        }
    }

    /// <summary>A mode without Traders, neutral peoples and the events they bring.</summary>
    private static MatchModeRecord WithNobody(MatchModeRecord mode)
    {
        EconomyRecord? economy = mode.Economy is { Traders: not null } traded ? traded with { Traders = null } : mode.Economy;
        MapEventsRecord? events = mode.Events;
        if (events != null && (events.Peoples != null || events.Catalogue.Any(each => each.Kind == MapEventKind.People)))
        {
            events = events.Without(kind => kind == MapEventKind.People) with { Peoples = null };
        }

        return economy == null || economy == mode.Economy
            ? mode with { Events = events }
            : mode with { Economy = economy, Events = events?.For(economy), Glades = mode.Glades?.For(economy) };
    }

    /// <summary>
    /// <paramref name="world"/> with the Storm of <paramref name="lender"/>. What a Storm does to ground that opens and closes belongs to the ground: a world keeps that of its own, which comes only once, and lends none of it. Cover that only the
    /// lender knows comes along, as it is the answer to its Hazards.
    /// </summary>
    private static EnvironmentRecord WithStormOf(EnvironmentRecord world, EnvironmentRecord lender, MatchModeRecord mode)
    {
        if (world.Storm is not StormRecord own || lender.Storm is not StormRecord storm || Lent(lender, mode) is not { Count: > 0 } lent)
        {
            return world;
        }

        HazardRecord[] kept = [.. own.Hazards.Where(hazard => hazard.Flood != null)];
        lent = [.. lent.Where(hazard => kept.All(each => each.Id != hazard.Id))];
        if (lent.Count == 0)
        {
            return world;
        }

        int round = kept.Length == 0 ? storm.Round : LeastCommonMultiple(own.Round, storm.Round);
        HazardRecord[] hazards = [.. kept.Select(hazard => hazard with { Turns = Spread(hazard.Turns, own.Round, round) }), .. lent.Select(hazard => hazard with { Turns = Spread(hazard.Turns, storm.Round, round) })];
        IEnumerable<CoverKindRecord> answers = lender.Covers.Where(kind => lent.Any(hazard => hazard.CoveredBy == kind.Id) && world.Covers.All(known => known.Id != kind.Id));
        return world with { Storm = storm with { Round = round, Hazards = [.. hazards] }, Covers = [.. world.Covers, .. answers] };
    }

    /// <summary>
    /// <paramref name="world"/> with the Storms of the first two others that share no Hazard with it or each other, so that one of the three comes each time, drawn from <paramref name="seed"/>. What belongs to its ground comes
    /// as ever. Where there are no two such worlds it stays as it is.
    /// </summary>
    private static EnvironmentRecord WithSilentOmen(EnvironmentRecord world, MatchModeRecord mode, IReadOnlyCollection<EnvironmentRecord> worlds, int seed)
    {
        if (world.Storm is not StormRecord own)
        {
            return world;
        }

        List<(EnvironmentRecord World, ValueList<HazardRecord> Hazards, int Round)> storms = [(world, [.. own.Hazards.Where(hazard => hazard.Flood == null)], own.Round)];
        HashSet<DefinitionId> known = [.. own.Hazards.Select(hazard => hazard.Id)];
        foreach (EnvironmentRecord lender in worlds.Where(each => each.Id != world.Id).Select(each => each.PlayedIn(mode.Id)))
        {
            ValueList<HazardRecord> lent = Lent(lender, mode);
            if (storms.Count < 3 && lent.Count > 0 && !lent.Any(hazard => known.Contains(hazard.Id)))
            {
                known.UnionWith(lent.Select(hazard => hazard.Id));
                storms.Add((lender, lent, lender.Storm!.Round));
            }
        }

        if (storms.Count < 3)
        {
            return world;
        }

        int round = LeastCommonMultiple(DrawnStorms, own.Round);
        int[] drawn = [.. Enumerable.Range(1, round).Select(number => MatchRandom.ForStorm(seed, -number).Next(0, storms.Count))];
        IEnumerable<HazardRecord> hazards = own.Hazards.Where(hazard => hazard.Flood != null).Select(hazard => hazard with { Turns = Spread(hazard.Turns, own.Round, round) })
            .Concat(storms.SelectMany((storm, which) => storm.Hazards.Select(hazard => hazard with
            {
                Turns = [.. Enumerable.Range(1, round).Where(number => drawn[number - 1] == which && (hazard.Turns.Count == 0 || hazard.Turns.Contains(((number - 1) % storm.Round) + 1)))],
            })).Where(hazard => hazard.Turns.Count > 0));
        IEnumerable<CoverKindRecord> answers = storms.Skip(1).SelectMany(storm => storm.World.Covers.Where(kind => storm.Hazards.Any(hazard => hazard.CoveredBy == kind.Id))).Where(kind => world.Covers.All(own => own.Id != kind.Id)).DistinctBy(kind => kind.Id);
        return world with { Storm = own with { IsSilent = true, Round = round, Hazards = [.. hazards] }, Covers = [.. world.Covers, .. answers] };
    }

    /// <summary>The Hazards of the Storm of <paramref name="lender"/> that do something in <paramref name="mode"/> wherever they come, without those whose answer there is only in other modes.</summary>
    private static ValueList<HazardRecord> Lent(EnvironmentRecord lender, MatchModeRecord mode) =>
        [.. (lender.Storm?.Hazards ?? []).Where(hazard => hazard.Flood == null && (hazard.CoveredBy == null || lender.Covers.Any(kind => kind.Id == hazard.CoveredBy)) && (!hazard.IsHarmless || hazard.SightPercent < 100 || (hazard.WatchPercent < 100 && mode.Power != null) || (hazard.Mud != null && mode.Roads != null)))];

    /// <summary>The same <paramref name="turns"/> of a round of <paramref name="round"/> Storms in one of <paramref name="longer"/>, which holds it a whole number of times.</summary>
    private static ValueList<int> Spread(ValueList<int> turns, int round, int longer) =>
        turns.Count == 0 ? turns : [.. Enumerable.Range(0, longer / round).SelectMany(i => turns.Select(turn => (i * round) + turn))];

    private static int LeastCommonMultiple(int one, int other)
    {
        int both = one;
        while (both % other != 0)
        {
            both += one;
        }

        return both;
    }

    private static GoodRecord? GoodOf(RawResourceRules raw, IReadOnlyCollection<GoodRecord> goods) => goods.FirstOrDefault(good => good.Id == raw.Good);

    /// <summary>True for Deposits that are gathered and then gone for good.</summary>
    private static bool IsThinned(RawResourceRules raw, MatchModeRecord mode, IReadOnlyCollection<GoodRecord> goods) =>
        raw.GatherSpeed > 0f && (mode.DepositGrowth == null || raw.IsLifeless || GoodOf(raw, goods)?.DepositKind == DepositKind.Finite);

    /// <summary>True for a Raw resource that runs out and that no Side is promised near its HQ. Where ground closes or dunes move there is none: too little ground is free there, and often none of it is as far from three Sides.</summary>
    private static bool MayBeVein(EnvironmentRecord played, RawResourceRules raw, MatchModeRecord mode, IReadOnlyCollection<GoodRecord> goods) =>
        played.TimedGround?.Land == null && played.MovingFill == null && !raw.FormsStarterClusters && raw.DeepClusters == 0 && !played.IsReplaced(raw.Good) && IsThinned(raw, mode, goods);

    private static RawResourceRules Thinned(RawResourceRules raw, IReadOnlyCollection<GoodRecord> goods) =>
        raw with { IsDoubled = true, Yield = SimMath.Max(1, ((raw.Yield > 0 ? raw.Yield : GoodOf(raw, goods)?.DepositYield ?? 0) + 1) / 2) };
}

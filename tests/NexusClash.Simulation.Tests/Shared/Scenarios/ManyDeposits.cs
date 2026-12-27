using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;

namespace NexusClash.Simulation.Tests.Shared.Scenarios;

/// <summary>
/// Two Sides on the largest ground there is with as many trees as one asks for, evenly spread: what a match costs by its Deposits alone. The same
/// Units march through the trees and the same Workers fell them however many there are, and somebody looks for a site all the time.
/// </summary>
internal static class ManyDeposits
{
    public static readonly DefinitionId ShortEconomy = new("short_economy");

    private const int Side = 192;
    private const float RoomAtHq = 12f;
    private const int Marchers = 16;
    private const int StumpEvery = 40;

    private static readonly DefinitionId _clankers = new("clankers");
    private static readonly DefinitionId _worker = new("worker");
    private static readonly DefinitionId _site = new("wood_station");
    private static readonly Vector3 _hq = new(-60f, 0f, 0f);

    /// <summary>Declares it with <paramref name="count"/> trees in <paramref name="mode"/>. One in 40 is felled from the start, and all of those are due to come back in the same tick <paramref name="returnSeconds"/> later. <paramref name="marchers"/> Units of each Side march.</summary>
    public static ScenarioBuilder Declare(DefinitionId mode, int count, int seed, float returnSeconds = 40f, int marchers = Marchers) => ScenarioBuilder.OnGeneratedMap(seed)
        .OnFlatGround(Side, Side)
        .InMode(mode)
        .InWorld(LargeLongMatch.Forest)
        .WithFactions(_clankers, _clankers)
        .WithChangedDefinitions(definitions => definitions.With(modes: [.. definitions.Modes.Select(each => each.DepositGrowth is DepositGrowthRecord growth
            ? each with { DepositGrowth = growth with { ReturnSeconds = returnSeconds } } : each)]))
        .WithStep(match =>
        {
            foreach (SideId side in MatchFormats.Sides(match.Settings.Format))
            {
                match.AddBuilding(side, match.FactionOf(side).Hq, HqOf(side));
            }

            Plant(match, count);
        })
        .ForEachSide((builder, side) => builder
            .WithStation(side, ShippedGoods.Wood, workers: 4)
            .WithUnits(side, _worker, marchers, loaded: false))
        .WithDriver(() => new Bustle(marchers));

    private static Vector3 HqOf(SideId side) => side == SideId.Cyan ? _hq : -_hq;

    /// <summary>Trees in rows as far apart as their number allows, none by an HQ.</summary>
    private static void Plant(Match match, int count)
    {
        float apart = 2f * MathF.Floor(MathF.Sqrt(((Side - 8f) * (Side - 8f)) / count) * 0.5f);
        List<Vector3> places = [];
        for (float z = (-Side * 0.5f) + 4f; z < (Side * 0.5f) - 3f; z += apart)
        {
            for (float x = (-Side * 0.5f) + 4f; x < (Side * 0.5f) - 3f; x += apart)
            {
                Vector3 place = new(x, 0f, z);
                if (Vector3.Distance(place, _hq) > RoomAtHq && Vector3.Distance(place, -_hq) > RoomAtHq)
                {
                    places.Add(place);
                }
            }
        }

        // Evenly thinned out to the number asked for.
        for (int i = 0; i < count; i++)
        {
            EntityId tree = match.AddDeposit(ShippedGoods.Wood, places[(int)((long)i * places.Count / count)], 20);
            if (i % StumpEvery == 0)
            {
                match.ExtractFromDeposit(tree, 20);
            }
        }
    }

    /// <summary>Fells <paramref name="count"/> standing trees at once, as far apart as they go, others in every <paramref name="round"/>.</summary>
    public static void FellAtOnce(Match match, int count, int round)
    {
        int apart = match.Deposits.Count / count;
        for (int i = 0; i < count; i++)
        {
            match.ExtractFromDeposit(match.Deposits[(i * apart) + 1 + (round % (apart - 1))].Id, int.MaxValue);
        }
    }

    /// <summary>Marches those who have no work there and back, and asks about a few sites in every tick, as a Bot or a player's cursor does.</summary>
    private sealed class Bustle(int marchers) : IOrderSource
    {
        private const int SitesPerTick = 4;
        private const int MarchTicks = 5 * TickRate.TicksPerSecond;

        public void Produce(Match match, MatchOrderPhase phase, IOrderSink sink)
        {
            if (phase != MatchOrderPhase.Bots)
            {
                return;
            }

            foreach (SideId side in MatchFormats.Sides(match.Settings.Format))
            {
                Vector3 hq = HqOf(side);
                for (int i = 0; i < SitesPerTick; i++)
                {
                    long turn = (match.Tick * SitesPerTick) + i;
                    match.CheckPlacement(side, _site, hq + new Vector3((turn * 7 % 41) - 20, 0f, (turn * 11 % 43) - 21));
                }

                if (match.Tick % MarchTicks == 0)
                {
                    // The Workers of the Station were there before them.
                    EntityId[] walking = [.. match.Units.Where(unit => unit.Side == side).Select(unit => unit.Id).TakeLast(marchers)];
                    float ahead = match.Tick / MarchTicks % 2 == 0 ? 0.6f : 0.9f;
                    sink.Submit(side, MatchOrder.GroupMove(MatchOrderKind.Move, side, walking, hq * ahead, 1.6f, 0.5f));
                }
            }
        }
    }
}

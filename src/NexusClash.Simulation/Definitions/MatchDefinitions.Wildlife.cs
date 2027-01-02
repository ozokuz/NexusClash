using System;
using System.Collections.Generic;
using System.Linq;

namespace NexusClash.Simulation.Definitions;

/// <summary>What the definitions say about animals (<see cref="WildlifeRecord"/>): the checks, and what a match keeps for them.</summary>
public sealed partial class MatchDefinitions
{
    private void ValidateWildlife(DefinitionId environment, ValueList<WildlifeRecord> wildlife)
    {
        HashSet<DefinitionId> named = [];
        foreach (WildlifeRecord animal in wildlife)
        {
            string owner = $"Wildlife \"{animal.Unit}\" of Environment \"{environment}\"";
            bool breeds = animal.BreedsFrom > 0;
            bool makesSense = animal is { Groups: >= 0, Count: > 0, LeavesSeconds: >= 0f, BreedsFrom: >= 0, Young: >= 0, ClearOfHq: >= 0f, Sign: null or { Seconds: > 0, Within: > 0f }, Coat: null or { Gives.Count: > 0, Seconds: > 0f, Reach: > 0f } }
                && (!breeds || (animal.Young > 0 && animal.Most >= animal.Count));
            bool habitMakesSense = animal.Habit switch
            {
                DefendsFood food => food is { Foods.Count: > 0, Radius: > 0f, Reach: > 0f, EatSeconds: > 0f, LeavesShare: >= 0f and <= 1f, Smells: >= 0f },
                WalksRound walk => walk is { Stops: >= 3, MostHpInWay: >= 0, ShunRadius: >= 0f, Reach: >= 0f },
                TakesGoods takes => takes is { Radius: > 0f, GuardRadius: >= 0f, MostInNest: > 0, NestSeconds: > 0f },
                WaitsForLone waits => waits is { Radius: > 0f, Reach: > 0f, TogetherRadius: > 0f, MovesWithin: >= 0f },
                _ => false,
            };
            if (!named.Add(animal.Unit) || !makesSense || !habitMakesSense)
            {
                throw new ArgumentException($"{owner} is named twice, or has numbers that make no sense.");
            }
        }
    }

    private static void ValidatePlaces(DefinitionId environment, ValueList<SpecialPlaceRecord> places, ValueList<FillRecord> fills)
    {
        HashSet<DefinitionId> named = [];
        foreach (SpecialPlaceRecord place in places)
        {
            bool makesSense = place is { Pieces: > 0, PerTwoSides: >= 0, ClearOfHq: >= 0f, ClearsWithin: >= 0f, FindSeconds: >= 0f, Guard: null or { ChancePercent: >= 0 and <= 100, Radius: > 0f, Reach: > 0f } }
                && fills.Skip(1).Any(fill => fill.Id == place.Fill) && place.RoundPieces >= 0 && (place.RoundPieces == 0 || fills.Skip(1).Any(fill => fill.Id == place.RoundFill));
            if (!named.Add(place.Id) || !makesSense)
            {
                throw new ArgumentException($"Environment \"{environment}\" has special place \"{place.Id}\" twice, with numbers that make no sense, or of no fill that is left for it.");
            }
        }
    }

    private static void ValidateComing(DefinitionId environment, ComingDepositsRecord? coming, ValueList<FillRecord> fills)
    {
        if (coming == null)
        {
            return;
        }

        bool makesSense = coming is { Kinds.Count: > 0, PerStorm: >= 0, FirstPercent: >= 0, LastPercent: <= 100, NearHq: >= 0f, NoticeSeconds: >= 0, ClearOfHq: >= 0f, Impact: null or { UnitHarm: >= 0, BuildingHarm: >= 0, StepOffSeconds: >= 0 }, Ceiling: null or { BuildingReach: >= 0f, HqReach: >= 0f, CellsPerFall: > 0, MostFalls: >= 0 } }
            && coming.FirstPercent <= coming.LastPercent && coming.NearHq <= coming.FarFromHq
            && coming.AtSeconds.Zip(coming.AtSeconds.Skip(1)).All(pair => pair.First < pair.Second) && coming.AtSeconds.All(at => at >= coming.NoticeSeconds)
            && coming.Kinds.All(kind => kind is { FindSeconds: >= 0f, ForEachSide: >= 0, Weight: >= 0 } && fills.Skip(1).Any(fill => fill.Id == kind.Fill));
        if (!makesSense)
        {
            throw new ArgumentException($"Environment \"{environment}\" has Deposits that come with numbers that make no sense, or of no fill that is left for them.");
        }
    }

    private static void ValidateMoving(DefinitionId environment, MovingFillRecord? moving, ValueList<FillRecord> fills)
    {
        bool makesSense = moving is null or { ForEachSide: > 0, Step: > 0f, ClearOfHq: >= 0f, FirstPercent: >= 0, LastPercent: <= 100, StepOffSeconds: >= 0 };
        if (!makesSense || (moving != null && (moving.FirstPercent > moving.LastPercent || moving.ClearOfHq > moving.FarFromHq || !fills.Skip(1).Any(fill => fill.Id == moving.Fill && fill.Dense.Amount == 0))))
        {
            throw new ArgumentException($"Environment \"{environment}\" has a fill that moves with numbers that make no sense, or one that covers the Map, gives something or isn't there.");
        }
    }

    private static void ValidatePatience(DefinitionId environment, PatienceRecord? patience)
    {
        if (patience == null)
        {
            return;
        }

        if (patience is not { Start: > 0 and <= 100, AfterShake: > 0 and <= 100, PlantPoints: >= 0, LongerPercent: >= 0, ShakeSeconds: > 0, ClosedSeconds: >= 0 }
            || patience.Takes.Any(take => take.PerHundred <= 0) || patience.Cares.Any(care => care.Amount <= 0 || care.Points <= 0)
            || patience.Takes.DistinctBy(take => take.Good).Count() != patience.Takes.Count || patience.Cares.DistinctBy(care => care.Good).Count() != patience.Cares.Count)
        {
            throw new ArgumentException($"Environment \"{environment}\" has a patience with numbers that make no sense, or names a Good twice.");
        }
    }

    /// <summary>The Units that are wildlife somewhere here, without which a match has none of them.</summary>
    private void AddWildlife(Reach reach, EnvironmentRecord? world)
    {
        foreach (WildlifeRecord animal in world?.Wildlife ?? [])
        {
            reach.AddUnit(animal.Unit);
            AddGoods(reach.Goods, animal.Leaves);
            AddGoods(reach.Goods, animal.Coat?.Gives ?? []);
        }

        foreach (PatienceCare care in world?.Patience?.Cares ?? [])
        {
            reach.Goods.Add(care.Good);
        }

        foreach (ComingKindRecord kind in world?.ComingDeposits?.Kinds ?? [])
        {
            AddGoods(reach.Goods, kind.Find);
        }

        foreach (SpecialPlaceRecord place in world?.Places ?? [])
        {
            AddGoods(reach.Goods, place.Find);
            if (place.Guard is PlaceGuardRecord guard)
            {
                reach.AddUnit(guard.Unit);
            }
        }
    }
}

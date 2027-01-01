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

    /// <summary>The Units that are wildlife somewhere here, without which a match has none of them.</summary>
    private void AddWildlife(Reach reach, EnvironmentRecord? world)
    {
        foreach (WildlifeRecord animal in world?.Wildlife ?? [])
        {
            reach.AddUnit(animal.Unit);
            AddGoods(reach.Goods, animal.Leaves);
            AddGoods(reach.Goods, animal.Coat?.Gives ?? []);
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

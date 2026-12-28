using System;
using System.Linq;
using System.Collections.Generic;
using NexusClash.Simulation.Goods;

namespace NexusClash.Simulation.Definitions;

/// <summary>The Match modes a match can be played in.</summary>
public sealed partial class MatchDefinitions
{
    private readonly Dictionary<DefinitionId, MatchModeRecord> _modesById;

    /// <summary>The Match modes a match may name; never empty. The first is the default.</summary>
    public ValueList<MatchModeRecord> Modes { get; }

    /// <summary>The Match mode <paramref name="id"/>, or the default one when none is named. Throws when there is no such mode.</summary>
    public MatchModeRecord ModeOrDefault(DefinitionId? id)
    {
        if (id is not { } named)
        {
            return Modes[0];
        }

        return _modesById.TryGetValue(named, out MatchModeRecord? mode)
            ? mode
            : throw new ArgumentException($"The match has no Match mode \"{named}\".", nameof(id));
    }

    private void ValidateModes()
    {
        if (Modes.Count == 0)
        {
            throw new ArgumentException("The match has no Match mode to play.");
        }

        foreach (MatchModeRecord mode in Modes)
        {
            if (!Enum.IsDefined(mode.Victory) || !Enum.IsDefined(mode.Logistics))
            {
                throw new ArgumentException($"Match mode \"{mode.Id}\" names no victory rule or no logistics.");
            }

            if (!(mode.RecipeSwitchSeconds >= 0f))
            {
                throw new ArgumentException($"Match mode \"{mode.Id}\" switches recipes in {mode.RecipeSwitchSeconds} seconds.");
            }

            foreach (DefinitionId building in mode.Buildings)
            {
                RequireBuilding(building, $"Match mode \"{mode.Id}\"");
            }

            if (mode.OpeningWorkers < 0)
            {
                throw new ArgumentException($"Match mode \"{mode.Id}\" starts with {mode.OpeningWorkers} Workers.");
            }

            if (!(mode.ClearedGoodsSeconds >= 0f))
            {
                throw new ArgumentException($"Match mode \"{mode.Id}\" leaves cleared Goods lying for {mode.ClearedGoodsSeconds} seconds.");
            }

            if (mode.DepositGrowth is { } growth
                && !(growth is { HealthyShare: > 0f and < 1f, ReturnShare: > 0f and <= 1f, RefillSeconds: > 0f, SlowRefillSeconds: > 0f, ReturnSeconds: > 0f, SteadySeconds: > 0f, GrownShare: >= 0f and < 1f }))
            {
                throw new ArgumentException($"Match mode \"{mode.Id}\" lets Deposits grow by a share or in a time that can't be.");
            }

            ValidateStores(mode);
            ValidateRoads(mode);
            ValidateCarts(mode);
            ValidatePower(mode);
            ValidateTiers(mode);
            ValidateResearch(mode);
            ValidateWeather(mode);
            ValidateWorkshops(mode);
            ValidatePeople(mode);
            ValidateBatteries(mode);
            ValidateSupply(mode);
            ValidateHurt(mode);
            ValidateEconomy(mode);
            ValidateBuyouts(mode);
            ValidateLand(mode);
            ValidateNeighbourhood(mode);
            ValidateDeals(mode);
            ValidateSchemes(mode);
            ValidatePatents(mode);
            ValidateShockRules(mode);
            ValidateMapEvents(mode);
            ValidateGlades(mode);
            RequireCardNamesApart(mode);
            ValidateBusinessBot(mode);
            ValidateFieldBot(mode);
        }
    }

    private void ValidateStores(MatchModeRecord mode)
    {
        foreach (GoodAmount amount in mode.OpeningGoods)
        {
            RequireGood(amount.Good, $"Match mode \"{mode.Id}\"");
        }

        if ((mode.Logistics == LogisticsKind.LocalStores) != (mode.Stores != null) || (mode.Stores != null && mode.Economy != null))
        {
            throw new ArgumentException($"Match mode \"{mode.Id}\" needs the sizes of trays exactly when Goods lie in them, and has no Market then.");
        }

        if (mode.Stores is { } stores && !(stores is { LeanBatches: > 0, NormalBatches: > 0, HoardBatches: > 0, StationBatch: > 0, TurretBatch: > 0, HqRoom: > 0, WasteShare: > 0f and <= 1f, DepotReach: > 0f, HandLoad: > 0 }))
        {
            throw new ArgumentException($"Match mode \"{mode.Id}\" has trays or Depots without room.");
        }

        if (mode.Stores is { } hauled && !(hauled is { MaxHaulers: > 0, HqHaulers: >= 0, DepotHaulers: >= 0, HaulerLookSeconds: > 0f, UnreachableSeconds: > 0f }
            && hauled.HqHaulers <= hauled.MaxHaulers && hauled.DepotHaulers <= hauled.MaxHaulers))
        {
            throw new ArgumentException($"Match mode \"{mode.Id}\" starts Depots with more haulers than they may have, or its haulers never look for a job.");
        }

        if (mode.Stores is { } robbed && !(robbed is { RaidSeconds: > 0f, RaidersPerTarget: > 0, LoadedSpeed: > 0f and <= 1f, CrateShare: >= 0f and <= 1f, CrateSeconds: > 0f, RobReach: > 0f, StationWaitReach: >= 0f }))
        {
            throw new ArgumentException($"Match mode \"{mode.Id}\" has raiders who take no time, get no turn or can't walk off with anything, or crates that are gone at once.");
        }
    }

    private void ValidateRoads(MatchModeRecord mode)
    {
        if (mode.Roads is not RoadsRecord roads)
        {
            return;
        }

        string owner = $"The roads of Match mode \"{mode.Id}\"";
        foreach (RoadKindRecord kind in new[] { roads.Dirt, roads.Paved, roads.RailBed })
        {
            if (kind is not { DigSeconds: > 0f, FootSpeed: > 0f, CartSpeed: > 0f })
            {
                throw new ArgumentException($"{owner} have one without a speed or a time to lay it.");
            }

            foreach (RoadPriceRecord price in kind.Prices)
            {
                ValidateRoadPrice(price, owner);
            }
        }

        if (roads.Track is not (null or { DigSeconds: 0f, FootSpeed: > 0f, CartSpeed: > 0f, LastsSeconds: > 0f, Prices.Count: 0 }))
        {
            throw new ArgumentException($"{owner} have a Track that isn't there at once for nothing, has no speed or never goes.");
        }

        ValidateRoadPrice(roads.Crossing, owner);
        if (roads is not { TearUpSeconds: > 0f, DoorReach: > 0f, WorkReach: > 0f, StandReach: > 0f, RailBatchSeconds: > 0f })
        {
            throw new ArgumentException($"{owner} name no time to tear one up, no reach or no time between batches.");
        }
    }

    private void ValidateCarts(MatchModeRecord mode)
    {
        if (mode.Carts is not CartsRecord carts)
        {
            return;
        }

        string owner = $"The Carts of Match mode \"{mode.Id}\"";
        if (mode.Roads == null || mode.Stores == null)
        {
            throw new ArgumentException($"{owner} need roads to drive on and Depots to drive between.");
        }

        RequireGoods(carts.Price, owner);
        RequireGoods(carts.RepairPrice, owner);
        if (carts is not { Capacity: > 0, Speed: > 0f, MaxHp: > 0, StartingCarts: >= 0, MaxLines: > 0, LoadSeconds: >= 0f, FillSeconds: >= 0f, GiveWaySeconds: >= 0f, PushSeconds: > 0f }
            || carts is not { PatienceSeconds: > 0f, PullerReach: > 0f, BreakMetres: > 0f, CycleSeconds: > 0f, CrossingMemorySeconds: > 0f, BuildSeconds: > 0f, RepairSeconds: > 0f }
            || carts is not { Radius: > 0f, VergeSpeed: > 0f, MostOnVerge: > 0, ShaftReach: > 0f, NobodyComesSeconds: > 0f, NoWaySeconds: > 0f, BreakSpread: >= 0f and < 1f, GiveWayHalfCells: >= 0, NewestWaitShare: > 0f and <= 1f, JamSeconds: > 0f }
            || carts.MaxPerSide < carts.StartingCarts)
        {
            throw new ArgumentException($"{owner} can't drive, never lose patience, or are more at the start than a Side may have.");
        }

        if (carts.Convoy is ConvoyRecord convoy && (convoy is not { MaxCarts: > 1, RoadSpeed: > 0f, EscortReach: > 0f, Departures.Count: > 0 } || convoy.Departures.Any(seconds => seconds <= 0)))
        {
            throw new ArgumentException($"{owner} have convoys of one Cart, or ones that never leave.");
        }
    }

    private void ValidateRoads(FactionRecord faction, string owner)
    {
        if (faction.Roads is { OffRoadSpeed: not > 0f })
        {
            throw new ArgumentException($"{owner} can't move without a road.");
        }

        if (faction.Roads?.DirtPrice is RoadPriceRecord price)
        {
            ValidateRoadPrice(price, owner);
        }
    }

    private void ValidateRoadPrice(RoadPriceRecord price, string owner)
    {
        RequireGoods(price.Goods, owner);
        if (price.Cells < 1)
        {
            throw new ArgumentException($"{owner} have a price for no cell at all.");
        }
    }

    private static void ValidateBusinessBot(MatchModeRecord mode)
    {
        if (mode.BusinessBot is not { } bot)
        {
            return;
        }

        if (mode.Economy == null || bot.Characters.Count == 0 || !(bot.DecisionSeconds > 0f))
        {
            throw new ArgumentException($"The Bots of Match mode \"{mode.Id}\" need a Market, a character and a time between decisions.");
        }

        if (bot.SellOffRoomOneIn < 1 || bot.RunnersOneIn < 1 || bot.RaceShelfOneIn < 1 || bot.RumourShelfOneIn < 1 || bot.ContractPauseSeconds < 1)
        {
            throw new ArgumentException($"A share of one in so many of the Bots of Match mode \"{mode.Id}\", or their pause between purchases, is below 1.");
        }

        HashSet<DefinitionId> named = [];
        foreach (BotCharacterRecord character in bot.Characters)
        {
            if (!named.Add(character.Id))
            {
                throw new ArgumentException($"Match mode \"{mode.Id}\" has two Bot characters \"{character.Id}\".");
            }

            RequireSane(character, mode);
        }
    }

    private static void ValidateFieldBot(MatchModeRecord mode)
    {
        if (mode.FieldBot is not { } bot)
        {
            return;
        }

        if (bot.LookSeconds <= 0f || bot.HandCredits < 0 || bot.HomeHands < 0 || bot.AwayPerMille is < 0 or > 1000 || bot.ReachMeters < 0 || bot.StallSeconds <= 0 || bot.RestSeconds < 0 || bot.SpendPerMille is < 0 or > 1000
            || bot.FightersPerCreature < 1 || bot.MarginPerMille < 1000 || bot.CloseRenownPerMille < 1000 || !bot.Levels.Any(level => level.Id == bot.Usual) || bot.Levels.Select(level => level.Id).Distinct().Count() != bot.Levels.Count)
        {
            throw new ArgumentException($"How Bots of Match mode \"{mode.Id}\" go about Glades and events has a number that makes no sense, or no usual level.");
        }

        foreach (BotCharacterRecord level in bot.Levels)
        {
            RequireSane(level, mode);
        }
    }

    private static void RequireSane(BotCharacterRecord character, MatchModeRecord mode)
    {
        BotDaringRecord daring = character.Daring;
        if (daring.NervePerMille < 0 || daring.GuessPerMille < 0 || daring.LeastSeconds < 0 || daring.MostSeconds < daring.LeastSeconds || daring.PauseSeconds < 0 || daring.MostHands < 0 || daring.Courts < 0 || daring.RenownPerMille < 0)
        {
            throw new ArgumentException($"What the Bots \"{character.Id}\" of Match mode \"{mode.Id}\" dare has a number that makes no sense.");
        }
    }
}

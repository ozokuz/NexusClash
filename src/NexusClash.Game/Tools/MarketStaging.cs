using System.Linq;
using Godot;
using NexusClash.App;
using NexusClash.Data;
using NexusClash.Entities.Buildings;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Economy;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Views;
using NexusClash.Systems.Goods;
using NexusClash.World;

namespace NexusClash.Tools;

/// <summary>
/// Stages Short Economy a few minutes in, with trades behind it, for the parity screenshot set (see <see cref="ParityShotStaging"/>):
/// with a Good open, with as many Goods as the full catalogue is planned to have, and as a Spectator of four Sides.
/// </summary>
internal static class MarketStaging
{
    public const string OpenShot = "hud_market";
    public const string FullShot = "hud_market_full";
    public const string SpectatorShot = "hud_market_spectator";
    public const string WorthShot = "hud_worth";

    private const int FullCount = 25;

    /// <summary>The Goods a match between Clankers has on the Market.</summary>
    private const int ShippedOnMarket = 5;
    private const int TradeRounds = 34;

    /// <summary>The cheapest Goods are traded, which the Sides can pay for.</summary>
    private const int TradedGoods = 10;
    private const float SecondsBetweenTrades = 5f;

    private static readonly string[] _extraNames =
    [
        "Coal", "Stone", "Clay", "Sand", "Oil", "Steel", "Glass", "Bricks", "Planks", "Tools", "Bread", "Fish", "Cloth", "Paper", "Rubber",
        "Plastic", "Circuits", "Batteries", "Medicine", "Furniture", "Machinery", "Jewellery",
    ];

    public static bool IsMarketShot(string shotId) => shotId is OpenShot or FullShot or SpectatorShot or WorthShot;

    /// <summary>Builds the match scene of <paramref name="shotId"/> under <paramref name="parent"/>.</summary>
    public static NavSceneRoot BuildMatch(Node parent, string shotId)
    {
        MatchSettings settings = MatchSettings.Default with { Mode = new DefinitionId("short_economy") };
        if (shotId == SpectatorShot)
        {
            settings = settings with
            {
                Format = MatchFormat.FreeForAllFour,
                Seats = MatchSeats.Of(SeatOccupant.Bot, SeatOccupant.Bot, SeatOccupant.Bot, SeatOccupant.Bot),
            };
        }

        if (shotId == WorthShot)
        {
            settings = settings with
            {
                Format = MatchFormat.FreeForAllFour,
                Seats = MatchSeats.Of(SeatOccupant.Host, SeatOccupant.Bot, SeatOccupant.Bot, SeatOccupant.Bot),
            };
        }

        SceneRoutes.UseMatchSettings(settings);
        if (shotId != FullShot)
        {
            return ParityUiStaging.BuildMatch(parent);
        }

        MatchRulesResource rules = MatchConfig.LoadDefaultRules();
        (GoodCatalogResource? catalog, FactoryRecipeDefinition[] recipes) = (rules.GoodCatalog, rules.AutomaticRecipes);
        try
        {
            AddGoods(rules);
            return ParityUiStaging.BuildMatch(parent);
        }
        finally
        {
            (rules.GoodCatalog, rules.AutomaticRecipes) = (catalog, recipes);
        }
    }

    /// <summary>Plays <paramref name="shotId"/>'s trades in <paramref name="arena"/> and returns the point to look at.</summary>
    public static Vector3 Stage(ArenaBuildResult arena, string shotId)
    {
        MatchController match = arena.MatchController;
        SideId[] sides = [.. match.LastView!.Sides.Select(side => side.Side)];
        foreach (SideId side in sides)
        {
            MatchStaging.SetGoods(match, side, StagedGoods.Of(64, 48, 20, 24, 12));
            match.GiveDebugOrder(MatchOrder.DebugExploreMap(side));
        }

        PlayTrades(match, sides);
        if (shotId != SpectatorShot
            && ParityUiStaging.PlaceCompleted(match, BuildingIds.RobotFactory, arena.PlayerHq.GlobalPosition + new Vector3(1.5f, 0f, 8.5f)) is Building factory)
        {
            arena.PlayerInput.Selection.SelectSingleBuilding(factory);
        }

        SideId trader = sides[0];
        match.Submit(MatchOrder.SetSellLine(trader, StagedGoods.Wood, 40, Credits.Of(6)));
        match.Submit(MatchOrder.SetBuyLine(trader, StagedGoods.Wood, 20, Credits.Of(3)));
        match.Submit(MatchOrder.SetBuyLine(sides[^1], StagedGoods.Ore, 30, Credits.Of(4)));
        if (shotId == WorthShot)
        {
            BuyIntoDebt(match, trader);
        }

        match.RunTicks(2);
        return match.LastView?.Market?.Exchange?.Position.ToGodot() ?? arena.PlayerHq.GlobalPosition;
    }

    /// <summary>Opens a Good's panel once the HUD has its size, or the player's own Worth.</summary>
    public static void Settle(NavSceneRoot nav, string shotId)
    {
        if (shotId == WorthShot)
        {
            nav.Hud!.Rivals.Toggle(SideId.Cyan);
        }
        else
        {
            nav.Hud!.Market.HandleKey(Key.M, shiftHeld: false);
        }
    }

    /// <summary>Has <paramref name="side"/> buy a few of every Good until nothing more is to be had on Debt.</summary>
    private static void BuyIntoDebt(MatchController match, SideId side)
    {
        MatchStaging.SetGoods(match, side, default);
        for (int round = 0; round < TradeRounds; round++)
        {
            foreach (MarketGoodView good in match.LastView!.Market!.Goods)
            {
                match.Submit(MatchOrder.BuyGood(side, good.Good, 2));
            }

            match.RunTicks(1);
        }

        match.RunTicks(TickRate.TicksPerSecond);
    }

    private static void PlayTrades(MatchController match, SideId[] sides)
    {
        DefinitionId[] goods = [.. match.LastView!.Market!.Goods.OrderBy(good => good.Price.Hundredths).Take(TradedGoods).Select(good => good.Good)];
        for (int round = 0; round < TradeRounds; round++)
        {
            SideId side = sides[round % sides.Length];
            DefinitionId good = goods[round * 3 % goods.Length];
            int amount = 4 + (round * 5 % 13);
            match.Submit(round % 3 == 2 ? MatchOrder.SellGood(side, good, amount) : MatchOrder.BuyGood(side, good, amount));
            match.RunTicks((int)(SecondsBetweenTrades * TickRate.TicksPerSecond));
        }
    }

    /// <summary>Adds Goods to <paramref name="rules"/> until there are <see cref="FullCount"/> on the Market, made by a recipe so that the match has them.</summary>
    private static void AddGoods(MatchRulesResource rules)
    {
        GoodDefinition[] shipped = rules.GoodCatalog?.Goods ?? [.. GoodCatalog.All.Select(good => GoodCatalog.GetDefinition(good)!)];
        GoodDefinition[] made = [.. _extraNames.Take(FullCount - ShippedOnMarket).Select((name, i) => new GoodDefinition
        {
            Id = $"staged_{name.ToLowerInvariant()}",
            DisplayName = name,
            Icon = shipped[i % shipped.Length].Icon,
            Price = 3 + (i * 7 % 60),
            NormalShelf = 20 + (i * 11 % 70),
        })];
        rules.GoodCatalog = new GoodCatalogResource { Goods = [.. shipped, .. made] };
        var others = new Godot.Collections.Dictionary<string, int>();
        foreach (GoodDefinition good in made.Skip(1))
        {
            others[good.Id] = 1;
        }

        rules.AutomaticRecipes =
        [
            .. rules.AutomaticRecipes,
            new FactoryRecipeDefinition
            {
                Id = "staged_everything", Factory = BuildingIds.MetalFactory.Value, Inputs = new() { ["wood"] = 1 },
                OutputGood = made[0].Id, OutputAmount = 1, ByProducts = others, CycleSeconds = 5f,
            },
        ];
    }
}

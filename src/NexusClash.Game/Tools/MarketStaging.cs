using System.Linq;
using Godot;
using NexusClash.App;
using NexusClash.Data;
using NexusClash.Entities.Buildings;
using NexusClash.Match;
using NexusClash.Player;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Economy;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Views;
using NexusClash.Systems.Goods;
using NexusClash.Ui.Hud.Hints;
using NexusClash.Ui.Hud.Panels;
using NexusClash.World;
using NexusClash.World.Environments;
using NexusClash.World.MapGeneration;

namespace NexusClash.Tools;

/// <summary>
/// Stages Short Economy a few minutes in, with trades behind it, for the parity screenshot set (see <see cref="ParityShotStaging"/>):
/// with a Good open, on a Map with Deposits of every Good a shared Station is for, as a Spectator of four Sides,
/// and with a page of the shared production buildings in the build bar.
/// </summary>
internal static class MarketStaging
{
    public const string OpenShot = "hud_market";
    public const string StartShot = "hud_market_start";
    public const string StationsShot = "hud_market_stations";
    public const string SpectatorShot = "hud_market_spectator";
    public const string WorthShot = "hud_worth";
    public const string DealsShot = "hud_deals";
    public const string TraderShot = "hud_trader";
    public const string StrikeShot = "hud_strike";
    public const string TellHintShot = "hud_tell_hint";
    public const string BackMarketShot = "hud_back_market";
    public const string LiesShot = "hud_lies";
    public const string LiesSpectatorShot = "hud_lies_spectator";
    public const string LandSchemesShot = "hud_land_schemes";
    public const string OfficeSchemesShot = "hud_office_schemes";
    public const string AuctionShot = "hud_auction";
    public const string PatentShot = "hud_patent";
    public const string EveryPatentShot = "hud_every_patent";
    public const string FoldedShot = "hud_folded";
    public const string ForecastShot = "hud_forecast";
    public const string WetWeekShot = "hud_wet_week";
    public const string FlareShot = "hud_flare";
    public const string IndustryShot = "hud_build_industry";
    public const string HouseholdShot = "hud_build_household";
    public const string PanelShot = "hud_panel";
    public const string PanelMovedShot = "hud_panel_moved";
    public const string PanelMinimisedShot = "hud_panel_minimised";

    private const int TradeRounds = 34;

    /// <summary>The cheapest Goods are traded, which the Sides can pay for.</summary>
    private const int TradedGoods = 10;
    private const float SecondsBetweenTrades = 5f;

    public static readonly string[] Shots =
    [
        OpenShot, StartShot, StationsShot, SpectatorShot, WorthShot, DealsShot, TraderShot, StrikeShot, TellHintShot, BackMarketShot, LiesShot, LiesSpectatorShot, LandSchemesShot, OfficeSchemesShot, AuctionShot, PatentShot, EveryPatentShot, FoldedShot, ForecastShot, WetWeekShot, FlareShot, IndustryShot, HouseholdShot, PanelShot, PanelMovedShot, PanelMinimisedShot,
    ];

    /// <summary>Builds the match scene of <paramref name="shotId"/> under <paramref name="parent"/>.</summary>
    public static NavSceneRoot BuildMatch(Node parent, string shotId)
    {
        MatchSettings settings = PresetLibrary.BuiltIn.ApplyMode(MatchSettings.Default, new DefinitionId("short_economy"));
        if (shotId is SpectatorShot or LiesSpectatorShot)
        {
            settings = settings with
            {
                Format = MatchFormat.FreeForAllFour,
                Seats = MatchSeats.Of(SeatOccupant.Bot, SeatOccupant.Bot, SeatOccupant.Bot, SeatOccupant.Bot),
            };
        }

        if (shotId is IndustryShot or HouseholdShot)
        {
            settings = settings with { Factions = [new DefinitionId("combhold"), new DefinitionId("clankers")] };
        }

        if (shotId == FlareShot)
        {
            settings = settings with { Environment = new DefinitionId("mineral_planet") };
            settings = settings with { Map = settings.Fit(settings.Map) };
        }

        if (shotId is WorthShot or DealsShot or StrikeShot or TellHintShot or BackMarketShot or LiesShot or LandSchemesShot or OfficeSchemesShot or AuctionShot or PatentShot or EveryPatentShot or FoldedShot or PanelShot or PanelMovedShot or PanelMinimisedShot)
        {
            settings = settings with
            {
                Format = MatchFormat.FreeForAllFour,
                Seats = MatchSeats.Of(SeatOccupant.Host, SeatOccupant.Bot, SeatOccupant.Bot, SeatOccupant.Bot),
            };
        }

        if (shotId != StationsShot)
        {
            SceneRoutes.UseMatchSettings(settings);
            return ParityUiStaging.BuildMatch(parent);
        }

        MatchRulesResource rules = WithEveryDeposit();
        EnvironmentRecord world = rules.EnvironmentCatalog!.Environments[0].ToRecord();
        SceneRoutes.UseMatchSettings(settings with { Map = world.Fit(MatchSettings.Default.Map) });
        return ParityUiStaging.BuildMatch(parent, rules);
    }

    /// <summary>Plays <paramref name="shotId"/>'s trades in <paramref name="arena"/> and returns the point to look at.</summary>
    public static Vector3 Stage(ArenaBuildResult arena, string shotId)
    {
        MatchController match = arena.MatchController;
        if (shotId == StartShot)
        {
            // Just as the player finds it.
            return arena.PlayerHq.GlobalPosition;
        }

        SideId[] sides = [.. match.LastView!.Sides.Select(side => side.Side)];
        foreach (SideId side in sides)
        {
            MatchStaging.SetGoods(match, side, StagedGoods.Of(60, 48, 20, 24, 0));
            match.GiveDebugOrder(MatchOrder.DebugExploreMap(side));
        }

        PlayTrades(match, sides);
        if (shotId is DealsShot or TraderShot)
        {
            return DealsStaging.Stage(arena, sides[0], sides[1], lookAtLanding: shotId == TraderShot);
        }

        if (shotId is StrikeShot or TellHintShot or BackMarketShot)
        {
            if (shotId == TellHintShot)
            {
                // The capture starts with every hint seen.
                GameSettings.From(match)?.ForgetHints();
                GameSettings.From(match)?.SetHintSeen(FirstMatchHints.Claim);
            }

            return SchemesStaging.Stage(arena, sides[0], sides[1], lookAtStall: shotId == BackMarketShot);
        }

        if (shotId is LiesShot or LiesSpectatorShot)
        {
            return SchemesStaging.StageLies(arena, sides[0], sides[1], sides[2]);
        }

        if (shotId == LandSchemesShot)
        {
            return SchemesStaging.StageLand(arena, sides[0], sides[1]);
        }

        if (shotId == OfficeSchemesShot)
        {
            return SchemesStaging.StageOffice(arena, sides[0], sides[1]);
        }

        if (shotId is AuctionShot or PatentShot)
        {
            return AuctionStaging.Stage(arena, sides[0], sides[1], isBidding: shotId == AuctionShot);
        }

        if (shotId is EveryPatentShot or FoldedShot)
        {
            return AuctionStaging.StageEveryPatent(arena, sides, looksAtFolded: shotId == FoldedShot);
        }

        if (ShocksStaging.IsShockShot(shotId))
        {
            return ShocksStaging.Stage(arena, sides[0], shotId);
        }

        if (shotId is IndustryShot or HouseholdShot)
        {
            arena.PlayerInput.Selection.SelectSingleBuilding(arena.PlayerHq);
        }
        else if (shotId is not (SpectatorShot or PanelShot or PanelMovedShot or PanelMinimisedShot)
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
            TradeShares(match, sides);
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
            nav.Hud!.Panels.Open(HudPanelTable.Rivals);
            nav.Hud.Rivals.Toggle(SideId.Cyan);
        }
        else if (shotId is PanelShot or PanelMovedShot or PanelMinimisedShot)
        {
            nav.Hud!.Panels.Open(HudPanelTable.Rivals);
            if (shotId != PanelShot)
            {
                Drag(nav.Hud.Rivals.Panel, new Vector2(-40f, 260f));
                nav.Hud.Rivals.Panel.PinButton.InvokeClick();
            }

            if (shotId == PanelMinimisedShot)
            {
                nav.Hud.Rivals.Panel.MinimiseButton.InvokeClick();
            }
        }
        else if (shotId == DealsShot)
        {
            nav.Hud!.Panels.Open(HudPanelTable.Deals);
            nav.Hud.Market.Pick(StagedGoods.Ore);
        }
        else if (shotId is TraderShot)
        {
            nav.Hud!.Panels.Open(HudPanelTable.Deals);
        }
        else if (shotId is StrikeShot or TellHintShot)
        {
            nav.Hud!.Deals.Refresh();
        }
        else if (shotId is BackMarketShot or LiesShot or LiesSpectatorShot or LandSchemesShot or OfficeSchemesShot)
        {
            nav.Hud!.Panels.Open(HudPanelTable.Schemes);
        }
        else if (shotId is AuctionShot or PatentShot)
        {
            AuctionStaging.Settle(nav, isBidding: shotId == AuctionShot);
        }
        else if (shotId is EveryPatentShot or FoldedShot)
        {
            AuctionStaging.SettleEveryPatent(nav, isOpen: shotId == EveryPatentShot);
        }
        else if (ShocksStaging.IsShockShot(shotId))
        {
            ShocksStaging.Settle(nav, shotId);
        }
        else if (shotId is IndustryShot or HouseholdShot)
        {
            nav.Hud!.BuildBar.ShowPage(shotId == IndustryShot ? 2 : 3);
        }
        else if (shotId != StartShot)
        {
            nav.Hud!.Panels.Toggle(HudPanelTable.Market);
        }
    }

    /// <summary>Drags <paramref name="panel"/> by its header, as the mouse does.</summary>
    private static void Drag(HudPanel panel, Vector2 way)
    {
        Vector2 at = panel.GlobalPosition + (Vector2.One * 8f);
        panel.Header.EmitSignal(Control.SignalName.GuiInput, new InputEventMouseButton { ButtonIndex = MouseButton.Left, Pressed = true, GlobalPosition = at });
        panel.Header.EmitSignal(Control.SignalName.GuiInput, new InputEventMouseMotion { GlobalPosition = at + way });
        panel.Header.EmitSignal(Control.SignalName.GuiInput, new InputEventMouseButton { ButtonIndex = MouseButton.Left, Pressed = false, GlobalPosition = at + way });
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

    /// <summary>Has every Side buy a Share of the next two, the last one take one of those from its holder, and the first one sell one of its own.</summary>
    private static void TradeShares(MatchController match, SideId[] sides)
    {
        var any = Credits.Of(100_000);
        for (int step = 1; step <= 2; step++)
        {
            for (int i = 0; i < sides.Length; i++)
            {
                match.Submit(MatchOrder.BuyShare(sides[i], sides[(i + step) % sides.Length], null, any));
            }
        }

        match.Submit(MatchOrder.BuyShare(sides[^1], sides[2], sides[0], any));
        match.Submit(MatchOrder.SellShare(sides[0], sides[0], default));
        match.RunTicks(1);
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

    /// <summary>The shipped rules with a world that has a few Deposits of every Raw resource Short Economy offers a Station for, in every Match mode.</summary>
    private static MatchRulesResource WithEveryDeposit()
    {
        var rules = (MatchRulesResource)MatchConfig.LoadDefaultRules().Duplicate();
        var world = (EnvironmentDefinition)rules.EnvironmentCatalog!.Environments[0].Duplicate();
        world.Modes = [];
        world.RawResources =
        [
            .. world.RawResources,
            .. MatchConfig.FindMode(new DefinitionId("short_economy"))!.Buildings
                .Select(id => BuildingCatalog.Default.Find(new DefinitionId(id))!.StationGoodId)
                .OfType<DefinitionId>()
                .Distinct()
                .Select(good => new RawResourceDefinition
                {
                    Good = good.Value, DefaultClusters = 2, MaxClusters = 2, DepositsPerClusterMin = 1, DepositsPerClusterMax = 2, ClusterRadius = 4f,
                }),
        ];
        // The others stay, as modes name them.
        rules.EnvironmentCatalog = new EnvironmentCatalogResource { Environments = [world, .. rules.EnvironmentCatalog.Environments.Skip(1)] };
        return rules;
    }
}

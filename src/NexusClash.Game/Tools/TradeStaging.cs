using Godot;
using NexusClash.App;
using NexusClash.Entities.Buildings;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Offers;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Roads;
using NexusClash.Simulation.Weather;
using NexusClash.World;

namespace NexusClash.Tools;

/// <summary>
/// Stages trade between Sides for the parity screenshot set: the card of an offer beside the trade panel while a deal runs, the Market Post it runs at, and an offer of places in the Omen, and what a Spectator reads of it all.
/// </summary>
internal static class TradeStaging
{
    public const string ShotPrefix = "hud_long_trade";
    public const string OfferShot = "hud_long_trade_offer";
    public const string PostShot = "hud_long_trade_post";
    public const string ShelterShot = "hud_long_trade_shelter";
    public const string SpectatorShot = "hud_long_trade_spectator";

    private static readonly DefinitionId _depot = new("depot");
    private static readonly DefinitionId _planks = new("planks");
    private static readonly DefinitionId _bricks = new("bricks");
    private static readonly DefinitionId _steel = new("steel");

    /// <summary>The match of the Carts; nobody holds a Seat in it for the shot of a Spectator.</summary>
    public static void ChooseMatch(string shotId)
    {
        CartStaging.ChooseMatch();
        if (shotId == SpectatorShot)
        {
            SceneRoutes.UseMatchSettings(SceneRoutes.CurrentMatchSettings with { Seats = MatchSeats.BotVsBot });
        }
    }

    /// <summary>
    /// Two neighbours on open ground with a road between, which both may use: Cyan with a Market Post, 60 Planks and 40 Steel, and beside it a Depot of Orange with 90 Bricks, 90 Steel and
    /// three Carts. Takes twelve seconds of the match, for the Carts to get on their way.
    /// </summary>
    public static (EntityId Post, EntityId Depot) StageNeighbours(MatchController match)
    {
        Vector3 At(float x, float z) => InwardFrom(match.GetHq(SideId.Cyan)!.GlobalPosition, x, z);
        MatchStaging.SetTier(match, SideId.Cyan, TierStaging.Last);
        MatchStaging.AddGoods(match, match.GetHq(SideId.Cyan)!.Id, StoreRole.Depot, [new GoodAmount(_planks, 60), new GoodAmount(_steel, 40)]);
        EntityId post = MatchStaging.AddFinished(match, SideId.Cyan, new DefinitionId("market_post"), At(9f, 4f));
        EntityId theirs = MatchStaging.AddFinished(match, SideId.Orange, _depot, At(18f, 0f));
        MatchStaging.AddGoods(match, theirs, StoreRole.Depot, [new GoodAmount(_bricks, 90), new GoodAmount(_steel, 90)]);
        RoadStaging.LayFinished(match, RoadKind.Dirt, At(0f, 0f), At(18f, 0f));
        RoadStaging.LayFinished(match, RoadKind.Dirt, At(9f, 0f), At(9f, 4f));
        for (int i = 0; i < 3; i++)
        {
            MatchStaging.AddCart(match, SideId.Orange, theirs);
            MatchStaging.SpawnUnit(match, SideId.Orange, UnitIds.Worker, At(17f + i, 4f));
        }

        match.RunTicks(12 * TickRate.TicksPerSecond);
        return (post, theirs);
    }

    /// <summary>Stages <paramref name="shotId"/> between two neighbours and returns the point to look at.</summary>
    public static Vector3 Stage(ArenaBuildResult arena, string shotId)
    {
        MatchController match = arena.MatchController;
        (EntityId post, _) = StageNeighbours(match);
        Vector3 At(float x, float z) => InwardFrom(match.GetHq(SideId.Cyan)!.GlobalPosition, x, z);

        if (shotId == ShelterShot)
        {
            MatchStaging.AddFinished(match, SideId.Cyan, new DefinitionId("shelter"), At(6f, 10f));
            MatchStaging.SetWeather(match, WeatherPhase.Omen);
            match.RunTicks(TickRate.TicksPerSecond);
            Offer(match, new OfferTerms(SideId.Cyan, [OfferItem.Of(_bricks, 20)], [OfferItem.Places(4)], 1, OfferRisk.Sender), isAnswered: false);
            match.RunTicks(TickRate.TicksPerSecond);
            return At(8f, 6f);
        }

        Offer(match, new OfferTerms(SideId.Cyan, [OfferItem.Of(_bricks, 40)], [OfferItem.Of(_planks, 30)], 2, OfferRisk.Sender), isAnswered: true);
        MatchStaging.AddGoods(match, post, StoreRole.Counter, [new GoodAmount(_planks, 30)]);
        for (int i = 0; i < 60 && match.LastView?.SideOf(SideId.Cyan)?.Offers?.Deals is not [{ Brought: > 0 }]; i++)
        {
            match.RunTicks(TickRate.TicksPerSecond);
        }

        if (shotId == PostShot)
        {
            if (match.TryGetBuilding(post, out Building? selected))
            {
                arena.PlayerInput.Selection.SelectSingleBuilding(selected);
            }

            return At(12f, 3f);
        }

        Offer(match, new OfferTerms(SideId.Cyan, [OfferItem.Of(_steel, 30)], [OfferItem.Of(_planks, 20)], 5, OfferRisk.Receiver), isAnswered: false);
        match.RunTicks(TickRate.TicksPerSecond);
        return At(8f, 6f);
    }

    /// <summary>Opens the trade panel beside the card, with something put together.</summary>
    public static void Settle(NavSceneRoot nav, string shotId)
    {
        if (shotId == SpectatorShot)
        {
            nav.Hud!.Trade.Toggle();
        }
        else if (shotId == OfferShot)
        {
            nav.Hud!.Trade.Toggle();
            nav.Hud.Trade.Gives.Choose(_steel, 10);
            nav.Hud.Trade.Asks.Choose(_bricks, 20);
        }
    }

    /// <summary>The point <paramref name="x"/> and <paramref name="z"/> away from <paramref name="hq"/>, towards the middle of the Map.</summary>
    private static Vector3 InwardFrom(Vector3 hq, float x, float z) => hq + new Vector3(hq.X < 0f ? x : -x, 0f, hq.Z < 0f ? z : -z);

    private static void Offer(MatchController match, OfferTerms terms, bool isAnswered)
    {
        match.Submit(MatchOrder.MakeOffer(SideId.Orange, terms), outcome =>
        {
            if (!outcome.Succeeded)
            {
                GD.PushError($"The offer was refused: {outcome.Rejection}.");
            }
            else if (isAnswered)
            {
                match.Submit(MatchOrder.AnswerOffer(SideId.Cyan, outcome.Created, isYes: true));
            }
        });
        match.RunTicks(2);
    }
}

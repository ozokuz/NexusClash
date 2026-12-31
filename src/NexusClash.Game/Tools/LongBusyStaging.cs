using System.Collections.Generic;
using System.Linq;
using Godot;
using NexusClash.App;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Offers;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Roads;
using NexusClash.Simulation.Weather;
using NexusClash.Ui.Hud.Panels;
using NexusClash.Ui.Kit;
using NexusClash.World;

namespace NexusClash.Tools;

/// <summary>
/// Stages what a player sees at the start of Long Combined and of Short Combat, and a minute of Long Combined with four Sides in which much goes on at once: an Omen, workshops that stand still,
/// an offer, a vote, neutral peoples and many kinds of Goods. As the player finds it, with one panel open, with a Storm about to hit, at the largest UI scale, and as a Spectator sees it.
/// </summary>
internal static class LongBusyStaging
{
    public const string ShotPrefix = "hud_long_busy";
    public const string PlayerShot = "hud_long_busy";
    public const string PanelShot = "hud_long_busy_panel";

    /// <summary>One of the buttons at the top left has its panel open and another is under the mouse.</summary>
    public const string ButtonsShot = "hud_long_busy_buttons";
    public const string StormShot = "hud_long_busy_storm";
    public const string LargeShot = "hud_long_busy_150";
    public const string SpectatorShot = "hud_long_busy_spectator";
    public const string SideShot = "hud_long_busy_spectator_side";
    public const string LargeSideShot = "hud_long_busy_spectator_150";
    public const string StartShot = "hud_long_start";
    public const string CombatStartShot = "hud_combat_start";

    public static readonly string[] Shots = [StartShot, PlayerShot, PanelShot, ButtonsShot, StormShot, LargeShot, SpectatorShot, SideShot, LargeSideShot, CombatStartShot];

    private static readonly DefinitionId _planks = new("planks");
    private static readonly DefinitionId _bricks = new("bricks");

    public static float UiScaleOf(string shotId) => shotId is LargeShot or LargeSideShot ? 1.5f : 1f;

    public static void ChooseMatch(string shotId)
    {
        if (shotId == CombatStartShot)
        {
            return;
        }

        SceneRoutes.EventSeed = 5;
        MatchSettings settings = LongCombinedStaging.SettingsFor(onMineralPlanet: false);
        bool isWatched = shotId is SpectatorShot or SideShot or LargeSideShot;
        LongCombinedStaging.Play(settings with
        {
            Format = MatchFormat.FreeForAllFour,
            Seats = MatchSeats.Of(isWatched ? SeatOccupant.Bot : SeatOccupant.Host, SeatOccupant.Bot, SeatOccupant.Bot, SeatOccupant.Bot),
            Factions = [new("elarans"), new("clankers"), new("gorrakai"), new("cinderhoard")],
        });
    }

    public static Vector3 Stage(ArenaBuildResult arena, string shotId)
    {
        MatchController match = arena.MatchController;
        Vector3 hq = match.GetHq(SideId.Cyan)!.GlobalPosition;
        if (shotId is StartShot or CombatStartShot)
        {
            return hq;
        }

        Vector3 inward = new(hq.X < 0f ? 1f : -1f, 0f, hq.Z < 0f ? 1f : -1f);
        Vector3 At(float x, float z) => hq + (inward * new Vector3(x, 0f, z));
        EntityId Add(string id, float x, float z, SideId side = SideId.Cyan) => MatchStaging.AddFinished(match, side, new DefinitionId(id), At(x, z));
        SideId neighbour = match.LastView!.Sides.First(side => side.Side != SideId.Cyan).Side;
        MatchStaging.SetTier(match, SideId.Cyan, 2);
        match.Simulation!.StageTechnologies(SideId.Cyan, new DefinitionId("the_assembly"));
        Add("weather_vane", 9f, 1f);
        Add("generator", 15f, 1f);
        Add("pylon", 2f, 11f);
        Add("sawmill", 10f, 12f);
        EntityId toolmaker = Add("toolmaker", 4f, 15f);
        EntityId brickworks = Add("brickworks", 15f, 8f);
        Add("study_hall", 20f, 3f);
        Add("market_post", 18f, 13f);
        EntityId table = Add("assembly_table", 9f, 6f);
        EntityId theirs = Add("depot", 25f, 0f, neighbour);
        RoadStaging.LayFinished(match, RoadKind.Dirt, At(0f, 0f), At(25f, 0f));
        RoadStaging.LayFinished(match, RoadKind.Dirt, At(18f, 0f), At(18f, 13f));
        MatchStaging.AddCart(match, neighbour, theirs);
        match.RunTicks(2);
        IEnumerable<string> goods = ["wood", "stone", "ore", "crystal", "planks", "bricks", "metal", "tools", "bread", "berries", "meat", "clothes", "brandy", "steel", "coal", "glass"];
        MatchStaging.AddGoods(match, match.PlayerHq?.Id ?? match.GetHq(SideId.Cyan)!.Id, StoreRole.Depot,
            [.. goods.Select((good, i) => (Id: new DefinitionId(good), Amount: 12 + (i * 7 % 40))).Where(good => match.Config.Goods.All.Contains(good.Id)).Select(good => new GoodAmount(good.Id, good.Amount))]);
        MatchStaging.AddGoods(match, theirs, StoreRole.Depot, [new GoodAmount(_bricks, 90)]);
        EntityId[] workers = [.. match.GetUnits(SideId.Cyan).Select(unit => unit.Id)];
        Give(match, MatchOrder.ForUnits(MatchOrderKind.Crew, SideId.Cyan, [workers[0]], toolmaker));
        Give(match, MatchOrder.ForUnits(MatchOrderKind.Crew, SideId.Cyan, [workers[1]], brickworks));
        match.RunTicks(30 * TickRate.TicksPerSecond);
        MatchStaging.SetWeather(match, WeatherPhase.Omen, shotId == StormShot ? 14f : 68f, 2);
        Give(match, MatchOrder.CallAssembly(SideId.Cyan, table, new DefinitionId("safe_roads")));
        Give(match, MatchOrder.MakeOffer(neighbour, new OfferTerms(SideId.Cyan, [OfferItem.Of(_bricks, 40)], [OfferItem.Of(_planks, 10)], 2, OfferRisk.Sender)));
        match.RunTicks(4 * TickRate.TicksPerSecond);
        return At(8f, 6f);
    }

    public static void Settle(NavSceneRoot nav, string shotId)
    {
        nav.StormWeather?.Advance(6f);
        nav.Hud!.Notices.Refresh();
        if (shotId is PanelShot or ButtonsShot)
        {
            nav.Hud.Panels.Open(HudPanelTable.Mood);
            if (shotId == ButtonsShot)
            {
                UiButton pointedAt = nav.Hud.Panels.ButtonOf(HudPanelTable.Stock);
                pointedAt.AddThemeStyleboxOverride("normal", pointedAt.GetThemeStylebox("hover"));
            }
        }
        else if (shotId is SideShot or LargeSideShot)
        {
            nav.Hud.WatchedSide.Toggle(SideId.Cyan);
        }
    }

    private static void Give(MatchController match, MatchOrder order) => match.Submit(order, outcome =>
    {
        if (!outcome.Succeeded)
        {
            GD.PushError($"{order.Kind} was refused: {outcome.Rejection}.");
        }
    });
}

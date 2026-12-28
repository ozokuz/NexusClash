using System.Linq;
using Godot;
using NexusClash.App;
using NexusClash.Entities.Buildings;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Weather;
using NexusClash.World;

namespace NexusClash.Tools;

/// <summary>
/// Stages meals and homes of Long Combined for the parity screenshot set: a Settlement with a Granary, a House of each kind and one whose upper floor is being
/// brought, and the same place when the food ran out.
/// </summary>
internal static class PeopleStaging
{
    public const string ShotPrefix = "hud_long_people";
    public const string GranaryShot = "hud_long_people_granary";
    public const string HouseShot = "hud_long_people_house";
    public const string HungryShot = "hud_long_people_hungry";

    private const int MapSeed = 4242;
    private const int HouseholdPage = 5;
    private static readonly DefinitionId _house = new("house");

    /// <summary>Has the next match scene play Long Combined with the Elarans.</summary>
    public static void ChooseMatch(string shotId)
    {
        MatchSettings settings = PresetLibrary.BuiltIn.ApplyMode(MatchSettings.Default, new DefinitionId("long_combined")) with
        {
            MapSeed = MapSeed,
            Factions = [new DefinitionId("elarans"), new DefinitionId("clankers")],
        };
        SceneRoutes.UseMatchSettings(settings with { Map = settings.Fit(settings.Map) });
    }

    /// <summary>Builds the Settlement in <paramref name="arena"/> and returns the point to look at.</summary>
    public static Vector3 Stage(ArenaBuildResult arena, string shotId)
    {
        MatchController match = arena.MatchController;
        Vector3 hq = arena.PlayerHq.GlobalPosition;
        Vector3 inward = new(hq.X < 0f ? 1f : -1f, 0f, hq.Z < 0f ? 1f : -1f);
        MatchStaging.SetTier(match, SideId.Cyan, 1);
        EntityId granary = Add(new DefinitionId("granary"), 9f, 0f);
        EntityId plain = Add(_house, 0f, 8f);
        EntityId tall = Add(_house, 4f, 8f);
        EntityId warm = Add(_house, 8f, 8f);
        match.RunTicks(1);
        MatchStaging.AddGoods(match, granary, StoreRole.Larder, [new GoodAmount(new DefinitionId("bread"), 130), new GoodAmount(new DefinitionId("berries"), 30)]);

        PeopleRecord rules = match.Simulation!.Mode.People!;
        foreach ((EntityId home, UpgradeKind kind) in new[] { (tall, UpgradeKind.UpperFloor), (warm, UpgradeKind.Stove) })
        {
            Give(match, MatchOrder.UpgradeHome(SideId.Cyan, home, kind));
            match.RunTicks(1);
            MatchStaging.AddGoods(match, home, StoreRole.Bill, rules.HomeUpgradeOf(kind)!.Cost);
        }

        match.RunTicks((rules.HomeUpgrades.Max(upgrade => upgrade.Seconds) + 1) * TickRate.TicksPerSecond);
        Give(match, MatchOrder.UpgradeHome(SideId.Cyan, plain, UpgradeKind.UpperFloor));
        match.RunTicks(1);
        MatchStaging.AddGoods(match, plain, StoreRole.Bill, [new GoodAmount(new DefinitionId("planks"), 8)]);
        if (shotId == HungryShot)
        {
            MatchStaging.SetGoods(match, SideId.Cyan, []);
            for (int minute = 0; minute < rules.MealSeconds / 30; minute++)
            {
                // No Storm comes meanwhile, which would leave its bolts in the picture.
                MatchStaging.SetWeather(match, WeatherPhase.Calm);
                match.RunTicks(60 * TickRate.TicksPerSecond);
            }
        }

        match.RunTicks(1);
        Building? selected = match.TryGetBuilding(shotId switch { GranaryShot => granary, HouseShot => plain, _ => arena.PlayerHq.Id }, out Building? found) ? found : null;
        arena.PlayerInput.Selection.SelectSingleBuilding(selected!);
        return hq + (inward * new Vector3(6f, 0f, 5f));

        EntityId Add(DefinitionId building, float x, float z) => MatchStaging.AddFinished(match, SideId.Cyan, building, hq + (inward * new Vector3(x, 0f, z)));
    }

    /// <summary>Shows the page with the Granary, and tells again what everybody heard while the HUD had no size yet.</summary>
    public static void Settle(NavSceneRoot nav, string shotId)
    {
        nav.Hud!.BuildBar.ShowPage(HouseholdPage);
        nav.Hud.Notices.Refresh();
    }

    private static void Give(MatchController match, MatchOrder order) => match.Submit(order, outcome =>
    {
        if (!outcome.Succeeded)
        {
            GD.PushError($"{order.Kind} was refused: {outcome.Rejection}.");
        }
    });
}

using System.Linq;
using Godot;
using NexusClash.App;
using NexusClash.Entities.Buildings;
using NexusClash.Match;
using NexusClash.Player;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Roads;
using NexusClash.Simulation.Weather;
using NexusClash.Ui.Hud.Hints;
using NexusClash.Ui.Hud.Panels;
using NexusClash.World;

namespace NexusClash.Tools;

/// <summary>
/// Stages the Weather cycle of Long Combined for the parity screenshot set: the Calm, an Omen with too few places and what the first strikes will hit, the bell, a strong Storm with a strike and
/// mud on the road, and a Shelter with people in it.
/// </summary>
internal static class WeatherStaging
{
    public const string ShotPrefix = "hud_long_weather";
    public const string CalmShot = "hud_long_weather_calm";
    public const string OmenShot = "hud_long_weather_omen";
    public const string BellShot = "hud_long_weather_bell";
    public const string StormShot = "hud_long_weather_storm";
    public const string ShelterShot = "hud_long_weather_shelter";
    public const string HintShot = "hud_long_weather_hint";

    private const int MapSeed = 4242;
    private const int StrongStorm = 7;

    /// <summary>How many Storms are tried for one that strikes near the base first.</summary>
    private const int MostStorms = 60;

    /// <summary>How long after its start a phase is shown, for its light and air to be all there.</summary>
    private const float SettleSeconds = 6f;

    /// <summary>Has the next match scene play Long Combined.</summary>
    public static void ChooseMatch(string shotId)
    {
        MatchSettings settings = PresetLibrary.BuiltIn.ApplyMode(MatchSettings.Default, new DefinitionId("long_combined")) with { MapSeed = MapSeed };
        DefinitionId elarans = new("elarans");
        settings = settings with { Factions = [elarans, elarans] };
        SceneRoutes.UseMatchSettings(settings with { Map = settings.Fit(settings.Map) });
    }

    /// <summary>Builds a small base and brings its Weather as far as <paramref name="shotId"/> shows it.</summary>
    public static Vector3 Stage(ArenaBuildResult arena, string shotId)
    {
        MatchController match = arena.MatchController;
        Vector3 hq = arena.PlayerHq.GlobalPosition;
        Vector3 inward = new(hq.X < 0f ? 1f : -1f, 0f, hq.Z < 0f ? 1f : -1f);
        Vector3 At(float x, float z) => hq + (inward * new Vector3(x, 0f, z));
        MatchStaging.SetGoods(match, SideId.Cyan, [.. new[] { "wood", "stone", "planks", "bricks" }.Select(good => new GoodAmount(new DefinitionId(good), 100))]);
        MatchStaging.AddFinished(match, SideId.Cyan, BuildingIds.WeatherVane, At(9f, 1f));
        MatchStaging.AddFinished(match, SideId.Cyan, new DefinitionId("lightning_rod"), At(12f, 4f));
        MatchStaging.AddFinished(match, SideId.Cyan, new DefinitionId("generator"), At(15f, 1f));
        MatchStaging.AddFinished(match, SideId.Cyan, new DefinitionId("pylon"), At(2f, 11f));
        EntityId shelter = shotId is OmenShot ? EntityId.None : MatchStaging.AddFinished(match, SideId.Cyan, new DefinitionId("shelter"), At(7f, 10f));
        match.RunTicks(2);
        RoadStaging.Lay(match, RoadKind.Dirt, At(3f, 6.5f), At(16f, 6.5f));
        RoadStaging.Lay(match, RoadKind.Paved, At(3f, 7.5f), At(16f, 7.5f));
        match.RunTicks(40 * TickRate.TicksPerSecond);
        for (int i = 0; i < 9; i++)
        {
            MatchStaging.SpawnUnit(match, SideId.Cyan, new DefinitionId("human_worker"), At(4f + (i * 1.3f), 14f));
        }

        if (shotId == HintShot && GameSettings.From(match) is GameSettings settings)
        {
            settings.ForgetHints();
            foreach (string other in FirstMatchHints.All.Where(hint => hint != FirstMatchHints.Omen))
            {
                settings.SetHintSeen(other);
            }
        }

        // A Storm that is on has been through its Omen, with the bell on.
        bool isStrong = shotId == StormShot;
        int number = isStrong ? StrongStorm : 1;
        MatchStaging.SetWeather(match, shotId == CalmShot ? WeatherPhase.Calm : WeatherPhase.Omen, shotId == CalmShot ? 130f : isStrong || shotId == ShelterShot ? 25f : 68f, number);
        for (; shotId == OmenShot && match.LastView!.Weather!.Strikes.Count == 0 && number < MostStorms; number++)
        {
            MatchStaging.SetWeather(match, WeatherPhase.Omen, 68f, number);
        }

        if (shotId is BellShot or StormShot or ShelterShot)
        {
            match.Submit(MatchOrder.Bell(SideId.Cyan, rings: true));
            match.RunTicks((shotId == BellShot ? 3 : 32) * TickRate.TicksPerSecond);
        }

        if (shotId == ShelterShot && match.TryGetBuilding(shelter, out Building? selected))
        {
            arena.PlayerInput.Selection.SelectSingleBuilding(selected);
        }

        return At(8f, 6f);
    }

    /// <summary>Brings the light and the air up to date once the HUD has its size, and has a strike come down for the picture of the Storm.</summary>
    public static void Settle(NavSceneRoot nav, string shotId)
    {
        nav.StormWeather!.Advance(SettleSeconds);
        nav.Hud!.Panels.Open(HudPanelTable.Weather);
        if (shotId == StormShot)
        {
            LightningStruck? struck = null;
            void Strike(TickEvent news) => struck ??= news as LightningStruck;
            nav.MatchController.WeatherNews += Strike;
            for (int tick = 0; struck == null && tick < 90 * TickRate.TicksPerSecond; tick++)
            {
                nav.MatchController.RunTicks(1);
            }

            nav.MatchController.WeatherNews -= Strike;
            LookAt(nav, struck?.Position.ToGodot());
        }
        else if (shotId == OmenShot)
        {
            LookAt(nav, nav.MatchController.LastView!.Weather!.Strikes is [var mark, ..] ? mark.Place.ToGodot() : null);
        }
    }

    private static void LookAt(NavSceneRoot nav, Vector3? place)
    {
        if (place is Vector3 at && nav.GetViewport().GetCamera3D() is RtsCameraController camera)
        {
            camera.CenterOn(at);
        }
    }
}

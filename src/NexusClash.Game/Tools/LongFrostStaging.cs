using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using NexusClash.App;
using NexusClash.Match;
using NexusClash.Player;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.MapGeneration;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Views;
using NexusClash.Simulation.Weather;
using NexusClash.World;

namespace NexusClash.Tools;

/// <summary>
/// Stages the Long Frost for the parity screenshot set (see <see cref="ParityShotStaging"/>): a base by day, in an Omen and in a Storm, a hot spring, a pond and pines from near by, the edge and the whole of
/// the Map, gathered Ice beside buildings of Cyan, snow on the roofs of several Factions, buildings that are warm, cold and frozen shut, a Glade and a place of Map events.
/// </summary>
internal static class LongFrostStaging
{
    public const string ShotPrefix = "hud_long_frost_";
    public const string BaseShot = ShotPrefix + "base";
    public const string OmenShot = ShotPrefix + "base_omen";
    public const string StormShot = ShotPrefix + "base_storm";
    public const string HudShot = ShotPrefix + "play";
    public const string NearShot = ShotPrefix + "near";
    public const string EdgeShot = ShotPrefix + "edge";
    public const string MapShot = ShotPrefix + "map";
    public const string IceShot = ShotPrefix + "ice";
    public const string IceStormShot = ShotPrefix + "ice_storm";
    public const string RoofsShot = ShotPrefix + "roofs";
    public const string ColdShot = ShotPrefix + "cold";
    public const string ColdStormShot = ShotPrefix + "cold_storm";
    public const string GladeShot = ShotPrefix + "glade";
    public const string RockfallShot = ShotPrefix + "glade_rockfall";
    public const string CircleShot = ShotPrefix + "circle";

    /// <summary>Match setup with this world, whose Map preview shows its ponds.</summary>
    public const string SetupShot = "screen_match_setup_long_frost";

    public static readonly string[] Shots =
        [BaseShot, OmenShot, StormShot, HudShot, NearShot, EdgeShot, MapShot, IceShot, IceStormShot, RoofsShot, ColdShot, ColdStormShot, GladeShot, RockfallShot, CircleShot];

    private const int MapSeed = 309841;

    /// <summary>How long it takes for the light and the air of a phase to be all there, in seconds.</summary>
    private const float SettleSeconds = 6f;

    /// <summary>How many metres one notch of the wheel moves the camera.</summary>
    private const float ZoomStep = 3f;

    private static readonly DefinitionId _ice = new("ice");
    private static readonly DefinitionId _coal = new("coal");
    private static readonly DefinitionId _hearth = new("hearth");
    private static readonly DefinitionId _house = new("house");

    /// <summary>A base as it stands after a while, in metres from the HQ, each where there is room nearest to that.</summary>
    private static readonly (string Building, float X, float Z)[] _base =
    [
        ("hearth", 0f, -10f), ("house", -6f, -10f), ("house", 6f, -10f), ("sawmill", 9f, 0f), ("depot", -9f, 0f), ("ice_station", -9f, 8f), ("coal_station", 8f, 8f), ("barracks", 0f, 10f), ("smelter", 15f, -4f), ("infirmary", -14f, -6f),
    ];

    /// <summary>Who stands about there.</summary>
    private static readonly (string Unit, float X, float Z)[] _people =
    [
        ("human_worker", 3f, -6f), ("human_worker", 4f, -7f), ("human_worker", -3f, -7f), ("human_worker", -4f, 5f), ("guard", 2f, 5f), ("guard", 3.2f, 5.2f), ("guard", 4.4f, 5f), ("mage", 3f, 6.4f),
    ];

    /// <summary>A building of each of several Factions, and a Station between them.</summary>
    private static readonly string[][] _roofs =
    [
        ["hq", "tusk_hall", "fighting_ring", "royal_yard"],
        ["robot_factory", "house", "wood_station", "barracks", "hide_tent"],
        ["metal_factory", "ice_station", "forge", "depot", "smelter", "hex_hive"],
    ];

    /// <summary>Has the next match scene play Long Combined there.</summary>
    public static void ChooseMatch(string shotId)
    {
        MatchSettings settings = PresetLibrary.BuiltIn.ApplyMode(MatchSettings.Default with { Environment = new DefinitionId("long_frost"), MapSeed = MapSeed }, LongCombinedStaging.Mode);
        settings = settings with { Factions = [new DefinitionId("elarans"), new DefinitionId("clankers")] };
        if (shotId == RoofsShot)
        {
            settings = settings with
            {
                Format = MatchFormat.FreeForAllFour,
                Seats = MatchSeats.Of(SeatOccupant.Host, SeatOccupant.Bot, SeatOccupant.Bot, SeatOccupant.Bot),
                Factions = [.. settings.Factions, new DefinitionId("gorrakai"), new DefinitionId("combhold")],
            };
        }

        SceneRoutes.EventSeed = 3;
        LongCombinedStaging.Play(settings);
    }

    /// <summary>Stages <paramref name="shotId"/> in <paramref name="arena"/> and returns the point to look at.</summary>
    public static Vector3 Stage(ArenaBuildResult arena, string shotId)
    {
        MatchController match = arena.MatchController;
        Vector3 hq = arena.PlayerHq.GlobalPosition;
        if (shotId != HudShot && !arena.FogOfWar.IsFullMapRevealEnabled)
        {
            arena.FogOfWar.ToggleFullMapReveal();
        }

        (Vector3 at, float distance) = shotId switch
        {
            BaseShot or OmenShot or StormShot or HudShot => (StageBase(arena), 44f),
            NearShot => (StageSpring(arena), 24f),
            EdgeShot => (EdgeOfSnow(match), 34f),
            IceShot or IceStormShot => (StageIce(match, hq), 24f),
            RoofsShot => (StageRoofs(match), 34f),
            ColdShot or ColdStormShot => (StageCold(match), 34f),
            GladeShot => (GladeStaging.AddNearCyan(match, new("star_floor"), new("old_wall")).Position.ToGodot(), 30f),
            RockfallShot => (GladeStaging.AddNearCyan(match, new("stuck_merchant"), new("rockfall")).Position.ToGodot(), 30f),
            CircleShot => (match.LastView!.Events!.Grounds.MinBy(ground => ground.Position.ToGodot().DistanceTo(hq))!.Position.ToGodot(), 30f),
            _ => (Vector3.Zero, 44f),
        };

        match.RunTicks(2);
        if (shotId is OmenShot or StormShot or IceStormShot or ColdStormShot)
        {
            MatchStaging.SetWeather(match, shotId == OmenShot ? WeatherPhase.Omen : WeatherPhase.Storm, 40f, number: 4);
        }

        RtsCameraController camera = arena.CameraController;
        camera.ApplyZoomDelta((camera.CurrentZoomDistance - distance) / ZoomStep);
        return at;
    }

    /// <summary>Brings the light and the air up to date, and hides the HUD where the shot isn't of it.</summary>
    public static void Settle(NavSceneRoot nav, string shotId)
    {
        nav.StormWeather!.Advance(SettleSeconds);
        nav.Hud!.Visible = shotId == HudShot;
        if (shotId == MapShot)
        {
            WorldLookStaging.LookFromHighUp(nav);
        }
    }

    private static Vector3 StageBase(ArenaBuildResult arena)
    {
        MatchController match = arena.MatchController;
        Vector3 hq = arena.PlayerHq.GlobalPosition;
        Room room = new(arena);
        foreach ((string building, float x, float z) in _base)
        {
            DefinitionId type = new(building);
            if (room.Near(hq + new Vector3(x, 0f, z), match.Config.GetBuildingFootprint(type)) is not Vector3 at)
            {
                continue;
            }

            EntityId added = MatchStaging.AddFinished(match, SideId.Cyan, type, at);
            if (type == _hearth)
            {
                MatchStaging.AddGoods(match, added, StoreRole.InTray, [new GoodAmount(_coal, 10)]);
            }
            else if (building.EndsWith("_station", StringComparison.Ordinal))
            {
                MatchStaging.AddGoods(match, added, StoreRole.OutTray, [new GoodAmount(new DefinitionId(building[..^"_station".Length]), 12)]);
            }
        }

        foreach ((string unit, float x, float z) in _people)
        {
            MatchStaging.SpawnUnit(match, SideId.Cyan, new DefinitionId(unit), hq + new Vector3(x, 0f, z));
        }

        match.RunTicks(3 * TickRate.TicksPerSecond);
        return hq + new Vector3(0f, 0f, -1f);
    }

    /// <summary>The hot spring with a pond and pines nearest to it.</summary>
    private static Vector3 StageSpring(ArenaBuildResult arena)
    {
        MatchController match = arena.MatchController;
        MapTerrain terrain = match.Map!.Terrain;
        Vector3[] water = [.. Enumerable.Range(0, terrain.CellCount).Where(terrain.IsWater).Select(cell => terrain.CellCenter(cell).ToGodot())];
        Vector3[] pines = [.. PiecesOf(match, "snow_pines")];
        (Vector3 spring, Vector3 pond) = PiecesOf(match, "spring_pool").Select(at => (at, water.MinBy(at.DistanceSquaredTo))).MinBy(pair => pair.at.DistanceTo(pair.Item2) + pines.Min(pair.at.DistanceTo));
        Vector3 between = spring.Lerp(pond, 0.5f);
        for (int i = 0; i < 4; i++)
        {
            MatchStaging.SpawnUnit(match, SideId.Cyan, new DefinitionId(i < 2 ? "human_worker" : "guard"), between + new Vector3((i * 1.3f) - 2f, 0f, 1.5f));
        }

        return between;
    }

    private static IEnumerable<Vector3> PiecesOf(MatchController match, string fill) =>
        match.Simulation!.Deposits.Where(deposit => deposit.Fill?.Id == new DefinitionId(fill)).Select(deposit => deposit.Position.ToGodot());

    /// <summary>The place on a side of the Map where the most snow lies.</summary>
    private static Vector3 EdgeOfSnow(MatchController match)
    {
        Vector2 half = match.MapSize * 0.5f;
        Vector3[] snow = [.. PiecesOf(match, "snow")];
        IEnumerable<Vector3> places = Enumerable.Range(-8, 17).SelectMany(i => new[] { new Vector3(half.X * i / 10f, 0f, half.Y), new Vector3(half.X, 0f, half.Y * i / 10f) });
        return places.MaxBy(at => snow.Count(piece => piece.DistanceTo(at) < 14f) - (2 * Math.Abs(snow.Count(piece => piece.DistanceTo(at) < 7f) - 10)));
    }

    /// <summary>Gathered Ice wherever it can lie: on the ground before a Station, in a Depot and in the hands of Workers, among buildings of Cyan.</summary>
    private static Vector3 StageIce(MatchController match, Vector3 hq)
    {
        Vector3 spot = Cleared(match, hq, 12f);
        EntityId station = MatchStaging.AddFinished(match, SideId.Cyan, new DefinitionId("ice_station"), spot + new Vector3(-6f, 0f, 0f));
        MatchStaging.AddGoods(match, station, StoreRole.OutTray, [new GoodAmount(_ice, 20)]);
        EntityId melter = MatchStaging.AddFinished(match, SideId.Cyan, new DefinitionId("ice_melter"), spot);
        MatchStaging.AddGoods(match, melter, StoreRole.InTray, [new GoodAmount(_ice, 12)]);
        EntityId store = MatchStaging.AddFinished(match, SideId.Cyan, new DefinitionId("depot"), spot + new Vector3(7f, 0f, 0f));
        MatchStaging.AddGoods(match, store, StoreRole.Depot, [new GoodAmount(_ice, 60)]);
        MatchStaging.AddFinished(match, SideId.Cyan, _house, spot + new Vector3(-3f, 0f, -7f));
        MatchStaging.AddFinished(match, SideId.Cyan, new DefinitionId("robot_factory"), spot + new Vector3(4f, 0f, -7f));
        match.Simulation!.AddDeposit(_ice, (spot + new Vector3(-9f, 0f, 5f)).ToNumerics(), 200);
        foreach (float x in new[] { -3f, -1f, 1f, 3f })
        {
            EntityId worker = MatchStaging.SpawnUnit(match, SideId.Cyan, UnitIds.Worker, spot + new Vector3(x, 0f, 5f));
            if (x < 2f && match.TryGetUnit(worker, out Entities.Units.Unit? unit))
            {
                MatchStaging.SetCargo(unit, _ice, unit.Worker!.CarryCapacity);
            }
        }

        return spot + new Vector3(0f, 0f, -1f);
    }

    private static Vector3 StageRoofs(MatchController match)
    {
        Vector3 spot = Cleared(match, Vector3.Zero, 17f);
        for (int row = 0; row < _roofs.Length; row++)
        {
            float width = 0f;
            float all = _roofs[row].Sum(WidthOf);
            foreach (string building in _roofs[row])
            {
                float own = WidthOf(building);
                MatchStaging.AddFinished(match, row % 2 == 0 ? SideId.Cyan : SideId.Orange, new DefinitionId(building), spot + new Vector3((all * -0.5f) + width + (own * 0.5f), 0f, (row * 7.5f) - 7.5f));
                width += own;
            }
        }

        return spot;

        float WidthOf(string building) => match.Config.GetBuildingFootprint(new DefinitionId(building)).X + 2f;
    }

    /// <summary>Sawmills with a crew and a house round a Hearth that burns, round one that burns low in a Storm, and with no fire at all, where one has frozen shut and the other is only cold yet.</summary>
    private static Vector3 StageCold(MatchController match)
    {
        Vector3 spot = Cleared(match, Vector3.Zero, 20f);
        AddSawmill(13f, 4f);
        MatchStaging.AddFinished(match, SideId.Cyan, _house, spot + new Vector3(13f, 0f, -3f));
        foreach ((float x, bool isLow) in new[] { (-12f, false), (1f, true) })
        {
            EntityId hearth = MatchStaging.AddFinished(match, SideId.Cyan, _hearth, spot + new Vector3(x, 0f, 0f));
            MatchStaging.AddGoods(match, hearth, StoreRole.InTray, [new GoodAmount(_coal, 15)]);
            MatchStaging.AddFinished(match, SideId.Cyan, _house, spot + new Vector3(x - 1f, 0f, -5f));
            AddSawmill(x + 1f, 5f);
            match.Submit(MatchOrder.SetHearth(SideId.Cyan, hearth, burnsDouble: !isLow));
        }

        match.RunTicks(72 * TickRate.TicksPerSecond);
        MatchStaging.AddGoods(match, AddSawmill(13f, 12f), StoreRole.InTray, [new GoodAmount(new DefinitionId("wood"), 10)]);
        match.RunTicks(8 * TickRate.TicksPerSecond);
        return spot + new Vector3(0f, 0f, 1f);

        EntityId AddSawmill(float x, float z)
        {
            Vector3 at = spot + new Vector3(x, 0f, z);
            EntityId mill = MatchStaging.AddFinished(match, SideId.Cyan, new DefinitionId("sawmill"), at);
            EntityId worker = MatchStaging.SpawnUnit(match, SideId.Cyan, new DefinitionId("human_worker"), at + new Vector3(0f, 0f, 3f));
            match.Submit(MatchOrder.ForUnits(MatchOrderKind.Crew, SideId.Cyan, [worker], mill));
            return mill;
        }
    }

    /// <summary>A place near <paramref name="wish"/> with no Deposit, pond, Glade or Obstacle, and without the snow that lay there.</summary>
    private static Vector3 Cleared(MatchController match, Vector3 wish, float reach)
    {
        MapTerrain terrain = match.Map!.Terrain;
        Vector2 half = (match.MapSize * 0.5f) - (Vector2.One * (reach + 2f));
        List<Vector3> taken =
        [
            .. Enumerable.Range(0, terrain.CellCount).Where(cell => terrain.IsWater(cell) || !terrain.IsWalkable(cell)).Select(cell => terrain.CellCenter(cell).ToGodot()),
            .. match.LastView!.Glades!.All.SelectMany(glade => Ring(glade.Position.ToGodot(), 6f)),
            .. match.LastView.Events!.Grounds.SelectMany(ground => Ring(ground.Position.ToGodot(), 4f)),
            .. match.Simulation!.Buildings.SelectMany(building => Ring(building.Position.ToGodot(), 3f)),
            .. match.Simulation.Deposits.Where(deposit => deposit.Fill == null).Select(deposit => deposit.Position.ToGodot()),
        ];
        float step = 4f;
        Vector3 best = Enumerable.Range(0, 1024).Select(i => new Vector3(((i % 32) - 16) * step, 0f, ((i / 32) - 16) * step)).Where(at => Mathf.Abs(at.X) < half.X && Mathf.Abs(at.Z) < half.Y)
            .MinBy(at => (taken.Count(place => Mathf.Max(Mathf.Abs(place.X - at.X), Mathf.Abs(place.Z - at.Z) * 1.3f) < reach) * 20f) + at.DistanceTo(wish));
        MatchStaging.ClearGround(match, best, reach * 0.8f);
        return best;

        static IEnumerable<Vector3> Ring(Vector3 middle, float radius) => Enumerable.Range(0, 8).Select(i => middle + (Vector3.Right.Rotated(Vector3.Up, i * Mathf.Tau / 8f) * radius)).Append(middle);
    }

    /// <summary>Where nothing stands yet.</summary>
    private sealed class Room(ArenaBuildResult arena)
    {
        private readonly List<Rect2> _taken =
        [
            Around(arena.PlayerHq.GlobalPosition, arena.PlayerHq.FootprintSize),
            .. arena.MatchController.Simulation!.Deposits.Select(deposit => Around(deposit.Position.ToGodot(), new Vector2(deposit.Footprint.X, deposit.Footprint.Y).Max(Vector2.One * 1.6f))),
        ];

        /// <summary>The free place for so large a building nearest to <paramref name="wish"/>; null when there is none near.</summary>
        public Vector3? Near(Vector3 wish, Vector2 size)
        {
            MapTerrain terrain = arena.Map.Terrain;
            for (float far = 0f; far < 14f; far++)
            {
                for (int turn = 0; turn < 16; turn++)
                {
                    Vector3 at = (wish + (Vector3.Right.Rotated(Vector3.Up, turn * Mathf.Tau / 16f) * far)).Round();
                    Rect2 ground = Around(at, size + (Vector2.One * 1.2f));
                    if (_taken.TrueForAll(other => !other.Intersects(ground)) && terrain.TryWorldToCell(at.ToNumerics(), out int x, out int z) && !terrain.IsWater(terrain.Index(x, z)))
                    {
                        _taken.Add(ground);
                        return at;
                    }
                }
            }

            return null;
        }

        private static Rect2 Around(Vector3 middle, Vector2 size) => new(new Vector2(middle.X, middle.Z) - (size * 0.5f), size);
    }
}

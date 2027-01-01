using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using NexusClash.App;
using NexusClash.Entities.Units;
using NexusClash.Match;
using NexusClash.Player;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.MapGeneration;
using NexusClash.Simulation.Matches;
using NexusClash.Ui.Hud;
using NexusClash.World;

namespace NexusClash.Tools;

/// <summary>
/// Stages the land itself for the parity screenshot set (see <see cref="ParityShotStaging"/>): the corner of a world with an HQ, its Units, Deposits and the
/// edge of the Map, from two heights, without the HUD and once with it, and whole Maps from high up, one for each built-in Map preset and Match mode. The Map, the spot and the Units are
/// the same in every run, so that a look can be compared with another.
/// </summary>
internal static class WorldLookStaging
{
    /// <summary>What the names of its shots begin with. The world follows, then the view.</summary>
    public const string ShotPrefix = "hud_world_";

    private const int MapSeed = 86;
    private const int WholeMapSeed = 309841;
    private const int LargestSide = 192;

    /// <summary>A Map with trees two levels up.</summary>
    private const int HighTreesMapSeed = 108;

    /// <summary>How many metres one notch of the wheel moves the camera.</summary>
    private const float ZoomStep = 3f;

    /// <summary>How far down the camera over a whole Map looks, in radians.</summary>
    private const float HighPitch = 1.15f;

    private static readonly string[] _worlds = ["forest_world", "mineral_planet", "long_frost"];

    /// <summary>The views of a corner of a world.</summary>
    private static readonly Dictionary<string, View> _corners = new()
    {
        ["near"] = new(23f, spot => spot.Middle.Lerp(spot.Edge, 0.2f) - (spot.Aside * 2.5f)),
        ["far"] = new(44f, spot => spot.Middle.Lerp(spot.Edge, 0.35f)),
        ["edge"] = new(30f, spot => spot.Edge),
        ["play"] = new(30f, spot => spot.Middle) { IsRevealed = false, HasHud = true },
        ["spent"] = new(30f, spot => spot.Middle) { IsRevealed = false, Prepare = UseUp },
        ["cliffs"] = new(44f, spot => spot.Middle * 0.6f) { ElevationLevels = 2 },
        ["high"] = new(30f, spot => spot.Middle) { IsRevealed = false, HasUnits = false, MapSeed = HighTreesMapSeed, ElevationLevels = 3, ElevationCoverage = 50, PrefersHighGround = true, MiddleOf = HighestTrees },
        ["crystal"] = new(30f, spot => spot.Middle) { MiddleOf = CrystalByTheEdge },
    };

    /// <summary>The shots of a whole Map: its Map preset, Match mode and Format.</summary>
    private static readonly Dictionary<string, (string Preset, string Mode, MatchFormat Format)> _maps = new()
    {
        ["map"] = ("Standard", "short_combat", MatchFormat.OneVsOne),
        ["open_field_map"] = ("Open field", "short_combat", MatchFormat.TwoVsTwo),
        ["highlands_map"] = ("Highlands", "short_combat", MatchFormat.OneVsOne),
        ["maze_map"] = ("Maze", "short_combat", MatchFormat.FreeForAllThree),
        ["economy_map"] = ("Standard", "short_economy", MatchFormat.OneVsOne),
        ["long_map"] = ("Highlands", "long_combined", MatchFormat.FreeForAllFour),
    };

    /// <summary>Every world from every view.</summary>
    public static readonly string[] Shots = [.. _worlds.SelectMany(world => _corners.Keys.Concat(_maps.Keys).Select(view => $"{ShotPrefix}{world}_{view}"))];

    /// <summary>Where the camera can look in a corner of a world.</summary>
    /// <param name="Middle">The HQ, or what a view has in its place.</param>
    /// <param name="Edge">The middle of the nearest side of the Map, seen from there.</param>
    /// <param name="Aside">Along that side.</param>
    private readonly record struct Spot(Vector3 Middle, Vector3 Edge, Vector3 Aside);

    /// <summary>How a corner of a world is staged and seen.</summary>
    /// <param name="Distance">How far away the camera is, in metres.</param>
    /// <param name="Target">What it looks at.</param>
    private sealed record View(float Distance, Func<Spot, Vector3> Target)
    {
        public int MapSeed { get; init; } = WorldLookStaging.MapSeed;
        public int ElevationLevels { get; init; }
        public int ElevationCoverage { get; init; } = 35;
        public bool PrefersHighGround { get; init; }
        public bool IsRevealed { get; init; } = true;
        public bool HasUnits { get; init; } = true;
        public bool HasHud { get; init; }

        /// <summary>What it is of, when that isn't the HQ at the place it is given.</summary>
        public Func<ArenaBuildResult, Vector3, Vector3>? MiddleOf { get; init; }

        /// <summary>What happens in the match before it is seen.</summary>
        public Action<MatchController>? Prepare { get; init; }
    }

    /// <summary>Has the next match scene play in the world <paramref name="shotId"/> names.</summary>
    public static void ChooseMatch(string shotId)
    {
        (string world, string view) = PartsOf(shotId);
        MatchSettings settings = MatchSettings.Default with { Environment = new DefinitionId(world) };
        if (_maps.TryGetValue(view, out (string Preset, string Mode, MatchFormat Format) whole))
        {
            settings = PresetLibrary.BuiltIn.ApplyMapPreset(settings with { Format = whole.Format, Seats = MatchSeats.DefaultFor(whole.Format), MapSeed = WholeMapSeed }, whole.Preset);
            settings = PresetLibrary.BuiltIn.ApplyMode(settings, new DefinitionId(whole.Mode));
            MapSettings map = settings.Fit(settings.Map);
            // The largest Map there is, for the match that has room for it.
            SceneRoutes.UseMatchSettings(settings with { Map = whole.Mode == "long_combined" ? settings.Fit(map with { Width = LargestSide, Depth = LargestSide }) : map });
            return;
        }

        View corner = _corners[view];
        SceneRoutes.UseMatchSettings(settings with
        {
            MapSeed = corner.MapSeed,
            Map = settings.Fit(settings.Map) with
            {
                ObstacleDensity = 80,
                ElevationLevels = corner.ElevationLevels,
                ElevationCoverage = corner.ElevationCoverage,
                PreferHighGround = corner.PrefersHighGround,
            },
        });
    }

    /// <summary>Stages <paramref name="shotId"/> in <paramref name="arena"/> and returns the point to look at.</summary>
    public static Vector3 Stage(ArenaBuildResult arena, string shotId)
    {
        MatchController match = arena.MatchController;
        if (!_corners.TryGetValue(PartsOf(shotId).View, out View? view))
        {
            Reveal(arena);
            return Vector3.Zero;
        }

        MatchStaging.SetGoods(match, SideId.Cyan, StagedGoods.Of(300, 220, 40, 60, 80));
        Vector3 hq = arena.PlayerHq.GlobalPosition;
        Vector3 middle = view.MiddleOf?.Invoke(arena, hq) ?? hq;
        Vector2 half = match.MapSize * 0.5f;
        bool alongX = half.X - Mathf.Abs(middle.X) < half.Y - Mathf.Abs(middle.Z);
        Vector3 outwards = alongX ? new Vector3(Mathf.Sign(middle.X), 0f, 0f) : new Vector3(0f, 0f, Mathf.Sign(middle.Z));
        Vector3 aside = new(outwards.Z, 0f, -outwards.X);
        Vector3 edge = alongX ? new Vector3(half.X * outwards.X, 0f, middle.Z) : new Vector3(middle.X, 0f, half.Y * outwards.Z);
        if (view.HasUnits)
        {
            for (int i = 0; i < 4; i++)
            {
                match.SpawnUnit(SideId.Cyan, i < 3 ? UnitIds.CombatRobot : UnitIds.Worker, middle + (outwards * (4.5f + (i % 2))) + (aside * ((i * 1.6f) - 2f)));
            }

            match.SpawnUnit(SideId.Orange, UnitIds.CombatRobot, middle + (outwards * 8f) + (aside * 3f));
        }

        match.RunTicks(2);
        view.Prepare?.Invoke(match);
        if (view.IsRevealed)
        {
            Reveal(arena);
        }

        // Towards the edge and a little along it, so that both the land beyond and its line show.
        Vector3 towards = (outwards + (aside * 0.45f)).Normalized();
        float heading = Mathf.RadToDeg(Mathf.Atan2(towards.X, towards.Z));
        RtsCameraController camera = arena.CameraController;
        camera.ApplyRotationDelta(heading - camera.HeadingDegrees);
        camera.ApplyZoomDelta((camera.CurrentZoomDistance - view.Distance) / ZoomStep);
        return view.Target(new Spot(middle, edge, aside));
    }

    private static void Reveal(ArenaBuildResult arena)
    {
        if (!arena.FogOfWar.IsFullMapRevealEnabled)
        {
            arena.FogOfWar.ToggleFullMapReveal();
        }
    }

    /// <summary>Nobody's base: a Crystal Deposit near the edge, where the land beyond shows too.</summary>
    private static Vector3 CrystalByTheEdge(ArenaBuildResult arena, Vector3 hq)
    {
        Vector2 half = arena.MatchController.MapSize * 0.5f;
        return DepositsOf(arena, StagedGoods.Crystal).MaxBy(at => Mathf.Max(Mathf.Abs(at.X) - half.X, Mathf.Abs(at.Z) - half.Y));
    }

    /// <summary>Trees on the highest ground that has any, where the player has been but sees nothing now: all of them has to lie under the Fog of war.</summary>
    private static Vector3 HighestTrees(ArenaBuildResult arena, Vector3 hq)
    {
        arena.FogOfWar.ExploreWholeMap();
        return DepositsOf(arena, StagedGoods.Wood).OrderByDescending(at => Mathf.Round(at.Y)).ThenByDescending(at => at.DistanceTo(hq)).First();
    }

    private static IEnumerable<Vector3> DepositsOf(ArenaBuildResult arena, DefinitionId good) =>
        arena.MatchController.Simulation!.Deposits.Where(deposit => deposit.Good == good).Select(deposit => deposit.Position.ToGodot());

    /// <summary>Uses up every other Deposit, in sight and out of it, where nothing may show.</summary>
    private static void UseUp(MatchController match)
    {
        foreach (DepositState deposit in match.Simulation!.Deposits.Where((_, i) => i % 2 == 0).ToArray())
        {
            match.Simulation.ExtractFromDeposit(deposit.Id, deposit.MaxYield);
        }

        match.RunTicks(2);
    }

    /// <summary>Selects somebody for the shot with the HUD and hides it in the others.</summary>
    public static void Settle(NavSceneRoot scene, string shotId)
    {
        ArenaHudController hud = scene.Hud!;
        if (!_corners.TryGetValue(PartsOf(shotId).View, out View? view))
        {
            hud.Visible = false;
            LookFromHighUp(scene);
            return;
        }

        if (!view.HasHud)
        {
            hud.Visible = false;
            return;
        }

        foreach (Unit unit in scene.Arena!.MatchController.GetUnits(SideId.Cyan))
        {
            scene.Arena.PlayerInput.Selection.AddUnits([unit]);
        }
    }

    /// <summary>Shows the whole Map from higher up than a player gets.</summary>
    public static void LookFromHighUp(NavSceneRoot scene)
    {
        ArenaEnvironmentResult light = scene.Arena!.Environment;
        Vector2 size = scene.Arena.MatchController.MapSize;
        float distance = Mathf.Max(size.X * 0.62f, size.Y) * 2.15f;
        light.VignetteLayer.Visible = false;
        light.DirectionalLight.DirectionalShadowMaxDistance = distance * 1.6f;
        Camera3D high = new() { Fov = 30f, Far = distance * 3f };
        scene.AddChild(high);
        high.LookAtFromPosition(new Vector3(0f, Mathf.Sin(HighPitch), Mathf.Cos(HighPitch)) * distance, Vector3.Zero);
        high.MakeCurrent();
    }

    /// <summary>The world and the view that <paramref name="shotId"/> names.</summary>
    private static (string World, string View) PartsOf(string shotId)
    {
        string name = shotId[ShotPrefix.Length..];
        string world = _worlds.First(world => name.StartsWith(world, StringComparison.Ordinal));
        return (world, name[(world.Length + 1)..]);
    }
}

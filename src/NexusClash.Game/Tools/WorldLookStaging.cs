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

    /// <summary>How far down the camera over a whole Map looks, in radians.</summary>
    private const float HighPitch = 1.15f;

    private static readonly string[] _worlds = ["forest_world", "mineral_planet"];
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

    private static readonly string[] _views = ["near", "far", "edge", "play", "spent", "cliffs", "high", "crystal", .. _maps.Keys];

    /// <summary>Every world from every view.</summary>
    public static readonly string[] Shots = [.. _worlds.SelectMany(world => _views.Select(view => $"{ShotPrefix}{world}_{view}"))];

    /// <summary>Has the next match scene play in the world <paramref name="shotId"/> names.</summary>
    public static void ChooseMatch(string shotId)
    {
        string world = _worlds.First(name => shotId.Contains(name, StringComparison.Ordinal));
        MatchSettings settings = MatchSettings.Default with { Environment = new DefinitionId(world), MapSeed = MapSeed };
        if (MapOf(shotId) is { } whole)
        {
            settings = PresetLibrary.BuiltIn.ApplyMapPreset(settings with { Format = whole.Format, Seats = MatchSeats.DefaultFor(whole.Format), MapSeed = WholeMapSeed }, whole.Preset);
            settings = PresetLibrary.BuiltIn.ApplyMode(settings, new DefinitionId(whole.Mode));
            MapSettings map = settings.Fit(settings.Map);
            // The largest Map there is, for the match that has room for it.
            SceneRoutes.UseMatchSettings(settings with { Map = whole.Mode == "long_combined" ? settings.Fit(map with { Width = LargestSide, Depth = LargestSide }) : map });
            return;
        }

        SceneRoutes.UseMatchSettings(settings with
        {
            Map = settings.Fit(settings.Map) with { ObstacleDensity = 80, ElevationLevels = IsOf(shotId, "high") ? 3 : IsOf(shotId, "cliffs") ? 2 : 0, ElevationCoverage = 35 },
        });
    }

    /// <summary>Stages <paramref name="shotId"/> in <paramref name="arena"/> and returns the point to look at.</summary>
    public static Vector3 Stage(ArenaBuildResult arena, string shotId)
    {
        MatchController match = arena.MatchController;
        if (MapOf(shotId) != null)
        {
            if (!arena.FogOfWar.IsFullMapRevealEnabled)
            {
                arena.FogOfWar.ToggleFullMapReveal();
            }

            return Vector3.Zero;
        }

        Vector3 hq = arena.PlayerHq.GlobalPosition;
        MatchStaging.SetGoods(match, SideId.Cyan, StagedGoods.Of(300, 220, 40, 60, 80));
        if (IsOf(shotId, "crystal"))
        {
            // Nobody's base: a Crystal Deposit near the edge, where the land beyond shows too.
            hq = match.Simulation!.Deposits.Where(deposit => deposit.Good == StagedGoods.Crystal).Select(deposit => deposit.Position.ToGodot())
                .MaxBy(at => Mathf.Max(Mathf.Abs(at.X) - (match.MapSize.X * 0.5f), Mathf.Abs(at.Z) - (match.MapSize.Y * 0.5f)));
        }

        if (IsOf(shotId, "high"))
        {
            // Trees on the highest ground, which the player has been to but doesn't see now: all of them has to lie under the Fog.
            arena.FogOfWar.ExploreWholeMap();
            hq = match.Simulation!.Deposits.Where(deposit => deposit.Good == StagedGoods.Wood).Select(deposit => deposit.Position.ToGodot()).OrderByDescending(at => Mathf.Round(at.Y)).ThenByDescending(at => at.DistanceTo(hq)).First();
        }

        // The middle of the nearest side of the Map, seen from the HQ.
        Vector2 half = match.MapSize * 0.5f;
        bool alongX = half.X - Mathf.Abs(hq.X) < half.Y - Mathf.Abs(hq.Z);
        Vector3 outwards = alongX ? new Vector3(Mathf.Sign(hq.X), 0f, 0f) : new Vector3(0f, 0f, Mathf.Sign(hq.Z));
        Vector3 aside = new(outwards.Z, 0f, -outwards.X);
        Vector3 edge = alongX ? new Vector3(half.X * outwards.X, 0f, hq.Z) : new Vector3(hq.X, 0f, half.Y * outwards.Z);
        for (int i = 0; i < 4 && !IsOf(shotId, "high"); i++)
        {
            match.SpawnUnit(SideId.Cyan, i < 3 ? UnitIds.CombatRobot : UnitIds.Worker, hq + (outwards * (4.5f + (i % 2))) + (aside * ((i * 1.6f) - 2f)));
        }

        if (!IsOf(shotId, "high"))
        {
            match.SpawnUnit(SideId.Orange, UnitIds.CombatRobot, hq + (outwards * 8f) + (aside * 3f));
        }

        match.RunTicks(2);
        if (IsOf(shotId, "spent"))
        {
            UseUp(match);
        }

        if (!arena.FogOfWar.IsFullMapRevealEnabled && !IsOf(shotId, "play") && !IsOf(shotId, "spent") && !IsOf(shotId, "high"))
        {
            arena.FogOfWar.ToggleFullMapReveal();
        }

        // Towards the edge and a little along it, so that both the land beyond and its line show.
        Vector3 towards = (outwards + (aside * 0.45f)).Normalized();
        float heading = Mathf.RadToDeg(Mathf.Atan2(towards.X, towards.Z));
        RtsCameraController camera = arena.CameraController;
        camera.ApplyRotationDelta(heading - camera.HeadingDegrees);
        float distance = IsOf(shotId, "near") ? 23f : IsOf(shotId, "far") || IsOf(shotId, "cliffs") ? 44f : 30f;
        camera.ApplyZoomDelta((camera.CurrentZoomDistance - distance) / ZoomStep);
        return IsOf(shotId, "near") ? hq.Lerp(edge, 0.2f) - (aside * 2.5f) : IsOf(shotId, "far") ? hq.Lerp(edge, 0.35f) : IsOf(shotId, "edge") ? edge : IsOf(shotId, "cliffs") ? hq * 0.6f : hq;
    }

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
        if (MapOf(shotId) != null)
        {
            hud.Visible = false;
            LookFromHighUp(scene);
            return;
        }

        if (!IsOf(shotId, "play"))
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
    private static void LookFromHighUp(NavSceneRoot scene)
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

    private static (string Preset, string Mode, MatchFormat Format)? MapOf(string shotId) =>
        _worlds.Select(world => _maps.TryGetValue(shotId.Replace($"{ShotPrefix}{world}_", string.Empty, StringComparison.Ordinal), out (string, string, MatchFormat) whole) ? whole : ((string, string, MatchFormat)?)null).FirstOrDefault(whole => whole != null);

    // How many metres one notch of the wheel moves the camera.
    private const float ZoomStep = 3f;

    private static bool IsOf(string shotId, string view) => shotId.EndsWith($"_{view}", StringComparison.Ordinal);
}

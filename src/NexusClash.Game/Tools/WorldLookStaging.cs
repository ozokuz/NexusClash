using System;
using System.Linq;
using Godot;
using NexusClash.App;
using NexusClash.Entities.Units;
using NexusClash.Match;
using NexusClash.Player;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Ui.Hud;
using NexusClash.World;

namespace NexusClash.Tools;

/// <summary>
/// Stages the land itself for the parity screenshot set (see <see cref="ParityShotStaging"/>): the corner of a world with an HQ, its Units, Deposits and the
/// edge of the Map, from two heights, without the HUD and once with it. The Map, the spot and the Units are the same in every run, so that a look can be compared with another.
/// </summary>
internal static class WorldLookStaging
{
    /// <summary>What the names of its shots begin with. The world follows, then the view.</summary>
    public const string ShotPrefix = "hud_world_";

    private const int MapSeed = 86;

    private static readonly string[] _worlds = ["forest_world", "mineral_planet"];
    private static readonly string[] _views = ["near", "far", "edge", "play", "cliffs"];

    /// <summary>Every world from every view.</summary>
    public static readonly string[] Shots = [.. _worlds.SelectMany(world => _views.Select(view => $"{ShotPrefix}{world}_{view}"))];

    /// <summary>Has the next match scene play in the world <paramref name="shotId"/> names.</summary>
    public static void ChooseMatch(string shotId)
    {
        string world = _worlds.First(name => shotId.Contains(name, StringComparison.Ordinal));
        MatchSettings settings = MatchSettings.Default with { Environment = new DefinitionId(world), MapSeed = MapSeed };
        SceneRoutes.UseMatchSettings(settings with
        {
            Map = settings.Fit(settings.Map) with { ObstacleDensity = 80, ElevationLevels = IsOf(shotId, "cliffs") ? 2 : 0, ElevationCoverage = 35 },
        });
    }

    /// <summary>Stages <paramref name="shotId"/> in <paramref name="arena"/> and returns the point to look at.</summary>
    public static Vector3 Stage(ArenaBuildResult arena, string shotId)
    {
        MatchController match = arena.MatchController;
        Vector3 hq = arena.PlayerHq.GlobalPosition;
        MatchStaging.SetGoods(match, SideId.Cyan, StagedGoods.Of(300, 220, 40, 60, 80));

        // The middle of the nearest side of the Map, seen from the HQ.
        Vector2 half = match.MapSize * 0.5f;
        bool alongX = half.X - Mathf.Abs(hq.X) < half.Y - Mathf.Abs(hq.Z);
        Vector3 outwards = alongX ? new Vector3(Mathf.Sign(hq.X), 0f, 0f) : new Vector3(0f, 0f, Mathf.Sign(hq.Z));
        Vector3 aside = new(outwards.Z, 0f, -outwards.X);
        Vector3 edge = alongX ? new Vector3(half.X * outwards.X, 0f, hq.Z) : new Vector3(hq.X, 0f, half.Y * outwards.Z);
        for (int i = 0; i < 4; i++)
        {
            match.SpawnUnit(SideId.Cyan, i < 3 ? UnitIds.CombatRobot : UnitIds.Worker, hq + (outwards * (4.5f + (i % 2))) + (aside * ((i * 1.6f) - 2f)));
        }

        match.SpawnUnit(SideId.Orange, UnitIds.CombatRobot, hq + (outwards * 8f) + (aside * 3f));
        match.RunTicks(2);
        if (!arena.FogOfWar.IsFullMapRevealEnabled && !IsOf(shotId, "play"))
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

    /// <summary>Selects somebody for the shot with the HUD and hides it in the others.</summary>
    public static void Settle(NavSceneRoot scene, string shotId)
    {
        ArenaHudController hud = scene.Hud!;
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

    // How many metres one notch of the wheel moves the camera.
    private const float ZoomStep = 3f;

    private static bool IsOf(string shotId, string view) => shotId.EndsWith($"_{view}", StringComparison.Ordinal);
}

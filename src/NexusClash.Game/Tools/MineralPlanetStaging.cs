using System.Linq;
using Godot;
using NexusClash.App;
using NexusClash.Entities.Buildings;
using NexusClash.Entities.Units;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Orders;
using NexusClash.Systems.Construction;
using NexusClash.Ui.Screens.Title;
using NexusClash.World;

namespace NexusClash.Tools;

/// <summary>Stages Match setup and matches on the Mineral Planet, for the parity screenshot set (see <see cref="ParityShotStaging"/>).</summary>
internal static class MineralPlanetStaging
{
    /// <summary>What the names of its match shots begin with.</summary>
    public const string ShotPrefix = "hud_mineral_planet_";

    public const string SetupShot = "screen_match_setup_mineral_planet";
    public const string BaseShot = ShotPrefix + "base";
    public const string PlaceShot = ShotPrefix + "vent_placing";
    public const string VentShot = ShotPrefix + "vent";
    public const string RocksShot = ShotPrefix + "rocks";

    /// <summary>A selected Worker breaks a rock, which the mouse points at.</summary>
    public const string ClearingShot = ShotPrefix + "clearing";

    /// <summary>Match setup with the most Cluster controls: the Forest World in Long Combined, scrolled down to them.</summary>
    public const string LongSetupShot = "screen_match_setup_long_combined";

    /// <summary>The Map events of such a match.</summary>
    public const string LongEventsShot = "screen_match_setup_long_events";

    private const int MapSeed = 4242;

    private static readonly DefinitionId _world = new("mineral_planet");
    private static readonly DefinitionId _longCombined = new("long_combined");
    private static readonly DefinitionId _water = new("water");
    private static readonly DefinitionId _gas = new("gas");

    /// <summary>Has the next match scene play the Clankers against each other there.</summary>
    public static void ChooseEnvironment()
    {
        MatchSettings settings = MatchSettings.Default with { Environment = _world, MapSeed = MapSeed };
        SceneRoutes.UseMatchSettings(settings with { Map = settings.Fit(settings.Map) with { ObstacleDensity = 40, ElevationLevels = 1, ElevationCoverage = 30 } });
    }

    /// <summary>Opens Match setup in <paramref name="title"/> for <paramref name="shotId"/>.</summary>
    public static void OpenSetup(TitleScreenController title, string shotId)
    {
        title.OpenMatchSetup();
        if (shotId == SetupShot)
        {
            title.MatchSetup.EnvironmentRow.Pick(1);
            return;
        }

        OfferLongCombined(true);
        title.MatchSetup.Open(PresetLibrary.BuiltIn.ApplyMode(MatchSettings.Default, _longCombined));
        if (shotId == LongEventsShot)
        {
            title.MatchSetup.EconomyRows.EventsRow.Button.EmitSignal(BaseButton.SignalName.Pressed);
            OfferLongCombined(false);
        }
    }

    /// <summary>Scrolls the opened setup of <see cref="LongSetupShot"/> down to the last Cluster control.</summary>
    public static void SettleLongSetup(TitleScreenController title)
    {
        Node node = title.MatchSetup.MapControls.ClustersRow(_water);
        while (node is not ScrollContainer)
        {
            node = node.GetParent();
        }

        ((ScrollContainer)node).EnsureControlVisible(title.MatchSetup.MapControls.ClustersRow(_water));
        OfferLongCombined(false);
    }

    /// <summary>The mode isn't offered yet, and Match setup leaves a mode that isn't.</summary>
    private static void OfferLongCombined(bool offered) => MatchConfig.FindMode(_longCombined)!.Offered = offered;

    /// <summary>Stages <paramref name="shotId"/> in <paramref name="arena"/> and returns the point to look at.</summary>
    public static Vector3 Stage(ArenaBuildResult arena, string shotId)
    {
        MatchController match = arena.MatchController;
        Vector3 hq = arena.PlayerHq.GlobalPosition;
        MatchStaging.SetGoods(match, SideId.Cyan, StagedGoods.Of(300, 220, 40, 60, 80));
        switch (shotId)
        {
            case BaseShot:
                Vector3 trees = Nearest(match, StagedGoods.Wood, hq);
                Building? station = ParityUiStaging.PlaceCompleted(match, BuildingIds.WoodStation, trees.MoveToward(hq, 4f));
                ParityUiStaging.PlaceCompleted(match, BuildingIds.MetalFactory, hq + new Vector3(7f, 0f, 1f));
                if (station != null)
                {
                    arena.PlayerInput.IssueAssignWorkerOrderForLocalPlayer(match.GetUnits(SideId.Cyan), station);
                }

                match.RunTicks(12 * TickRate.TicksPerSecond);
                arena.CameraController.ApplyZoomDelta(-3f);
                return hq.Lerp(trees, 0.5f);

            case PlaceShot:
            case VentShot:
                Vector3 vent = Nearest(match, _gas, hq);
                match.SpawnUnit(SideId.Cyan, UnitIds.Worker, vent + new Vector3(5f, 0f, 3f));
                match.RunTicks(2);
                if (shotId == VentShot && ParityUiStaging.PlaceCompleted(match, BuildingIds.MetalFactory, vent) is { } factory)
                {
                    match.RunTicks(2 * TickRate.TicksPerSecond);
                    arena.PlayerInput.Selection.SelectSingleBuilding(factory);
                }

                return vent;

            case ClearingShot:
                Unit worker = match.GetUnits(SideId.Cyan).First();
                Simulation.Matches.DepositState rock = match.Simulation!.Deposits.Where(deposit => deposit.Fill != null).MinBy(deposit => deposit.Position.ToGodot().DistanceTo(hq))!;
                match.Submit(MatchOrder.ForUnits(MatchOrderKind.Clear, SideId.Cyan, [worker.Id], rock.Id), _ => { });
                for (int i = 0; i < 60 && match.LastView!.Deposits.First(deposit => deposit.Id == rock.Id).ClearedPercent < 45; i++)
                {
                    match.RunTicks(TickRate.TicksPerSecond / 2);
                }

                arena.PlayerInput.Selection.SelectSingleUnit(worker);
                arena.CameraController.ApplyZoomDelta(-6f);
                return rock.Position.ToGodot();

            default:
                arena.FogOfWar.ToggleFullMapReveal();
                arena.CameraController.ApplyZoomDelta(-20f);
                return match.Map!.Obstacles.Select(rock => rock.GroundCenter.ToGodot()).MinBy(at => at.DistanceTo(hq.Lerp(Vector3.Zero, 0.4f)));
        }
    }

    /// <summary>Shows what the player reads under the mouse at the rock of <see cref="ClearingShot"/>.</summary>
    public static void Settle(NavSceneRoot nav, string shotId)
    {
        if (shotId == ClearingShot && nav.MatchController.LastView!.Deposits.FirstOrDefault(deposit => deposit.ClearedPercent > 0) is { } rock && nav.GetViewport().GetCamera3D() is Camera3D camera)
        {
            nav.Hud!.SetProcess(false);
            nav.Hud.ShowCursorHint(nav.PlayerInput.DepositHintFor(rock), camera.UnprojectPosition(rock.Position.ToGodot() + Vector3.Up));
        }
    }

    /// <summary>Holds a Metal Factory over the vent nearest <paramref name="arena"/>'s first HQ.</summary>
    public static void HoldOverVent(ArenaBuildResult arena, Camera3D cam)
    {
        Vector3 vent = Nearest(arena.MatchController, _gas, arena.PlayerHq.GlobalPosition);
        BuildingPlacementController placement = arena.PlacementController;
        placement.BeginPlacement(BuildingIds.MetalFactory);
        placement.UpdatePreviewAt(vent, cam.UnprojectPosition(vent));
        placement.SetProcess(false);
    }

    private static Vector3 Nearest(MatchController match, DefinitionId good, Vector3 to) =>
        match.Simulation!.Deposits.Where(deposit => deposit.Good == good).Select(deposit => deposit.Position.ToGodot()).MinBy(at => at.DistanceTo(to));
}

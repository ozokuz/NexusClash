using System.Collections.Generic;
using Godot;
using NexusClash.Data;
using NexusClash.Entities.Buildings;
using NexusClash.Entities.Robots.Worker;
using NexusClash.Entities.Robots;
using NexusClash.Match;
using NexusClash.Player;
using NexusClash.Simulation;
using NexusClash.Systems.Construction;
using NexusClash.Simulation.Goods;
using NexusClash.Systems.Goods;
using NexusClash.Ui.Hud;
using NexusClash.Ui.Screens.Title;
using NexusClash.World;
using NexusClash.Simulation.Robots;

namespace NexusClash.Tools;

/// <summary>
/// C# staging bridge used by tools/capture_screenshots.gd to build deterministic
/// match and title states for the 7 Field Guide pages, 5 reference views and the
/// parity shot set (see <see cref="ParityShotStaging"/>).
/// </summary>
public sealed partial class ScreenshotStagingBridge : Node
{
    public Godot.Collections.Array<string> GetFieldGuideShots()
    {
        return new Godot.Collections.Array<string>
        {
            "Arena",
            "Orders",
            "StationOrders",
            "Construction",
            "Production",
            "Combat",
            "Recovery"
        };
    }

    public Godot.Collections.Array<string> GetReferenceShots()
    {
        return new Godot.Collections.Array<string>
        {
            "title",
            "opening",
            "mid_match",
            "fog_edge",
            "lan_guest"
        };
    }

    public Godot.Collections.Array<string> GetParityShots()
    {
        return new Godot.Collections.Array<string>(ParityShotStaging.Shots);
    }

    /// <summary>Pins the settings parity shots are captured with: defaults, windowed.</summary>
    public void PrepareParityCapture(string settingsPath) => ParityShotStaging.PrepareCapture(settingsPath);

    /// <summary>Second staging pass, run once the staged scene has laid out (parity shots only).</summary>
    public void SettleShot(Node parent, string shotId) => ParityShotStaging.Settle(parent, shotId);

    /// <summary>
    /// Ends any building placement left open by a staged shot before the stage is freed. Freeing
    /// a match removes its HQs, which ends the match and cancels placement; doing that while the
    /// stage is busy removing children would free the placement ghost mid-removal and crash.
    /// </summary>
    public void TeardownShot(Node parent)
    {
        if (parent is BuildingPlacementController { IsPlacing: true } controller)
        {
            controller.CancelPlacement();
        }

        foreach (Node child in parent.GetChildren())
        {
            TeardownShot(child);
        }
    }

    public Node StageShot(Node parent, string shotId)
    {
        if (ParityShotStaging.IsParityShot(shotId))
        {
            return ParityShotStaging.Stage(parent, shotId);
        }

        if (shotId == "title")
        {
            var titleRoot = TitleSceneRoot.Instantiate();
            parent.AddChild(titleRoot);
            return titleRoot;
        }

        var navRoot = NavSceneRoot.Instantiate();
        parent.AddChild(navRoot);
        navRoot.BuildMatchScene(initializeMatch: true);

        ArenaBuildResult arena = navRoot.Arena!;
        MatchController match = arena.MatchController;
        RtsCameraController cam = arena.CameraController;
        HumanPlayerInput input = arena.PlayerInput;
        ArenaHudController hud = navRoot.Hud!;

        // Disable autonomous Bot ticking during deterministic screenshot staging
        if (arena.BotController != null)
        {
            arena.BotController.SetProcess(false);
        }

        switch (shotId)
        {
            case "Arena":
            case "opening":
                StageOpening(arena);
                break;

            case "Orders":
                StageOrders(arena, hud);
                break;

            case "StationOrders":
                StageStationOrders(arena);
                break;

            case "Construction":
                StageConstruction(arena);
                break;

            case "Production":
                StageProduction(arena);
                break;

            case "Combat":
                StageCombat(arena);
                break;

            case "Recovery":
                StageRecovery(arena);
                break;

            case "mid_match":
                StageMidMatch(arena);
                break;

            case "fog_edge":
                StageFogEdge(arena);
                break;

            case "lan_guest":
                StageLanGuest(arena, hud);
                break;
        }

        arena.FogOfWar?.RefreshVisibility();
        hud?.RefreshBuildMenuVisuals();

        // Keep selection & inspector cleanly synced
        if (input != null && match != null)
        {
            cam?.CenterOn(GetShotFocus(shotId, arena));
        }

        return navRoot;
    }

    private static Vector3 GetShotFocus(string shotId, ArenaBuildResult arena)
    {
        Vector3 hq = arena.PlayerHq.GlobalPosition;
        return shotId switch
        {
            "Orders" => hq + new Vector3(0.5f, 0f, 0.5f),
            "StationOrders" => hq + new Vector3(3.5f, 0f, 1.5f),
            "Construction" => hq + new Vector3(3.0f, 0f, 1.5f),
            "Production" => hq + new Vector3(2.5f, 0f, 4.5f),
            "Combat" => hq + new Vector3(4.5f, 0f, 3.0f),
            "Recovery" => hq + new Vector3(2.0f, 0f, 2.5f),
            "mid_match" => hq + new Vector3(9.0f, 0f, 9.0f),
            "fog_edge" => new Vector3(-14f, 0f, -12f),
            "lan_guest" => arena.OrangeHq.GlobalPosition,
            _ => hq
        };
    }

    private static void StageOpening(ArenaBuildResult arena)
    {
        arena.PlayerInput.Selection.Clear();
        arena.CameraController.CenterOn(arena.PlayerHq.GlobalPosition);
    }

    private static void StageOrders(ArenaBuildResult arena, ArenaHudController hud)
    {
        if (hud != null)
        {
            hud.Visible = false;
        }

        IReadOnlyList<Robot> workers = arena.MatchController.GetSide(SideId.Cyan).Robots;
        arena.PlayerInput.Selection.Clear();
        arena.PlayerInput.Selection.AddRobots(workers);
        // Zoom in slightly for a crisp close-up of the 4 selected Workers
        arena.CameraController.ApplyZoomDelta(4.5f);
    }

    private static void StageStationOrders(ArenaBuildResult arena)
    {
        MatchController match = arena.MatchController;
        Vector3 hq = arena.PlayerHq.GlobalPosition;

        Building? woodStation = PlaceCompletedBuilding(match, SideId.Cyan, BuildingType.WoodStation, hq + new Vector3(7.0f, 0f, 0.5f));
        IReadOnlyList<Robot> workers = match.GetSide(SideId.Cyan).Robots;
        if (workers.Count > 0 && woodStation != null)
        {
            Robot w = workers[0];
            w.GlobalPosition = woodStation.GlobalPosition + new Vector3(2.8f, 0f, 0.6f);
            w.Worker?.ApplyReplicatedState(
                WorkerState.MovingToStation,
                RawResourceType.Wood,
                1,
                woodStation,
                replicatedOneTimeDelivery: true);
            arena.PlayerInput.Selection.SelectSingleRobot(w);
        }
    }

    private static void StageConstruction(ArenaBuildResult arena)
    {
        MatchController match = arena.MatchController;
        Vector3 hq = arena.PlayerHq.GlobalPosition;

        Building? site = PlaceBuildingSite(match, SideId.Cyan, BuildingType.WoodStation, hq + new Vector3(7.0f, 0f, 0.5f));
        if (site != null)
        {
            arena.PlayerInput.Selection.SelectSingleBuilding(site);
        }
    }

    private static void StageProduction(ArenaBuildResult arena)
    {
        MatchController match = arena.MatchController;
        SideState side = match.GetSide(SideId.Cyan);
        Vector3 hq = arena.PlayerHq.GlobalPosition;

        // Give abundant resources so build bar & production queue look authentic
        match.OverwriteGoods(side.Side, new GoodAmounts(140, 100, 20, 24, 24));

        PlaceCompletedBuilding(match, SideId.Cyan, BuildingType.WoodStation, hq + new Vector3(7.0f, 0f, 0.5f));
        Building? factory = PlaceCompletedBuilding(match, SideId.Cyan, BuildingType.RobotFactory, hq + new Vector3(1.5f, 0f, 8.5f));

        // Spawn 1 extra worker so cap reads 5/24
        match.SpawnRobot(SideId.Cyan, RobotType.Worker, hq + new Vector3(-3.5f, 0f, 3.5f));

        // Reset stockpile to clean numbers matching mid-production
        match.OverwriteGoods(side.Side, new GoodAmounts(80, 65, 14, 16, 24));

        if (factory != null && factory.RobotFactory != null)
        {
            factory.RobotFactory.EnqueueRobot(RobotType.Worker, match);
            factory.RobotFactory.EnqueueRobot(RobotType.Worker, match);
            arena.PlayerInput.Selection.SelectSingleBuilding(factory);
        }
    }

    private static void StageCombat(ArenaBuildResult arena)
    {
        MatchController match = arena.MatchController;
        SideState side = match.GetSide(SideId.Cyan);
        Vector3 hq = arena.PlayerHq.GlobalPosition;

        match.OverwriteGoods(side.Side, new GoodAmounts(140, 100, 14, 16, 24));
        Building? woodStation = PlaceCompletedBuilding(match, SideId.Cyan, BuildingType.WoodStation, hq + new Vector3(6.5f, 0f, 1.0f));
        PlaceCompletedBuilding(match, SideId.Cyan, BuildingType.RobotFactory, hq + new Vector3(1.5f, 0f, 8.5f));
        match.OverwriteGoods(side.Side, new GoodAmounts(81, 65, 14, 16, 24));

        // Spawn an enemy Orange Worker in visible range near the trees
        Robot enemyWorker = match.SpawnRobot(SideId.Orange, RobotType.Worker, hq + new Vector3(10.5f, 0f, 3.5f));
        IReadOnlyList<Robot> workers = side.Robots;
        if (workers.Count > 0 && enemyWorker != null)
        {
            Robot attacker = workers[0];
            attacker.GlobalPosition = hq + new Vector3(9.0f, 0f, 2.2f);
            arena.FogOfWar?.RefreshVisibility();
            arena.PlayerInput.Selection.SelectSingleRobot(attacker);
            arena.PlayerInput.IssueAttackOrderForLocalPlayer(new[] { attacker }, enemyWorker, match);
        }

        // Lightly damage HQ & another worker for battle context
        arena.PlayerHq.TakeDamage(60);
        if (workers.Count > 1)
        {
            workers[1].TakeDamage(20);
        }

        _ = woodStation;
    }

    private static void StageRecovery(ArenaBuildResult arena)
    {
        MatchController match = arena.MatchController;
        SideState side = match.GetSide(SideId.Cyan);
        Vector3 hq = arena.PlayerHq.GlobalPosition;

        match.OverwriteGoods(side.Side, new GoodAmounts(140, 100, 14, 16, 24));
        PlaceCompletedBuilding(match, SideId.Cyan, BuildingType.WoodStation, hq + new Vector3(6.5f, 0f, 1.0f));
        PlaceCompletedBuilding(match, SideId.Cyan, BuildingType.RobotFactory, hq + new Vector3(1.5f, 0f, 8.5f));
        match.SpawnRobot(SideId.Cyan, RobotType.Worker, hq + new Vector3(10.0f, 0f, 1.0f));
        match.OverwriteGoods(side.Side, new GoodAmounts(81, 65, 14, 16, 24));

        arena.PlayerHq.TakeDamage(85);
        IReadOnlyList<Robot> workers = side.Robots;
        if (workers.Count > 0)
        {
            Robot recovering = workers[0];
            recovering.GlobalPosition = hq + new Vector3(-0.5f, 0f, 3.8f);
            recovering.TakeDamage(38); // 42/80 HP
            arena.PlayerInput.Selection.SelectSingleRobot(recovering);
        }
    }

    private static void StageMidMatch(ArenaBuildResult arena)
    {
        MatchController match = arena.MatchController;
        SideState side = match.GetSide(SideId.Cyan);
        Vector3 hq = arena.PlayerHq.GlobalPosition;

        match.OverwriteGoods(side.Side, new GoodAmounts(300, 220, 40, 60, 80));
        PlaceCompletedBuilding(match, SideId.Cyan, BuildingType.WoodStation, hq + new Vector3(7.0f, 0f, 0.5f));
        PlaceCompletedBuilding(match, SideId.Cyan, BuildingType.OreStation, hq + new Vector3(0.5f, 0f, 7.5f));
        PlaceCompletedBuilding(match, SideId.Cyan, BuildingType.RobotFactory, hq + new Vector3(9.5f, 0f, 8.0f));
        PlaceCompletedBuilding(match, SideId.Cyan, BuildingType.MunitionsFactory, hq + new Vector3(15.0f, 0f, 2.0f));
        PlaceCompletedBuilding(match, SideId.Cyan, BuildingType.Turret, hq + new Vector3(16.0f, 0f, 13.0f));
        PlaceCompletedBuilding(match, SideId.Cyan, BuildingType.Turret, hq + new Vector3(12.0f, 0f, 16.5f));

        match.SpawnRobot(SideId.Cyan, RobotType.Worker, hq + new Vector3(11.0f, 0f, 3.0f));
        match.SpawnRobot(SideId.Cyan, RobotType.Worker, hq + new Vector3(4.5f, 0f, 11.0f));
        Robot c1 = match.SpawnRobot(SideId.Cyan, RobotType.CombatRobot, hq + new Vector3(14.0f, 0f, 11.0f));
        Robot c2 = match.SpawnRobot(SideId.Cyan, RobotType.CombatRobot, hq + new Vector3(16.0f, 0f, 9.5f));
        Robot c3 = match.SpawnRobot(SideId.Cyan, RobotType.CombatRobot, hq + new Vector3(11.5f, 0f, 14.0f));

        match.OverwriteGoods(side.Side, new GoodAmounts(94, 72, 18, 22, 46));
        arena.PlayerInput.Selection.Clear();
        if (c1 != null && c2 != null && c3 != null)
        {
            arena.PlayerInput.Selection.AddRobots(new[] { c1, c2, c3 });
        }
    }

    private static void StageFogEdge(ArenaBuildResult arena)
    {
        MatchController match = arena.MatchController;
        SideState side = match.GetSide(SideId.Cyan);
        Vector3 hq = arena.PlayerHq.GlobalPosition;

        match.OverwriteGoods(side.Side, new GoodAmounts(160, 120, 20, 20, 40));
        PlaceCompletedBuilding(match, SideId.Cyan, BuildingType.WoodStation, hq + new Vector3(7.0f, 0f, 1.0f));
        PlaceCompletedBuilding(match, SideId.Cyan, BuildingType.Turret, hq + new Vector3(14.0f, 0f, 14.0f));

        // Push a scout CombatRobot out near the central terrain ridge to illuminate the fog edge
        Robot scout = match.SpawnRobot(SideId.Cyan, RobotType.CombatRobot, new Vector3(-16f, 0f, -14f));
        if (scout != null)
        {
            arena.PlayerInput.Selection.SelectSingleRobot(scout);
        }
    }

    private static void StageLanGuest(ArenaBuildResult arena, ArenaHudController hud)
    {
        MatchController match = arena.MatchController;
        match.SetLocalSide(SideId.Orange);
        arena.CameraController.InitializeForMatch(match);
        arena.CameraController.CenterOn(arena.OrangeHq.GlobalPosition);
        if (hud != null)
        {
            hud.BindSideState(match.GetSide(SideId.Orange));
        }
        arena.PlayerInput.Selection.Clear();
    }

    private static Building? PlaceCompletedBuilding(MatchController match, SideId side, BuildingType type, Vector3 pos)
    {
        Building? b = PlaceBuildingSite(match, side, type, pos);
        b?.CompleteConstruction();
        return b;
    }

    private static Building? PlaceBuildingSite(MatchController match, SideId side, BuildingType type, Vector3 pos)
    {
        if (match.TryPlaceBuilding(side, type, pos, out Building? placed, out _))
        {
            return placed;
        }
        return null;
    }
}

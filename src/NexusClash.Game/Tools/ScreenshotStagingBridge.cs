using System.Collections.Generic;
using Godot;
using NexusClash.App;
using NexusClash.Data;
using NexusClash.Entities.Buildings;
using NexusClash.Entities.Units.Worker;
using NexusClash.Entities.Units;
using NexusClash.Match;
using NexusClash.Player;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Systems.Goods;
using NexusClash.Ui.Hud;
using NexusClash.Ui.Screens.Title;
using NexusClash.World;
using NexusClash.Simulation.Units;

namespace NexusClash.Tools;

/// <summary>
/// C# staging bridge used by tools/capture_screenshots.gd to build deterministic
/// match and title states for the Field Guide illustrations, 5 reference views and the
/// parity shot set (see <see cref="ParityShotStaging"/>).
/// </summary>
public sealed partial class ScreenshotStagingBridge : Node
{
    public Godot.Collections.Array<string> GetFieldGuideShots()
    {
        return new Godot.Collections.Array<string>
        {
            "Arena",
            "MineralPlanet",
            "Orders",
            "StationOrders",
            "ShortEconomy",
            "Construction",
            "Production",
            "Elarans",
            "Snaggletooths",
            "Gorrakai",
            "Cinderhoard",
            "Blackquill",
            "Combhold",
            "Heroes",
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
    public void PrepareParityCapture(string settingsPath, string quality) => ParityShotStaging.PrepareCapture(settingsPath, quality);

    /// <summary>Second staging pass, run once the staged scene has laid out (parity shots only).</summary>
    public void SettleShot(Node parent, string shotId) => ParityShotStaging.Settle(parent, shotId);

    /// <summary>The UI scale to capture <paramref name="shotId"/> at.</summary>
    public float GetUiScale(string shotId) => Mathf.Max(FactionPickerStaging.UiScaleOf(shotId), GorrakaiStaging.UiScaleOf(shotId));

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

        if (shotId == "Elarans")
        {
            ElaranStaging.ChooseFactions();
        }
        else if (shotId == "Snaggletooths")
        {
            SnaggletoothStaging.ChooseFactions();
        }
        else if (shotId == "Gorrakai")
        {
            GorrakaiStaging.ChooseFactions();
        }
        else if (shotId == "Cinderhoard")
        {
            CinderhoardStaging.ChooseFactions();
        }
        else if (shotId == "Blackquill")
        {
            BlackquillStaging.ChooseFactions();
        }
        else if (shotId == "MineralPlanet")
        {
            MineralPlanetStaging.ChooseEnvironment();
        }
        else if (shotId == "Combhold")
        {
            CombholdStaging.ChooseFactions();
        }
        else
        {
            SceneRoutes.UseMatchSettings(MatchSettings.Default);
        }

        if (shotId == "ShortEconomy")
        {
            return StageShortEconomy(parent);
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
        match.SetBotEnabled(false);

        Vector3? stagedFocus = null;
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

            case "Elarans":
                stagedFocus = ElaranStaging.Stage(arena, ElaranStaging.BaseShot);
                break;

            case "Snaggletooths":
                stagedFocus = SnaggletoothStaging.Stage(arena, SnaggletoothStaging.BaseShot);
                break;

            case "Gorrakai":
                stagedFocus = GorrakaiStaging.Stage(arena, GorrakaiStaging.BaseShot);
                break;

            case "Cinderhoard":
                stagedFocus = CinderhoardStaging.Stage(arena, CinderhoardStaging.BaseShot);
                break;

            case "Blackquill":
                stagedFocus = BlackquillStaging.Stage(arena, BlackquillStaging.BaseShot);
                break;

            case "MineralPlanet":
                stagedFocus = MineralPlanetStaging.Stage(arena, MineralPlanetStaging.VentShot);
                break;

            case "Combhold":
                stagedFocus = CombholdStaging.Stage(arena, CombholdStaging.BaseShot);
                break;

            case "Heroes":
                stagedFocus = HeroStaging.Stage(arena, HeroStaging.ForemanShot);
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
            cam?.CenterOn(stagedFocus ?? GetShotFocus(shotId, arena));
        }

        return navRoot;
    }

    /// <summary>A match of four Sides with the Market, the contracts and the Shares in view.</summary>
    private static NavSceneRoot StageShortEconomy(Node parent)
    {
        NavSceneRoot nav = MarketStaging.BuildMatch(parent, MarketStaging.DealsShot);
        nav.Hud!.Hints.Bind(null);
        Vector3 focus = MarketStaging.Stage(nav.Arena!, MarketStaging.DealsShot);
        nav.Arena!.FogOfWar?.RefreshVisibility();
        nav.Hud.RefreshBuildMenuVisuals();
        nav.Arena.CameraController.CenterOn(focus);
        return nav;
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

        IReadOnlyList<Unit> workers = arena.MatchController.GetSide(SideId.Cyan).Units;
        arena.PlayerInput.Selection.Clear();
        arena.PlayerInput.Selection.AddUnits(workers);
        // Zoom in slightly for a crisp close-up of the 4 selected Workers
        arena.CameraController.ApplyZoomDelta(4.5f);
    }

    private static void StageStationOrders(ArenaBuildResult arena)
    {
        MatchController match = arena.MatchController;
        Vector3 hq = arena.PlayerHq.GlobalPosition;

        Building? woodStation = PlaceCompletedBuilding(match, SideId.Cyan, BuildingIds.WoodStation, hq + new Vector3(7.0f, 0f, 0.5f));
        IReadOnlyList<Unit> workers = match.GetSide(SideId.Cyan).Units;
        if (workers.Count > 0 && woodStation != null)
        {
            Unit w = workers[0];
            MatchStaging.WalkUnit(w, woodStation.GlobalPosition + new Vector3(2.8f, 0f, 0.6f));
            MatchStaging.SetCargo(w, StagedGoods.Wood, 1);
            arena.PlayerInput.Selection.SelectSingleUnit(w);
        }
    }

    private static void StageConstruction(ArenaBuildResult arena)
    {
        MatchController match = arena.MatchController;
        Vector3 hq = arena.PlayerHq.GlobalPosition;

        Building? site = PlaceBuildingSite(match, SideId.Cyan, BuildingIds.WoodStation, hq + new Vector3(7.0f, 0f, 0.5f));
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
        MatchStaging.SetGoods(match, side.Side, StagedGoods.Of(140, 100, 20, 24, 24));

        PlaceCompletedBuilding(match, SideId.Cyan, BuildingIds.WoodStation, hq + new Vector3(7.0f, 0f, 0.5f));
        Building? factory = PlaceCompletedBuilding(match, SideId.Cyan, BuildingIds.RobotFactory, hq + new Vector3(1.5f, 0f, 8.5f));

        // Spawn 1 extra worker so cap reads 5/24
        match.SpawnUnit(SideId.Cyan, UnitIds.Worker, hq + new Vector3(-3.5f, 0f, 3.5f));

        // Reset stockpile to clean numbers matching mid-production
        MatchStaging.SetGoods(match, side.Side, StagedGoods.Of(80, 65, 14, 16, 24));

        if (factory != null && factory.ProductionBuilding != null)
        {
            factory.ProductionBuilding.EnqueueUnit(UnitIds.Worker, match);
            factory.ProductionBuilding.EnqueueUnit(UnitIds.Worker, match);
            arena.PlayerInput.Selection.SelectSingleBuilding(factory);
        }
    }

    private static void StageCombat(ArenaBuildResult arena)
    {
        MatchController match = arena.MatchController;
        SideState side = match.GetSide(SideId.Cyan);
        Vector3 hq = arena.PlayerHq.GlobalPosition;

        MatchStaging.SetGoods(match, side.Side, StagedGoods.Of(140, 100, 14, 16, 24));
        Building? woodStation = PlaceCompletedBuilding(match, SideId.Cyan, BuildingIds.WoodStation, hq + new Vector3(6.5f, 0f, 1.0f));
        PlaceCompletedBuilding(match, SideId.Cyan, BuildingIds.RobotFactory, hq + new Vector3(1.5f, 0f, 8.5f));
        MatchStaging.SetGoods(match, side.Side, StagedGoods.Of(81, 65, 14, 16, 24));

        // Spawn an enemy Orange Worker in visible range near the trees
        Unit enemyWorker = match.SpawnUnit(SideId.Orange, UnitIds.Worker, hq + new Vector3(10.5f, 0f, 3.5f));
        IReadOnlyList<Unit> workers = side.Units;
        if (workers.Count > 0 && enemyWorker != null)
        {
            Unit attacker = workers[0];
            MatchStaging.WalkUnit(attacker, hq + new Vector3(9.0f, 0f, 2.2f));
            arena.PlayerInput.Selection.SelectSingleUnit(attacker);
            arena.PlayerInput.IssueAttackOrderForLocalPlayer(new[] { attacker }, enemyWorker, match);
        }

        // Lightly damage HQ & another worker for battle context
        MatchStaging.Damage(arena.PlayerHq, 60);
        if (workers.Count > 1)
        {
            MatchStaging.Damage(workers[1], 20);
        }

        _ = woodStation;
    }

    private static void StageRecovery(ArenaBuildResult arena)
    {
        MatchController match = arena.MatchController;
        SideState side = match.GetSide(SideId.Cyan);
        Vector3 hq = arena.PlayerHq.GlobalPosition;

        MatchStaging.SetGoods(match, side.Side, StagedGoods.Of(140, 100, 14, 16, 24));
        PlaceCompletedBuilding(match, SideId.Cyan, BuildingIds.WoodStation, hq + new Vector3(6.5f, 0f, 1.0f));
        PlaceCompletedBuilding(match, SideId.Cyan, BuildingIds.RobotFactory, hq + new Vector3(1.5f, 0f, 8.5f));
        match.SpawnUnit(SideId.Cyan, UnitIds.Worker, hq + new Vector3(10.0f, 0f, 1.0f));
        MatchStaging.SetGoods(match, side.Side, StagedGoods.Of(81, 65, 14, 16, 24));

        MatchStaging.Damage(arena.PlayerHq, 80);
        IReadOnlyList<Unit> workers = side.Units;
        if (workers.Count > 0)
        {
            Unit recovering = workers[0];
            MatchStaging.WalkUnit(recovering, hq + new Vector3(-0.5f, 0f, 3.8f));
            MatchStaging.Damage(recovering, 40); // 40/80 HP
            arena.PlayerInput.Selection.SelectSingleUnit(recovering);
        }
    }

    private static void StageMidMatch(ArenaBuildResult arena)
    {
        MatchController match = arena.MatchController;
        SideState side = match.GetSide(SideId.Cyan);
        Vector3 hq = arena.PlayerHq.GlobalPosition;

        MatchStaging.SetGoods(match, side.Side, StagedGoods.Of(300, 220, 40, 60, 80));
        PlaceCompletedBuilding(match, SideId.Cyan, BuildingIds.WoodStation, hq + new Vector3(7.0f, 0f, 0.5f));
        PlaceCompletedBuilding(match, SideId.Cyan, BuildingIds.OreStation, hq + new Vector3(0.5f, 0f, 7.5f));
        PlaceCompletedBuilding(match, SideId.Cyan, BuildingIds.RobotFactory, hq + new Vector3(9.5f, 0f, 8.0f));
        PlaceCompletedBuilding(match, SideId.Cyan, BuildingIds.MunitionsFactory, hq + new Vector3(15.0f, 0f, 2.0f));
        PlaceCompletedBuilding(match, SideId.Cyan, BuildingIds.Turret, hq + new Vector3(16.0f, 0f, 13.0f));
        PlaceCompletedBuilding(match, SideId.Cyan, BuildingIds.Turret, hq + new Vector3(12.0f, 0f, 16.5f));

        match.SpawnUnit(SideId.Cyan, UnitIds.Worker, hq + new Vector3(11.0f, 0f, 3.0f));
        match.SpawnUnit(SideId.Cyan, UnitIds.Worker, hq + new Vector3(4.5f, 0f, 11.0f));
        Unit c1 = match.SpawnUnit(SideId.Cyan, UnitIds.CombatRobot, hq + new Vector3(14.0f, 0f, 11.0f));
        Unit c2 = match.SpawnUnit(SideId.Cyan, UnitIds.CombatRobot, hq + new Vector3(16.0f, 0f, 9.5f));
        Unit c3 = match.SpawnUnit(SideId.Cyan, UnitIds.CombatRobot, hq + new Vector3(11.5f, 0f, 14.0f));

        MatchStaging.SetGoods(match, side.Side, StagedGoods.Of(94, 72, 18, 22, 46));
        arena.PlayerInput.Selection.Clear();
        if (c1 != null && c2 != null && c3 != null)
        {
            arena.PlayerInput.Selection.AddUnits(new[] { c1, c2, c3 });
        }
    }

    private static void StageFogEdge(ArenaBuildResult arena)
    {
        MatchController match = arena.MatchController;
        SideState side = match.GetSide(SideId.Cyan);
        Vector3 hq = arena.PlayerHq.GlobalPosition;

        MatchStaging.SetGoods(match, side.Side, StagedGoods.Of(160, 120, 20, 20, 40));
        PlaceCompletedBuilding(match, SideId.Cyan, BuildingIds.WoodStation, hq + new Vector3(7.0f, 0f, 1.0f));
        PlaceCompletedBuilding(match, SideId.Cyan, BuildingIds.Turret, hq + new Vector3(14.0f, 0f, 14.0f));

        // Push a scout CombatRobot out near the central terrain ridge to illuminate the fog edge
        Unit scout = match.SpawnUnit(SideId.Cyan, UnitIds.CombatRobot, new Vector3(-16f, 0f, -14f));
        if (scout != null)
        {
            arena.PlayerInput.Selection.SelectSingleUnit(scout);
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

    private static Building? PlaceCompletedBuilding(MatchController match, SideId side, DefinitionId type, Vector3 pos)
    {
        Building? b = PlaceBuildingSite(match, side, type, pos);
        if (b != null)
        {
            MatchStaging.FinishConstruction(b);
        }

        return b;
    }

    private static Building? PlaceBuildingSite(MatchController match, SideId side, DefinitionId type, Vector3 pos)
    {
        if (match.TryPlaceBuilding(side, type, pos, out Building? placed, out _))
        {
            return placed;
        }
        return null;
    }
}

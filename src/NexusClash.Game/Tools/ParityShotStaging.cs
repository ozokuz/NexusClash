using Godot;
using NexusClash.App;
using NexusClash.Ui.Hud.Hints;
using NexusClash.Data;
using NexusClash.Entities.Buildings;
using NexusClash.Entities.Deposits;
using NexusClash.Entities.Units.Worker;
using NexusClash.Entities.Units;
using NexusClash.Match;
using NexusClash.Player;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation;
using NexusClash.Simulation.Fog;
using NexusClash.Systems.FogOfWar;
using NexusClash.Simulation.Goods;
using NexusClash.Systems.Goods;
using NexusClash.Systems.Lan;
using NexusClash.Ui.Hud;
using NexusClash.Ui.Kit;
using NexusClash.World;
using NexusClash.Simulation.Units;

namespace NexusClash.Tools;

/// <summary>
/// Stages the parity screenshot set: the visual baseline every slice of the
/// editor-authored-content refactor is compared against by eye (ADR 0006).
/// Entity close-ups live here; HUD, screen and dialog shots in <see cref="ParityUiStaging"/>.
/// </summary>
public static partial class ParityShotStaging
{
    public const string EntityPrefix = "entity_";
    public const string HudPrefix = "hud_";
    public const string ScreenPrefix = "screen_";

    // Open ground candidates for close-ups, away from HQs, ridges and Deposit zones.
    private static readonly Vector3[] _neutralGroundCandidates =
    {
        new(-28f, 0f, -4f),
        new(4f, 0f, 24f),
        new(-4f, 0f, -24f),
        new(28f, 0f, 4f)
    };

    private const float NeutralGroundClearance = 9f;

    public static bool IsParityShot(string shotId) => System.Array.IndexOf(Shots, shotId) >= 0;

    public static void PrepareCapture(string settingsPath, string quality)
    {
        // A fresh settings file means defaults (UI scale 100%, default quality); the only
        // override is windowed mode so the capture stays at the fixed resolution.
        if (FileAccess.FileExists(settingsPath))
        {
            DirAccess.RemoveAbsolute(settingsPath);
        }

        var settings = GameSettings.From(null);
        settings?.UseSettingsPath(settingsPath);
        settings?.Reload();
        if (settings != null)
        {
            settings.WindowMode.Value = GameWindowMode.Windowed;
        }

        foreach (string hint in FirstMatchHints.All)
        {
            settings?.SetHintSeen(hint);
        }

        if (settings != null && System.Enum.TryParse(quality, ignoreCase: true, out QualityPreset preset))
        {
            settings.Quality.Value = preset;
        }
    }

    public static Node Stage(Node parent, string shotId)
    {
        ResetSharedState();

        if (shotId.StartsWith(ScreenPrefix) || shotId.StartsWith(HudPrefix))
        {
            return ParityUiStaging.Stage(parent, shotId);
        }

        if (shotId is LogisticsStaging.MineralShot or ColonyStaging.MineralShot || PlacesStaging.OnMineralPlanet(shotId))
        {
            MineralPlanetStaging.ChooseEnvironment();
        }

        NavSceneRoot navRoot = ParityUiStaging.BuildMatch(parent);
        StageEntity(navRoot.Arena!, navRoot.Hud, shotId);
        return navRoot;
    }

    public static void Settle(Node parent, string shotId)
    {
        if (!IsParityShot(shotId) || parent.GetChildCount() == 0)
        {
            return;
        }

        ParityUiStaging.Settle(parent.GetChild(0), shotId);
    }

    private static void ResetSharedState()
    {
        Engine.TimeScale = 1.0;
        SceneRoutes.UseMatchSettings(MatchSettings.Default);
        LanSession.From(null)?.ShutdownSession(silent: true);
        GameSettings.From(null)?.ResetPanels();
        if (TooltipService.FromMainLoop() is TooltipService tooltips)
        {
            tooltips.SetProcess(true);
        }
    }

    private static void StageEntity(ArenaBuildResult arena, ArenaHudController? hud, string shotId)
    {
        if (hud != null)
        {
            hud.Visible = false;
        }

        arena.PlayerInput.Selection.Clear();
        FogOfWarSystem fog = arena.FogOfWar;
        if (fog != null && !fog.IsFullMapRevealEnabled)
        {
            fog.ToggleFullMapReveal();
        }

        MatchController match = arena.MatchController;
        RtsCameraController cam = arena.CameraController;
        Vector3 spot = FindNeutralGround(match);
        cam.CenterOn(spot);

        Vector3 right = cam.GlobalBasis.X;
        right.Y = 0f;
        right = right.LengthSquared() > 0.0001f ? right.Normalized() : Vector3.Right;

        // Staged entities are frozen (no Bot, combat or production ticks) and unregistered,
        // so the two sides can stand side by side without reacting to each other.
        Node3D container = new() { Name = "ParityEntities", ProcessMode = Node.ProcessModeEnum.Disabled };
        arena.ArenaRoot.AddChild(container);

        // Close-ups sit nearer than the RTS camera's zoom limit; its process is off while staging.
        float viewDistance = shotId switch
        {
            _ when shotId.StartsWith("entity_worker") => 6f,
            "entity_combat_robot" => 6.5f,
            "entity_human_worker" or "entity_guard" or "entity_mage" => 6f,
            "entity_hq" or "entity_elaran_hq" => 15f,
            "entity_turret" or "entity_arcane_tower" => 8.5f,
            SharedGoodsStaging.DepositsShot => 17f,
            SharedGoodsStaging.StationsShot => 22f,
            SharedGoodsStaging.ProductionShot or SharedGoodsStaging.ProductionSitesShot => 40f,
            LogisticsStaging.ForestShot or LogisticsStaging.MineralShot => cam.CurrentZoomDistance,
            LogisticsStaging.CloseShot => 13f,
            LogisticsStaging.UpgradesShot => 40f,
            ColonyStaging.ForestShot or ColonyStaging.BacksShot or ColonyStaging.MineralShot => cam.CurrentZoomDistance,
            ColonyStaging.StatesShot => 28f,
            ColonyStaging.CloseShot => 13f,
            _ when PlacesStaging.Has(shotId) => PlacesStaging.Distance(shotId, cam.CurrentZoomDistance),
            _ when ResearchStaging.DistanceOf(shotId) is float distance => distance,
            _ when shotId.StartsWith("entity_deposit") => 7f,
            _ => 11f
        };

        switch (shotId)
        {
            case "entity_worker_idle":
                StageUnitPair(arena, container, spot, right, UnitIds.Worker, null);
                break;
            case "entity_worker_carrying_wood":
                StageUnitPair(arena, container, spot, right, UnitIds.Worker, StagedGoods.Wood);
                break;
            case "entity_worker_carrying_ore":
                StageUnitPair(arena, container, spot, right, UnitIds.Worker, StagedGoods.Ore);
                break;
            case "entity_worker_carrying_crystal":
                StageUnitPair(arena, container, spot, right, UnitIds.Worker, StagedGoods.Crystal);
                break;
            case "entity_combat_robot":
                StageUnitPair(arena, container, spot, right, UnitIds.CombatRobot, null);
                break;
            case "entity_hq":
                StageBuildingPair(arena, container, spot, right, BuildingIds.Hq, ConstructionLook.Complete);
                break;
            case "entity_wood_station":
                StageBuildingPair(arena, container, spot, right, BuildingIds.WoodStation, ConstructionLook.Complete);
                break;
            case "entity_ore_station":
                StageBuildingPair(arena, container, spot, right, BuildingIds.OreStation, ConstructionLook.Complete);
                break;
            case "entity_crystal_station":
                StageBuildingPair(arena, container, spot, right, BuildingIds.CrystalStation, ConstructionLook.Complete);
                break;
            case "entity_metal_factory":
                StageBuildingPair(arena, container, spot, right, BuildingIds.MetalFactory, ConstructionLook.Complete);
                break;
            case "entity_munitions_factory":
                StageBuildingPair(arena, container, spot, right, BuildingIds.MunitionsFactory, ConstructionLook.Complete);
                break;
            case "entity_robot_factory":
                StageBuildingPair(arena, container, spot, right, BuildingIds.RobotFactory, ConstructionLook.Complete);
                break;
            case "entity_turret":
                StageBuildingPair(arena, container, spot, right, BuildingIds.Turret, ConstructionLook.Complete);
                break;
            case "entity_human_worker":
            case "entity_guard":
            case "entity_mage":
                StageUnitPair(arena, container, spot, right, new DefinitionId(shotId[EntityPrefix.Length..]), null);
                break;
            case "entity_elaran_hq":
            case "entity_house":
            case "entity_barracks":
            case "entity_smelter":
            case "entity_mana_well":
            case "entity_arcane_tower":
                StageBuildingPair(arena, container, spot, right, new DefinitionId(shotId[EntityPrefix.Length..]), ConstructionLook.Complete);
                break;
            case "entity_construction_site_0":
                StageBuildingPair(arena, container, spot, right, BuildingIds.WoodStation, ConstructionLook.Started);
                break;
            case "entity_construction_site_50":
                StageBuildingPair(arena, container, spot, right, BuildingIds.WoodStation, ConstructionLook.Half);
                break;
            case "entity_construction_site_damaged":
                StageBuildingPair(arena, container, spot, right, BuildingIds.WoodStation, ConstructionLook.Damaged);
                break;
            case "entity_deposit_wood":
                StageDeposits(container, spot, right, StagedGoods.Wood);
                break;
            case "entity_deposit_ore":
                StageDeposits(container, spot, right, StagedGoods.Ore);
                break;
            case "entity_deposit_crystal":
                StageDeposits(container, spot, right, StagedGoods.Crystal);
                break;
            case SharedGoodsStaging.DepositsShot:
                SharedGoodsStaging.StageDeposits(container, spot, right);
                break;
            case SharedGoodsStaging.ProductionShot:
            case SharedGoodsStaging.ProductionSitesShot:
                SharedGoodsStaging.StageProduction(arena, container, spot, right, asSites: shotId == SharedGoodsStaging.ProductionSitesShot);
                break;
            case SharedGoodsStaging.StationsShot:
                SharedGoodsStaging.StageStations(arena, container, spot, right);
                break;
            case LogisticsStaging.ForestShot:
            case LogisticsStaging.MineralShot:
                LogisticsStaging.StageTown(arena, container, spot);
                break;
            case LogisticsStaging.CloseShot:
                LogisticsStaging.StageGoods(arena, container, spot);
                break;
            case LogisticsStaging.UpgradesShot:
                LogisticsStaging.StageUpgrades(arena, container, spot);
                break;
            case ColonyStaging.ForestShot:
            case ColonyStaging.BacksShot:
                ColonyStaging.StageTown(arena, container, spot, shotId == ColonyStaging.BacksShot);
                break;
            case ColonyStaging.MineralShot:
                ColonyStaging.StageMineral(arena, container, spot);
                break;
            case ColonyStaging.StatesShot:
                ColonyStaging.StageStates(arena, container, spot);
                break;
            case ColonyStaging.CloseShot:
                ColonyStaging.StageClose(arena, container, spot);
                break;
            case var _ when PlacesStaging.Has(shotId):
                PlacesStaging.Stage(arena, container, spot, shotId);
                break;
            default:
                ResearchStaging.Stage(arena, container, spot, shotId);
                break;
        }

        Vector3 forward = -cam.GlobalBasis.Z;
        cam.GlobalPosition = spot - forward.Normalized() * viewDistance;
        fog?.RefreshVisibility();
    }

    private enum ConstructionLook
    {
        Complete,
        Started,
        Half,
        Damaged
    }

    private static Vector3 FindNeutralGround(MatchController match)
    {
        foreach (Vector3 candidate in _neutralGroundCandidates)
        {
            bool clear = true;
            foreach (Deposit deposit in match.Deposits)
            {
                if (deposit != null && GodotObject.IsInstanceValid(deposit)
                    && deposit.GlobalPosition.DistanceTo(candidate) < NeutralGroundClearance)
                {
                    clear = false;
                    break;
                }
            }

            if (clear)
            {
                return candidate;
            }
        }

        return _neutralGroundCandidates[0];
    }

    private static void StageUnitPair(
        ArenaBuildResult arena,
        Node3D container,
        Vector3 spot,
        Vector3 right,
        DefinitionId type,
        DefinitionId? cargo)
    {
        float halfGap = type == UnitIds.CombatRobot ? 1.4f : 1.2f;
        // Face the camera so both units show their fronts.
        float yaw = arena.CameraController.GlobalRotation.Y;
        foreach ((SideId side, float sign) in new[] { (SideId.Cyan, -1f), (SideId.Orange, 1f) })
        {
            Unit unit = ArenaBuilder.CreateUnitNode(
                side, type, spot + right * (halfGap * sign), yaw, arena.Config, container);
            if (cargo.HasValue && unit.Worker != null)
            {
                unit.Worker.ShowUnbound(cargo.Value, unit.Worker.CarryCapacity);
            }
        }
    }

    private static void StageBuildingPair(
        ArenaBuildResult arena,
        Node3D container,
        Vector3 spot,
        Vector3 right,
        DefinitionId type,
        ConstructionLook look)
    {
        Vector2 footprint = BuildingCatalog.Default.Find(type)!.FootprintSize;
        float halfGap = footprint.X * 0.5f + 1.0f;
        foreach ((SideId side, float sign) in new[] { (SideId.Cyan, -1f), (SideId.Orange, 1f) })
        {
            Building building = ArenaBuilder.CreateBuildingNode(
                $"Parity_{side}_{type}",
                spot + right * (halfGap * sign),
                side,
                type,
                arena.Config,
                container,
                startUnderConstruction: look != ConstructionLook.Complete);

            switch (look)
            {
                case ConstructionLook.Half:
                    building.StageConstruction(0.5f);
                    break;
                case ConstructionLook.Damaged:
                    building.StageConstruction(0.5f);
                    building.ShowUnboundHit(Mathf.RoundToInt(building.MaxHp * 0.55f));
                    break;
            }

            // Health bars stay live so they billboard to the camera like in a match.
            if (building.WorldHealthBar != null)
            {
                building.WorldHealthBar.ProcessMode = Node.ProcessModeEnum.Always;
            }
        }
    }

    private static void StageDeposits(Node3D container, Vector3 spot, Vector3 right, DefinitionId good)
    {
        Vector3 forward = right.Cross(Vector3.Up).Normalized();
        Vector3[] offsets =
        {
            right * -1.6f,
            right * 1.6f,
            forward * 1.4f
        };

        GoodDefinition definition = Deposit.GetGoodDefinition(good);
        for (int i = 0; i < offsets.Length; i++)
        {
            Deposit deposit = DepositSpawner.CreateDeposit(good, definition, spot + offsets[i], 35f * i, 1f, container, 900 + i);
            deposit.SetPlayerVisibility(VisibilityState.Visible, reveal: true);
        }
    }
}

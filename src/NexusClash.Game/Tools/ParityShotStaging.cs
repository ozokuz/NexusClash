using Godot;
using NexusClash.App;
using NexusClash.Data;
using NexusClash.Entities.Buildings;
using NexusClash.Entities.Deposits;
using NexusClash.Entities.Robots.Worker;
using NexusClash.Entities.Robots;
using NexusClash.Match;
using NexusClash.Player;
using NexusClash.Simulation;
using NexusClash.Simulation.Fog;
using NexusClash.Systems.FogOfWar;
using NexusClash.Simulation.Goods;
using NexusClash.Systems.Goods;
using NexusClash.Systems.Lan;
using NexusClash.Ui.Hud;
using NexusClash.Ui.Kit;
using NexusClash.World;
using NexusClash.Simulation.Robots;

namespace NexusClash.Tools;

/// <summary>
/// Stages the parity screenshot set: the visual baseline every slice of the
/// editor-authored-content refactor is compared against by eye (ADR 0006).
/// Entity close-ups live here; HUD, screen and dialog shots in <see cref="ParityUiStaging"/>.
/// </summary>
public static class ParityShotStaging
{
    public const string EntityPrefix = "entity_";
    public const string HudPrefix = "hud_";
    public const string ScreenPrefix = "screen_";

    /// <summary>Every parity shot, in capture order; each is saved as <c>&lt;id&gt;.png</c>.</summary>
    public static readonly string[] Shots =
    {
        "entity_worker_idle",
        "entity_worker_carrying_wood",
        "entity_worker_carrying_ore",
        "entity_worker_carrying_crystal",
        "entity_combat_robot",
        "entity_hq",
        "entity_wood_station",
        "entity_ore_station",
        "entity_crystal_station",
        "entity_metal_factory",
        "entity_munitions_factory",
        "entity_robot_factory",
        "entity_turret",
        "entity_construction_site_0",
        "entity_construction_site_50",
        "entity_construction_site_damaged",
        "entity_deposit_wood",
        "entity_deposit_ore",
        "entity_deposit_crystal",
        "hud_selection_worker",
        "hud_selection_combat_group",
        "hud_selection_building",
        "hud_selection_enemy_target",
        "hud_factory_queue",
        "hud_build_bar_tooltip",
        "hud_placement_valid",
        "hud_placement_invalid",
        "hud_notice_line",
        "hud_cursor_message",
        "hud_health_bars",
        "hud_minimap",
        "screen_title",
        "screen_lan_host",
        "screen_lan_join",
        "screen_pause",
        "screen_victory",
        "screen_defeat",
        "screen_settings",
        "screen_controls",
        "screen_field_guide"
    };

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

    public static void PrepareCapture(string settingsPath)
    {
        // A fresh settings file means defaults (UI scale 100%, default quality); the only
        // override is windowed mode so the capture stays at the fixed resolution.
        if (FileAccess.FileExists(settingsPath))
        {
            DirAccess.RemoveAbsolute(settingsPath);
        }

        var settings = GameSettings.From(null);
        settings?.SetSettingsPathForTesting(settingsPath);
        settings?.Reload();
        settings?.SetFullscreen(false);
    }

    public static Node Stage(Node parent, string shotId)
    {
        ResetSharedState();

        if (shotId.StartsWith(ScreenPrefix) || shotId.StartsWith(HudPrefix))
        {
            return ParityUiStaging.Stage(parent, shotId);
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
        LanSession.From(null)?.ShutdownSession(silent: true);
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
            "entity_hq" => 15f,
            "entity_turret" => 8.5f,
            _ when shotId.StartsWith("entity_deposit") => 7f,
            _ => 11f
        };

        switch (shotId)
        {
            case "entity_worker_idle":
                StageRobotPair(arena, container, spot, right, RobotType.Worker, null);
                break;
            case "entity_worker_carrying_wood":
                StageRobotPair(arena, container, spot, right, RobotType.Worker, RawResourceType.Wood);
                break;
            case "entity_worker_carrying_ore":
                StageRobotPair(arena, container, spot, right, RobotType.Worker, RawResourceType.Ore);
                break;
            case "entity_worker_carrying_crystal":
                StageRobotPair(arena, container, spot, right, RobotType.Worker, RawResourceType.Crystal);
                break;
            case "entity_combat_robot":
                StageRobotPair(arena, container, spot, right, RobotType.CombatRobot, null);
                break;
            case "entity_hq":
                StageBuildingPair(arena, container, spot, right, BuildingType.HQ, ConstructionLook.Complete);
                break;
            case "entity_wood_station":
                StageBuildingPair(arena, container, spot, right, BuildingType.WoodStation, ConstructionLook.Complete);
                break;
            case "entity_ore_station":
                StageBuildingPair(arena, container, spot, right, BuildingType.OreStation, ConstructionLook.Complete);
                break;
            case "entity_crystal_station":
                StageBuildingPair(arena, container, spot, right, BuildingType.CrystalStation, ConstructionLook.Complete);
                break;
            case "entity_metal_factory":
                StageBuildingPair(arena, container, spot, right, BuildingType.MetalFactory, ConstructionLook.Complete);
                break;
            case "entity_munitions_factory":
                StageBuildingPair(arena, container, spot, right, BuildingType.MunitionsFactory, ConstructionLook.Complete);
                break;
            case "entity_robot_factory":
                StageBuildingPair(arena, container, spot, right, BuildingType.RobotFactory, ConstructionLook.Complete);
                break;
            case "entity_turret":
                StageBuildingPair(arena, container, spot, right, BuildingType.Turret, ConstructionLook.Complete);
                break;
            case "entity_construction_site_0":
                StageBuildingPair(arena, container, spot, right, BuildingType.WoodStation, ConstructionLook.Started);
                break;
            case "entity_construction_site_50":
                StageBuildingPair(arena, container, spot, right, BuildingType.WoodStation, ConstructionLook.Half);
                break;
            case "entity_construction_site_damaged":
                StageBuildingPair(arena, container, spot, right, BuildingType.WoodStation, ConstructionLook.Damaged);
                break;
            case "entity_deposit_wood":
                StageDeposits(container, spot, right, RawResourceType.Wood);
                break;
            case "entity_deposit_ore":
                StageDeposits(container, spot, right, RawResourceType.Ore);
                break;
            case "entity_deposit_crystal":
                StageDeposits(container, spot, right, RawResourceType.Crystal);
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

    private static void StageRobotPair(
        ArenaBuildResult arena,
        Node3D container,
        Vector3 spot,
        Vector3 right,
        RobotType type,
        RawResourceType? cargo)
    {
        float halfGap = type == RobotType.CombatRobot ? 1.4f : 1.2f;
        // Face the camera so both robots show their fronts.
        float yaw = arena.CameraController.GlobalRotation.Y;
        foreach ((SideId side, float sign) in new[] { (SideId.Cyan, -1f), (SideId.Orange, 1f) })
        {
            Robot robot = ArenaBuilder.CreateRobotNode(
                side, type, spot + right * (halfGap * sign), yaw, arena.Config, container);
            if (cargo.HasValue && robot.Worker != null)
            {
                robot.Worker.ApplyReplicatedState(WorkerState.MovingToStation, cargo.Value, robot.Worker.CarryCapacity, null);
            }
        }
    }

    private static void StageBuildingPair(
        ArenaBuildResult arena,
        Node3D container,
        Vector3 spot,
        Vector3 right,
        BuildingType type,
        ConstructionLook look)
    {
        Vector2 footprint = BuildingCatalog.GetFootprintSize(type);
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
                    building.ApplyReplicatedState(building.MaxHp, building.MaxHp, underConstruction: true, progress: 0.5f);
                    break;
                case ConstructionLook.Damaged:
                    building.ApplyReplicatedState(building.MaxHp, building.MaxHp, underConstruction: true, progress: 0.5f);
                    building.TakeDamage(Mathf.RoundToInt(building.MaxHp * 0.55f));
                    break;
            }

            // Health bars stay live so they billboard to the camera like in a match.
            if (building.WorldHealthBar != null)
            {
                building.WorldHealthBar.ProcessMode = Node.ProcessModeEnum.Always;
            }
        }
    }

    private static void StageDeposits(Node3D container, Vector3 spot, Vector3 right, RawResourceType type)
    {
        Vector3 forward = right.Cross(Vector3.Up).Normalized();
        Vector3[] offsets =
        {
            right * -1.6f,
            right * 1.6f,
            forward * 1.4f
        };

        GoodDefinition definition = Deposit.GetGoodDefinition(type);
        for (int i = 0; i < offsets.Length; i++)
        {
            Deposit deposit = DepositSpawner.CreateDeposit(type, definition, spot + offsets[i], 35f * i, 1f, container, 900 + i);
            deposit.SetPlayerVisibility(VisibilityState.Visible, reveal: true);
        }
    }
}

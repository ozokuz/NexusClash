using System.Linq;
using Godot;
using NexusClash.Entities.Buildings.GreatWheel;
using NexusClash.Entities.Deposits;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Power;
using NexusClash.World;
using static NexusClash.Tools.LogisticsStaging;

namespace NexusClash.Tools;

/// <summary>
/// Shots of the models that Long Combined studies with and that its technologies build, before its systems place
/// them, with what each can show. Part of <see cref="ParityShotStaging"/>; it holds no rules.
/// </summary>
internal static class ResearchStaging
{
    public const string StudyShot = "entity_research_study";
    public const string StudyBacksShot = "entity_research_study_backs";

    public const string WorksShot = "entity_research_works";
    public const string WorksBacksShot = "entity_research_works_backs";
    public const string SignsShot = "entity_research_signs";

    public const string LaterShot = "entity_research_later";
    public const string LaterBacksShot = "entity_research_later_backs";
    public const string DomeShot = "entity_research_dome";

    private const string Signs = "res://Game/Entities/Signs/";
    private const string Buildings = "res://Game/Entities/Buildings/";

    /// <summary>How far the camera is from what <paramref name="shotId"/> shows; null for a shot of another staging.</summary>
    public static float? DistanceOf(string shotId) => shotId switch
    {
        StudyShot or StudyBacksShot => 26f,
        WorksShot or WorksBacksShot => 30f,
        SignsShot => 13f,
        LaterShot or LaterBacksShot => 28f,
        DomeShot => 30f,
        _ => null,
    };

    public static void Stage(ArenaBuildResult arena, Node3D container, Vector3 spot, string shotId)
    {
        if (DistanceOf(shotId) is null)
        {
            return;
        }

        foreach (Deposit deposit in arena.MatchController.Deposits.Where(deposit => deposit.GlobalPosition.DistanceTo(spot) < 22f))
        {
            deposit.Visible = false;
        }

        switch (shotId)
        {
            case StudyShot:
            case StudyBacksShot:
                StageStudy(arena, container, spot, shotId == StudyBacksShot ? 180f : 0f);
                break;
            case WorksShot:
            case WorksBacksShot:
                StageWorks(arena, container, spot, shotId == WorksBacksShot ? 180f : 0f);
                break;
            case SignsShot:
                StageSigns(arena, container, spot);
                break;
            case LaterShot:
            case LaterBacksShot:
                StageLater(arena, container, spot, shotId == LaterBacksShot ? 180f : 0f);
                break;
            case DomeShot:
                StageDomes(container, spot);
                break;
        }
    }

    /// <summary>Every place of study, from the default camera and from in front, with what each can show in a second row.</summary>
    private static void StageStudy(ArenaBuildResult arena, Node3D container, Vector3 spot, float yaw)
    {
        Vector3 At(float x, float z) => spot + new Vector3(x, 0f, z);
        Node3D hall = Add(container, Buildings + "StudyHall/study_hall.tscn", At(-9f, -4f), yaw, SideId.Cyan);
        Person(arena, container, Part<Node3D>(hall, "DeskPoint1"), SideId.Cyan);
        Person(arena, container, Part<Node3D>(hall, "DoorPoint"), SideId.Cyan);
        Add(container, Buildings + "StudyHall/great_study_hall.tscn", At(-3.5f, -4f), yaw, SideId.Orange);
        Add(container, Buildings + "Observatory/observatory.tscn", At(1.5f, -4f), yaw, SideId.Cyan);
        Node3D shut = Add(container, Buildings + "Observatory/observatory.tscn", At(6f, -4f), yaw, SideId.Orange);
        Part<Node3D>(shut, "Shutter").Visible = true;
        Part<Node3D>(shut, "Telescope").Visible = false;
        Part<Node3D>(shut, "Dome").RotationDegrees = new Vector3(0f, 40f, 0f);

        Node3D open = Add(container, Buildings + "ArchiveVault/archive_vault.tscn", At(-9f, 2f), yaw, SideId.Orange);
        Part<Node3D>(open, "Door").RotationDegrees = new Vector3(0f, 165f, 0f);
        Part<Node3D>(open, "Full").Visible = false;
        Add(container, Buildings + "ArchiveVault/archive_vault_rock.tscn", At(-3.5f, 2f), yaw, SideId.Cyan);
        Add(container, Buildings + "TestingRange/testing_range.tscn", At(2.5f, 2f), yaw, SideId.Cyan);
        Node3D engine = Add(container, Buildings + "TestingRange/testing_range.tscn", At(8.5f, 2f), yaw, SideId.Orange);
        Part<Node3D>(engine, "Gun").Visible = false;
        Part<Node3D>(engine, "Engine").Visible = true;

        Node3D laboratory = Add(container, Buildings + "FieldLaboratory/field_laboratory.tscn", At(10f, -4f), yaw, SideId.Cyan);
        Person(arena, container, Part<Node3D>(laboratory, "ScopePoint"), SideId.Cyan);
        Node3D packed = Add(container, Buildings + "FieldLaboratory/field_laboratory_packed.tscn", At(-6f, 6f), yaw + 90f, SideId.Cyan);
        Person(arena, container, Part<Node3D>(packed, "CarryPoint1"), SideId.Cyan);
        Person(arena, container, Part<Node3D>(packed, "CarryPoint2"), SideId.Cyan);
        Node3D parcels = Add(container, "res://Game/Entities/Parcels/parcels.tscn", At(-5f, 6f), 0f, SideId.Cyan);
        Paint(Part<Node3D>(parcels, "Paper"), "clothes");
        Paint(Part<Node3D>(parcels, "Sample"), "metal");
    }

    /// <summary>What the first technologies build: at work in one half, locked, full, shut or fallen in the other.</summary>
    private static void StageWorks(ArenaBuildResult arena, Node3D container, Vector3 spot, float yaw)
    {
        Vector3 At(float x, float z) => spot + new Vector3(x, 0f, z);
        DriveSpot[] wheels = [DriveSpot.Water, DriveSpot.Wind, DriveSpot.Steam];
        for (int i = 0; i < wheels.Length; i++)
        {
            Part<WheelVisuals>(Add(container, Buildings + "GreatWheel/great_wheel.tscn", At(-13f + 4.2f * i, -7f), yaw, SideId.Cyan), "WheelVisuals").ShowAs(wheels[i], isLocked: false, runsWild: false);
            Part<WheelVisuals>(Add(container, Buildings + "GreatWheel/great_wheel.tscn", At(0.5f + 4.2f * i, -7f), yaw, SideId.Orange), "WheelVisuals").ShowAs(wheels[i], isLocked: true, runsWild: false);
        }

        for (int i = 0; i < 2; i++)
        {
            SideId side = i == 0 ? SideId.Cyan : SideId.Orange;
            Node3D boiler = Add(container, Buildings + "BoilerHouse/boiler_house.tscn", At(-13f + 4.2f * i, -2f), yaw, side);
            foreach (Node3D needle in boiler.FindChildren("Needle", owned: false).Cast<Node3D>())
            {
                needle.RotationDegrees = new Vector3(0f, 0f, i == 0 ? 60f : -110f);
            }

            Part<Node3D>(boiler, "Crack").Visible = i == 1;
            Node3D camp = Add(container, Buildings + "FieldCamp/field_camp.tscn", At(4.6f + 4.2f * i, -2f), yaw, side);
            Part<Node3D>(camp, "Fire").Visible = i == 0;
            Part<Node3D>(camp, "Flaps").Visible = i == 1;
            string[] catchers = ["pole", "basin", "net"];
            for (int k = 0; k < catchers.Length; k++)
            {
                Node3D catcher = Add(container, Buildings + $"StormCatchers/storm_{catchers[k]}.tscn", At(-13f + 2.6f * k + 8f * i, 2f), yaw, side);
                Part<Node3D>(catcher, "Full").Visible = i == 1;
            }

            Add(container, Buildings + "LeeWall/lee_wall.tscn", At(5.5f + 4f * i, 2f), yaw, SideId.Cyan);
        }

        Node3D pit = Add(container, Buildings + "DeepPit/deep_pit.tscn", At(-4.4f, -2f), yaw, SideId.Cyan);
        Paint(Part<Node3D>(pit, "Ore"), "ore");
        Paint(Part<Node3D>(pit, "Cage"), "ore");
        Add(container, Buildings + "DeepPit/deep_pit_fallen.tscn", At(-0.2f, -2f), yaw, SideId.Cyan);
        Add(container, Buildings + "CommonStore/common_store.tscn", At(-11f, 7f), yaw, SideId.Cyan);
        Node3D shelves = Add(container, Buildings + "Waystation/waystation.tscn", At(-6f, 6f), yaw, SideId.Orange);
        string[] goods = ["metal", "bread", "coal"];
        for (int i = 0; i < goods.Length; i++)
        {
            for (int k = 1; k <= 2; k++)
            {
                Node3D parcel = Add(Part<Node3D>(shelves, $"Shelf{i + 1}").GetNode<Node3D>($"GoodsPoint{k}"), "res://Game/Entities/Parcels/parcel_crate.glb", Vector3.Zero, 0f, SideId.Cyan);
                Paint(parcel, goods[i]);
            }
        }

        Node3D drill = Add(container, Buildings + "SoundingLine/sounding_line.tscn", At(-2.6f, 6f), yaw, SideId.Cyan);
        Part<Node3D>(drill, "Weight").Position = new Vector3(0f, 0.9f, 0f);
        Person(arena, container, Part<Node3D>(drill, "CrewPoint1"), SideId.Cyan);
        Paint(Add(container, Buildings + "SoundingLine/buried_deposit.tscn", At(0.6f, 6f), yaw, SideId.Cyan), "sulphur");
        for (int i = 0; i < 2; i++)
        {
            SetLamp(Add(container, Buildings + "BorderStone/border_stone.tscn", At(3.4f + 1.8f * i, 6f), yaw, SideId.Orange), i == 1);
        }

        Node3D house = Add(container, Buildings + "House/house.tscn", At(9.5f, 6f), yaw, SideId.Cyan);
        Node3D hatch = Add(house, Buildings + "StormCellar/storm_cellar.tscn", new Vector3(-2f, 0f, 0f), -90f, SideId.Cyan);
        Part<Node3D>(hatch, "LeafLeft").RotationDegrees = new Vector3(0f, 0f, 120f);
        Part<Node3D>(hatch, "LeafRight").RotationDegrees = new Vector3(0f, 0f, 120f);
        Add(house, Buildings + "StormCellar/storm_cellar.tscn", new Vector3(2f, 0f, 0f), 90f, SideId.Cyan);
    }

    /// <summary>The small things that show a technology at work, close up.</summary>
    private static void StageSigns(ArenaBuildResult arena, Node3D container, Vector3 spot)
    {
        Vector3 At(float x, float z) => spot + new Vector3(x, 0f, z);
        string[] signs = ["swing_sign", "contract_sign", "post_sign", "rush_sign"];
        for (int i = 0; i < signs.Length; i++)
        {
            Add(container, $"{Signs}{signs[i]}.tscn", At(4f - 1.6f * i, -1.5f), 180f, SideId.Cyan);
        }

        string[] rations = ["Short", "Normal", "Feast"];
        for (int i = 0; i < rations.Length; i++)
        {
            Node3D sign = Add(container, Signs + "ration_sign.tscn", At(4f - 1.4f * i, 0.8f), 180f, SideId.Cyan);
            foreach (string ration in rations)
            {
                Part<Node3D>(sign, ration).Visible = ration == rations[i];
            }
        }

        Node3D cart = Add(container, "res://Game/Entities/Carts/cart.tscn", At(-2f, 1.6f), 90f, SideId.Cyan);
        Add(cart, Signs + "convoy_pennant.tscn", new Vector3(-0.185f, 0.42f, -0.4f), 0f, SideId.Cyan);
        ArenaBuilder.CreateUnitNode(SideId.Cyan, new DefinitionId("human_worker"), At(-3.4f, -0.4f), 0f, arena.Config, container);
        Add(container, Signs + "levy_pitchfork.tscn", At(-3.1f, -0.1f) + Vector3.Up * 0.5f, 0f, SideId.Cyan);
        Add(container, Buildings + "SoundingLine/sounding_line_packed.tscn", At(-0.2f, 1.6f), 0f, SideId.Cyan);
    }

    /// <summary>What the later technologies build, with what each can show. A hoist stands on a block as high as a Cliff.</summary>
    private static void StageLater(ArenaBuildResult arena, Node3D container, Vector3 spot, float yaw)
    {
        Vector3 At(float x, float z) => spot + new Vector3(x, 0f, z);
        Add(container, Buildings + "EverburningFurnace/everburning_furnace.tscn", At(-11f, -5.5f), yaw, SideId.Cyan);
        Node3D cold = Add(container, Buildings + "EverburningFurnace/everburning_furnace.tscn", At(-5f, -5.5f), yaw, SideId.Orange);
        SetLamp(cold, false);
        Part<Node3D>(cold, "Cracks").Visible = true;
        Node3D engine = Add(container, Buildings + "WeatherEngine/weather_engine.tscn", At(1.5f, -5.5f), yaw, SideId.Cyan);
        Part<Node3D>(engine, "LeverNow").RotationDegrees = new Vector3(45f, 0f, 0f);
        Node3D table = Add(container, Buildings + "Assembly/assembly_table.tscn", At(7.5f, -5.5f), yaw, SideId.Orange);
        Part<Node3D>(table, "Law").Visible = true;
        for (int i = 1; i <= 8; i += 2)
        {
            Person(arena, container, Part<Node3D>(table, $"SeatPoint{i}"), i > 4 ? SideId.Cyan : SideId.Orange);
        }

        var cliff = new MeshInstance3D { Mesh = new BoxMesh { Size = new Vector3(3f, 2f, 3f) } };
        container.AddChild(cliff);
        cliff.Position = At(-11.5f, 1.5f) + Vector3.Up;
        Node3D hoist = Add(container, Buildings + "CliffHoist/cliff_hoist.tscn", cliff.Position + Vector3.Up + (yaw == 0f ? Vector3.Back : Vector3.Forward) * 0.5f, yaw, SideId.Cyan);
        Part<Node3D>(hoist, "Rope").Scale = new Vector3(1f, 3f, 1f);
        Part<Node3D>(hoist, "Platform").Position += Vector3.Down * 0.95f;
        Paint(Add(Part<Node3D>(hoist, "LoadPoint"), "res://Game/Entities/Parcels/parcel_crate.glb", Vector3.Zero, 0f, SideId.Cyan), "metal");
        Add(container, Buildings + "CliffHoist/hoist_landing.tscn", hoist.Position + (yaw == 0f ? Vector3.Back : Vector3.Forward) * 1.65f + Vector3.Down * 2f, yaw, SideId.Cyan);

        Node3D mast = Add(container, Buildings + "BalloonMast/balloon_mast.tscn", At(-7.5f, 1.5f), yaw, SideId.Cyan);
        Add(container, Buildings + "BalloonMast/balloon.tscn", Part<Node3D>(mast, "MoorPoint").GlobalPosition, yaw, SideId.Cyan);
        Node3D balloon = Add(container, Buildings + "BalloonMast/balloon.tscn", At(-3.5f, 1.5f) + Vector3.Up * 2.5f, 90f, SideId.Orange);
        Paint(Add(Part<Node3D>(balloon, "LoadPoint"), "res://Game/Entities/Parcels/parcel_crate.glb", Vector3.Zero, 0f, SideId.Cyan), "coal");
        Add(container, Buildings + "BalloonMast/balloon_fallen.tscn", At(-0.5f, 1.5f), yaw, SideId.Orange);

        string pipes = Buildings + "BuriedPipe/";
        Paint(Add(container, pipes + "pipe_end.tscn", At(2.5f, 0.5f), 0f, SideId.Cyan), "water");
        Add(container, pipes + "trench_straight.glb", At(2.5f, 1.5f), 0f, SideId.Cyan);
        Add(container, pipes + "trench_turn.glb", At(2.5f, 2.5f), 90f, SideId.Cyan);
        Add(container, pipes + "trench_straight.glb", At(3.5f, 2.5f), 90f, SideId.Cyan);
        Add(container, pipes + "trench_end.glb", At(4.5f, 2.5f), -90f, SideId.Cyan);

        Node3D market = Add(container, Buildings + "MarketPost/market_post.tscn", At(9f, 1.5f), yaw, SideId.Cyan);
        Add(market, Buildings + "MarketPost/free_port.tscn", Vector3.Zero, 0f, SideId.Cyan);
        for (int i = 0; i < 8; i++)
        {
            Add(container, Buildings + "MarketPost/port_marker.tscn", At(9f, 1.5f) + Vector3.Forward.Rotated(Vector3.Up, i * Mathf.Pi / 4f) * 3.6f, 0f, SideId.Cyan);
        }

        string[] steps = ["Sown", "Growing", "Ripe", "Rotten"];
        for (int i = 0; i < 12; i++)
        {
            Node3D weeds = Add(container, "res://Game/Entities/Crops/stormweed.tscn", At(-12f + (i / 3 * 1.6f), 6f + (i % 3)), 0f, SideId.Cyan);
            for (int k = 0; k < steps.Length; k++)
            {
                Node3D step = Part<Node3D>(weeds, steps[k]);
                step.Visible = k == i / 3;
                step.Position = Vector3.Zero;
            }
        }

        Node3D stretcher = Add(container, "res://Game/Entities/Carried/stretcher.tscn", At(-3.5f, 6f), 60f, SideId.Cyan);
        Part<Node3D>(stretcher, "Blanket").Visible = true;
        Person(arena, container, Part<Node3D>(stretcher, "CarryPoint1"), SideId.Cyan);
        Person(arena, container, Part<Node3D>(stretcher, "CarryPoint2"), SideId.Cyan);
        string[] things = ["master_sign.tscn", "pattern_kit.tscn", "ear_trumpet.tscn", "envoy_flag.tscn", "powder_charge.tscn"];
        for (int i = 0; i < things.Length; i++)
        {
            Add(container, Signs + things[i], At(-1f + 1.5f * i, 6f), yaw, SideId.Orange);
        }

        Node3D cart = Add(container, "res://Game/Entities/Carts/cart.tscn", At(7f, 6.4f), 90f, SideId.Cyan);
        Add(cart, Signs + "marque_hook.tscn", new Vector3(-0.185f, 0.42f, -0.4f), 0f, SideId.Orange);
    }

    /// <summary>The Great Dome over a few Houses, whole with one gate open, and broken.</summary>
    private static void StageDomes(Node3D container, Vector3 spot)
    {
        for (int i = 0; i < 2; i++)
        {
            Vector3 middle = spot + new Vector3(-6.5f + 13f * i, 0f, 0f);
            Node3D dome = Add(container, Buildings + "GreatDome/great_dome.tscn", middle, 0f, i == 0 ? SideId.Cyan : SideId.Orange);
            Part<Node3D>(dome, "Glass").Visible = i == 0;
            Part<Node3D>(dome, "GlassBroken").Visible = i == 1;
            SetLamp(dome, i == 0);
            Node3D gate = Part<Node3D>(dome, "GateFront");
            Part<Node3D>(gate, "LeafLeft").RotationDegrees = new Vector3(0f, 100f, 0f);
            Part<Node3D>(gate, "LeafRight").RotationDegrees = new Vector3(0f, -100f, 0f);
            foreach ((float x, float z) in new[] { (-2.4f, -1.8f), (2.2f, -1.8f), (-2.2f, 2f), (2.2f, 2f) })
            {
                Add(container, Buildings + "House/house.tscn", middle + new Vector3(x, 0f, z), 0f, i == 0 ? SideId.Cyan : SideId.Orange);
            }
        }
    }

    private static void Person(ArenaBuildResult arena, Node3D container, Node3D at, SideId side) =>
        ArenaBuilder.CreateUnitNode(side, new DefinitionId("human_worker"), at.GlobalPosition, at.GlobalRotation.Y + Mathf.Pi, arena.Config, container);
}

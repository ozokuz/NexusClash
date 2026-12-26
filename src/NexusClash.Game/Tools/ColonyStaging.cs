using System.Linq;
using Godot;
using NexusClash.Data;
using NexusClash.Entities.Deposits;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Fog;
using NexusClash.World;
using static NexusClash.Tools.LogisticsStaging;

namespace NexusClash.Tools;

/// <summary>
/// Shots of the models that the people of Long Combined live by, before its systems place them: a town from the
/// default camera, from in front and from behind, a camp on the Mineral Planet, and what each model can show.
/// Part of <see cref="ParityShotStaging"/>; it holds no rules.
/// </summary>
internal static class ColonyStaging
{
    public const string ForestShot = "entity_colony_forest";
    public const string BacksShot = "entity_colony_backs";
    public const string MineralShot = "entity_colony_mineral";
    public const string StatesShot = "entity_colony_states";
    public const string CloseShot = "entity_colony_close";

    private const string Buildings = "res://Game/Entities/Buildings/";
    private static readonly string[] _phases = ["Calm", "Omen", "Storm"];

    public static void StageTown(ArenaBuildResult arena, Node3D container, Vector3 spot, bool fromBehind)
    {
        ClearDeposits(arena, spot, 20f);
        float yaw = fromBehind ? 180f : 0f;
        (string Scene, float X, float Z, SideId Side)[] town =
        [
            ("Granary/granary", -9f, -6.5f, SideId.Cyan), ("Shelter/shelter", -3.5f, -7f, SideId.Orange),
            ("Commons/commons", 2.5f, -6.5f, SideId.Cyan), ("Infirmary/infirmary", 8.5f, -7f, SideId.Orange),
            ("WeatherVane/weather_vane", 12.5f, -6f, SideId.Cyan), ("MarketPost/market_post", -9f, 0f, SideId.Orange),
            ("Farm/farm", 9f, 0f, SideId.Cyan), ("Watchtower/watchtower", -4f, -0.5f, SideId.Cyan),
            ("RoadGate/road_gate", 0f, 0.5f, SideId.Orange), ("LightningRod/lightning_rod", 4f, -0.5f, SideId.Cyan),
            ("Bakery/bakery", 6f, 7f, SideId.Cyan),
        ];
        foreach ((string scene, float x, float z, SideId side) in town)
        {
            Node3D node = Add(container, $"{Buildings}{scene}.tscn", spot + new Vector3(x, 0f, z), yaw, side);
            if (scene == "Commons/commons")
            {
                FillShelf(node);
            }
            else if (scene == "WeatherVane/weather_vane")
            {
                ShowPhase(node, 1);
            }
        }

        for (int i = 0; i < 3; i++)
        {
            House(container, spot + new Vector3(-9f + 4.2f * i, 0f, 6.5f), yaw, i, i == 1 ? SideId.Orange : SideId.Cyan);
            Person(arena, container, spot + new Vector3(-7f + 4.2f * i, 0f, 3.6f), i % 2 == 0 ? SideId.Cyan : SideId.Orange);
        }

        Trees(arena, container, spot + new Vector3(10.5f, 0f, 5.5f), 1.4f);
    }

    /// <summary>A camp that carries its air: three Air Posts, one of them out of Ice, and what feeds and mends it.</summary>
    public static void StageMineral(ArenaBuildResult arena, Node3D container, Vector3 spot)
    {
        ClearDeposits(arena, spot, 16f);
        (string Scene, float X, float Z)[] camp =
        [
            ("IceMelter/ice_melter", 9.5f, 2.5f), ("PasteVats/paste_vats", -2.5f, -5.5f), ("Hothouse/hothouse", 4f, -5.5f),
            ("Infirmary/service_bay", -7f, 2f), ("Watchtower/watchtower", 9f, -3f), ("Shelter/shelter_rock", 5f, 2.5f),
        ];
        foreach ((string scene, float x, float z) in camp)
        {
            Add(container, $"{Buildings}{scene}.tscn", spot + new Vector3(x, 0f, z), 0f, SideId.Orange);
        }

        for (int i = 0; i < 3; i++)
        {
            Node3D post = Add(container, Buildings + "AirPost/air_post.tscn", spot + new Vector3(-3f + 2.6f * i, 0f, 2f), 90f * i, SideId.Cyan);
            Part<Node3D>(post, "Ice").Scale = new Vector3(1f, i == 1 ? 0.4f : 1f, 1f);
            if (i == 2)
            {
                Part<Node3D>(post, "Ice").Visible = false;
                SetLamp(post, false);
            }

            Person(arena, container, Part<Node3D>(post, "BreathPoint1").GlobalPosition, SideId.Cyan);
        }

        for (int i = 0; i < 4; i++)
        {
            Vector3 pad = spot + new Vector3(-8.35f + 0.9f * i, 0f, 2.7f);
            if (i != 1)
            {
                ArenaBuilder.CreateUnitNode(SideId.Orange, UnitIds.Worker, pad, 0f, arena.Config, container);
            }
        }
    }

    /// <summary>What the models show: Shelters open, shut and bigger, the three phases, gates, shelves and stocks.</summary>
    public static void StageStates(ArenaBuildResult arena, Node3D container, Vector3 spot)
    {
        ClearDeposits(arena, spot, 18f);
        for (int i = 0; i < 3; i++)
        {
            Node3D shelter = Add(container, Buildings + "Shelter/shelter.tscn", spot + new Vector3(-9.5f + 4.6f * i, 0f, -5.5f), 0f, SideId.Cyan);
            Part<Node3D>(shelter, "Door").RotationDegrees = new Vector3(0f, i == 1 ? 0f : -115f, 0f);
            Part<Node3D>(shelter, "Model").Visible = i < 2;
            Part<Node3D>(shelter, "ModelBigger").Visible = i == 2;
            SetLamp(shelter, i != 1);
            Part<Node3D>(shelter, "Bell").RotationDegrees = new Vector3(0f, 0f, 25f * i);

            Node3D vane = Add(container, Buildings + "WeatherVane/weather_vane.tscn", spot + new Vector3(4f + 3f * i, 0f, -5.5f), 0f, SideId.Cyan);
            ShowPhase(vane, i);
            Part<Node3D>(vane, "Arrow").RotationDegrees = new Vector3(0f, 60f * i, 0f);

            Node3D gate = Add(container, Buildings + "RoadGate/road_gate.tscn", spot + new Vector3(-10f + 3.6f * i, 0f, 6f), 0f, SideId.Orange);
            Part<Node3D>(gate, "Beam").RotationDegrees = new Vector3(0f, 0f, i == 1 ? 80f : 0f);
            Part<Node3D>(gate, "Beam").Visible = i < 2;
            Part<Node3D>(gate, "BeamBroken").Visible = i == 2;
            Part<Node3D>(gate, "LampShut").Visible = i == 0;
            Part<Node3D>(gate, "LampOpen").Visible = i == 1;

            Node3D commons = Add(container, Buildings + "Commons/commons.tscn", spot + new Vector3(-9f + 5.6f * i, 0f, 0.5f), 0f, SideId.Cyan);
            if (i == 0)
            {
                FillShelf(commons);
            }

            Part<Node3D>(commons, "Cover").Visible = i == 2;
        }

        Node3D granary = Add(container, Buildings + "Granary/granary.tscn", spot + new Vector3(7f, 0f, 0f), 0f, SideId.Orange);
        Part<Node3D>(granary, "Half").Visible = false;
        Part<Node3D>(granary, "Full").Visible = false;
        Add(container, Buildings + "Granary/granary.tscn", spot + new Vector3(11.5f, 0f, 0f), 0f, SideId.Orange);
        Node3D market = Add(container, Buildings + "MarketPost/market_post.tscn", spot + new Vector3(4f, 0f, 5.5f), 0f, SideId.Cyan);
        SideId[] guests = [SideId.Orange, SideId.Lime, SideId.Magenta];
        for (int i = 0; i < guests.Length; i++)
        {
            Add(Part<Node3D>(market, $"GuestFlagPoint{i + 1}"), Buildings + "MarketPost/guest_flag.tscn", Vector3.Zero, 0f, guests[i]);
        }

        Add(container, Buildings + "Infirmary/infirmary.tscn", spot + new Vector3(9f, 0f, 5.5f), 0f, SideId.Cyan);
    }

    /// <summary>The three Houses, the bell of an HQ and a tree in every step of its growth, close up.</summary>
    public static void StageClose(ArenaBuildResult arena, Node3D container, Vector3 spot)
    {
        ClearDeposits(arena, spot, 12f);
        for (int i = 0; i < 3; i++)
        {
            House(container, spot + new Vector3(-4.4f + 3.6f * i, 0f, -1.6f), 0f, i, SideId.Cyan);
        }

        Add(container, Buildings + "StormBell/storm_bell.tscn", spot + new Vector3(5.6f, 0f, -1.4f), 0f, SideId.Cyan);
        Person(arena, container, spot + new Vector3(5.6f, 0f, -0.5f), SideId.Cyan);
        Trees(arena, container, spot + new Vector3(-3.5f, 0f, 2.4f), 1.4f);
    }

    private static void House(Node3D container, Vector3 at, float yaw, int upgrade, SideId side)
    {
        Node3D house = Add(container, Buildings + "House/house.tscn", at, yaw, side);
        Part<MeshInstance3D>(house, "Roof").MaterialOverride = SidePaletteResource.Default.Of(side).BuildingMaterial;
        if (upgrade == 0)
        {
            return;
        }

        Part<Node3D>(house, "Chimney").Visible = false;
        Part<Node3D>(house, "Roof").Visible = upgrade == 2;
        Add(house, Buildings + $"House/house_{(upgrade == 1 ? "upper_floor" : "stove")}.tscn", Vector3.Zero, 0f, side);
    }

    private static void FillShelf(Node3D commons)
    {
        (string Kind, string Good)[] rows = [("Loaves", "bread"), ("Cloth", "clothes"), ("Bottles", "brandy"), ("Jewels", "jewels")];
        for (int i = 0; i < rows.Length; i++)
        {
            Node3D row = Part<Node3D>(commons, $"Row{i + 1}");
            Part<Node3D>(row, "Blank").Visible = false;
            if (i == 1)
            {
                continue; // The empty row that is worse than no row.
            }

            Part<Node3D>(row, rows[i].Kind).Visible = true;
            Paint(Part<Node3D>(row, rows[i].Kind), rows[i].Good);
        }
    }

    private static void ShowPhase(Node3D vane, int phase)
    {
        for (int i = 0; i < _phases.Length; i++)
        {
            SetLamp(Part<Node3D>(vane, "Lamp" + _phases[i]), i == phase);
        }
    }

    private static void Trees(ArenaBuildResult arena, Node3D container, Vector3 at, float apart)
    {
        Node3D steps = Add(container, "res://Game/Entities/Deposits/Growth/tree_growth.tscn", at, 0f, SideId.Cyan);
        for (int i = 0; i < steps.GetChildCount(); i++)
        {
            steps.GetChild<Node3D>(i).Position = new Vector3(apart * i, 0f, 0f);
        }

        var grown = Deposit.Instantiate(StagedGoods.Wood);
        container.AddChild(grown);
        grown.GlobalPosition = at + Vector3.Right * (apart * steps.GetChildCount());
        grown.SetPlayerVisibility(VisibilityState.Visible, reveal: true);
    }

    private static void Person(ArenaBuildResult arena, Node3D container, Vector3 at, SideId side) =>
        ArenaBuilder.CreateUnitNode(side, new DefinitionId("human_worker"), at, Mathf.Pi, arena.Config, container);

    private static void ClearDeposits(ArenaBuildResult arena, Vector3 spot, float radius)
    {
        foreach (Deposit deposit in arena.MatchController.Deposits.Where(deposit => deposit.GlobalPosition.DistanceTo(spot) < radius))
        {
            deposit.Visible = false;
        }
    }
}

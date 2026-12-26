using System.Collections.Generic;
using System.Linq;
using Godot;
using NexusClash.Data;
using NexusClash.Entities.Buildings;
using NexusClash.Entities.Deposits;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Systems.Goods;
using NexusClash.World;

namespace NexusClash.Tools;

/// <summary>
/// Shots of the models that Long Combined hauls and powers with, before its systems place them: a small town with
/// roads, Carts and a power network from the default camera in both worlds, every load and parcel close up, and
/// production buildings with each upgrade. Part of <see cref="ParityShotStaging"/>.
/// </summary>
internal static class LogisticsStaging
{
    public const string ForestShot = "entity_logistics_forest";
    public const string MineralShot = "entity_logistics_mineral";
    public const string CloseShot = "entity_logistics_goods";
    public const string UpgradesShot = "entity_logistics_upgrades";

    private const string Buildings = "res://Game/Entities/Buildings/";
    private const string Carts = "res://Game/Entities/Carts/";
    private const string Roads = "res://Game/World/Roads/";

    /// <summary>Roads by cell, one letter for each kind; an X is a crossing over the Rail-bed. North is up.</summary>
    private static readonly string[] _town =
    [
        "...dd...........pp......",
        "...d............p.......",
        "rrrXrrrrrrrrrrrrXrrrrr..",
        "...d............p....r..",
        "...ddddddddddpppppp..r..",
        "...d.....d......p....r..",
        "...d.....d......p....r..",
    ];

    private static readonly string[] _loads = ["Crates", "Sacks", "Barrels", "Logs", "Boards", "Heap", "Bars"];
    private static readonly string[] _loadGoods = ["rations", "grain", "water", "wood", "planks", "coal", "metal"];

    public static void StageTown(ArenaBuildResult arena, Node3D container, Vector3 spot)
    {
        // A cell of the Build grid is centred on half metres.
        Vector3 corner = new Vector3(Mathf.Floor(spot.X), 0f, Mathf.Floor(spot.Z)) + new Vector3(-11.5f, 0f, -3.5f);
        foreach (Deposit deposit in arena.MatchController.Deposits.Where(deposit => deposit.GlobalPosition.DistanceTo(spot) < 18f))
        {
            deposit.Visible = false;
        }

        LayRoads(container, corner);
        Add(container, Roads + "right_of_way.tscn", corner + new Vector3(9.42f, 0f, 4.42f), 90f, SideId.Cyan);

        Vector3 back = corner + new Vector3(0f, 0f, -1.5f);
        Node3D generator = Add(container, Buildings + "Generator/generator.tscn", back + new Vector3(1f, 0f, 8.5f) + Vector3.Left * 0.5f, 0f, SideId.Cyan);
        Node3D large = Add(container, Buildings + "Generator/generator_large.tscn", back + new Vector3(6.5f, 0f, -1f), 0f, SideId.Cyan);
        Add(container, Buildings + "CartYard/cart_yard.tscn", back + new Vector3(12.5f, 0f, -0.5f), 0f, SideId.Cyan);
        Add(container, Buildings + "ChargingStation/charging_station.tscn", back + new Vector3(6f, 0f, 8.5f), 0f, SideId.Cyan);
        Node3D dark = Add(container, Buildings + "ChargingStation/charging_station.tscn", back + new Vector3(12.5f, 0f, 9.5f), 0f, SideId.Orange);
        SetLamp(dark, false);
        Add(container, Buildings + "FrontDepot/front_depot.tscn", back + new Vector3(19f, 0f, 8f), 0f, SideId.Orange);
        Node3D store = Add(container, Buildings + "Accumulator/accumulator.tscn", back + new Vector3(19f, 0f, -0.5f), 0f, SideId.Cyan);
        Node3D low = Add(container, Buildings + "Accumulator/accumulator.tscn", back + new Vector3(21.5f, 0f, -0.5f), 0f, SideId.Orange);
        Part<Node3D>(low, "Lamp").Scale = new Vector3(1f, 0.3f, 1f);

        Node3D[] pylons =
        [
            Add(container, Buildings + "Pylon/pylon.tscn", back + new Vector3(1f, 0f, 0f), 0f, SideId.Cyan),
            Add(container, Buildings + "Pylon/pylon.tscn", back + new Vector3(9.5f, 0f, 0f), 0f, SideId.Cyan),
            Add(container, Buildings + "Pylon/pylon_high.tscn", back + new Vector3(16.5f, 0f, -2f), 0f, SideId.Cyan),
            Add(container, Buildings + "Pylon/pylon.tscn", back + new Vector3(19f, 0f, 5f), 0f, SideId.Orange),
        ];
        SetLamp(pylons[3], false);
        Wire(container, WirePoint(large), WirePoint(pylons[1]));
        Wire(container, WirePoint(pylons[0]), WirePoint(pylons[1]));
        Wire(container, WirePoint(pylons[1]), WirePoint(pylons[2]));
        Wire(container, WirePoint(pylons[2]), WirePoint(store));
        Wire(container, WirePoint(pylons[2]), WirePoint(pylons[3]));
        Wire(container, WirePoint(generator), WirePoint(pylons[0]));

        // Two files on the dirt road, and one Cart that broke down on the crossing.
        for (int i = 0; i < _loads.Length; i++)
        {
            Vector3 east = corner + new Vector3(4.2f + 1.7f * i + (i > 2 ? 1.2f : 0f), 0f, 4.23f);
            AddCart(arena, container, east, 90f, i, i % 2 == 0 ? SideId.Cyan : SideId.Orange);
            AddCart(arena, container, east + new Vector3(0.6f, 0f, -0.46f), -90f, i % 3 == 0 ? -1 : i, SideId.Cyan);
        }

        Node3D broken = Add(container, Carts + "cart_broken.tscn", corner + new Vector3(16f, 0f, 6.2f), 20f, SideId.Cyan);
        ShowLoad(broken, 3);
    }

    /// <summary>Every load in its Cart, an empty and a broken one, and every parcel in front, in the colour of a Good.</summary>
    public static void StageGoods(ArenaBuildResult arena, Node3D container, Vector3 spot)
    {
        for (int i = -1; i < _loads.Length; i++)
        {
            AddCart(arena, container, spot + new Vector3((i - 3.5f) * 1.15f, 0f, -1.4f), 0f, i, i % 2 == 0 ? SideId.Cyan : SideId.Orange);
        }

        Node3D broken = Add(container, Carts + "cart_broken.tscn", spot + new Vector3(4.6f, 0f, -1.4f), 0f, SideId.Cyan);
        ShowLoad(broken, 0);
        Node3D parcels = Add(container, "res://Game/Entities/Parcels/parcels.tscn", spot + new Vector3(-3f, 0f, 1.6f), 0f, SideId.Cyan);
        for (int i = 0; i < _loads.Length; i++)
        {
            Paint(parcels.GetChild(i), _loadGoods[i]);
        }
    }

    /// <summary>Production buildings of each size as they are, Bigger and Cleaner.</summary>
    public static void StageUpgrades(ArenaBuildResult arena, Node3D container, Vector3 spot)
    {
        string[] factories = ["sawmill", "glassworks", "bakery", "steelworks", "farm"];
        for (int i = 0; i < factories.Length; i++)
        {
            Vector2 footprint = BuildingCatalog.Default.Find(new DefinitionId(factories[i]))!.FootprintSize;
            for (int row = 0; row < 3; row++)
            {
                Vector3 at = spot + new Vector3((i - 2f) * 6.6f, 0f, (row - 1f) * 7f);
                Building building = ArenaBuilder.CreateBuildingNode(
                    $"Parity_{factories[i]}_{row}", at, SideId.Cyan, new DefinitionId(factories[i]), arena.Config, container, startUnderConstruction: false);
                if (row > 0)
                {
                    float x = (footprint.X * 0.5f - 0.7f) * (row == 1 ? -1f : 1f);
                    Add(building, Buildings + $"Upgrades/{(row == 1 ? "bigger" : "cleaner")}.tscn", new Vector3(x, 0f, 0.7f - footprint.Y * 0.5f), 0f, SideId.Cyan);
                }
            }
        }
    }

    private static void LayRoads(Node3D container, Vector3 corner)
    {
        Dictionary<char, Node> pieces = new()
        {
            ['d'] = GD.Load<PackedScene>(Roads + "dirt_road_pieces.tscn").Instantiate(),
            ['p'] = GD.Load<PackedScene>(Roads + "paved_road_pieces.tscn").Instantiate(),
            ['r'] = GD.Load<PackedScene>(Roads + "rail_bed_pieces.tscn").Instantiate(),
        };
        for (int z = 0; z < _town.Length; z++)
        {
            for (int x = 0; x < _town[z].Length; x++)
            {
                char kind = _town[z][x];
                if (kind == '.')
                {
                    continue;
                }

                // South, east, north and west, in the order in which a quarter turn takes them.
                bool rail = kind == 'r';
                bool[] open = [Meets(x, z + 1, rail), Meets(x + 1, z, rail), Meets(x, z - 1, rail), Meets(x - 1, z, rail)];
                (string piece, int turns) = kind == 'X' ? ("Crossing", 1) : PieceFor(open);
                var node = (Node3D)pieces[kind == 'X' ? 'r' : kind].GetNode(piece).Duplicate();
                container.AddChild(node);
                node.GlobalPosition = corner + new Vector3(x, 0f, z);
                node.RotationDegrees = new Vector3(0f, 90f * turns, 0f);
            }
        }

        foreach (Node library in pieces.Values)
        {
            library.Free();
        }
    }

    private static bool Meets(int x, int z, bool rail)
    {
        char other = z >= 0 && z < _town.Length && x >= 0 && x < _town[z].Length ? _town[z][x] : '.';
        return other == 'X' || (other != '.' && other == 'r' == rail);
    }

    /// <summary>The piece that opens to these sides, and how many quarter turns bring it there.</summary>
    private static (string Piece, int Turns) PieceFor(bool[] open)
    {
        (string Piece, bool[] Open)[] pieces =
        [
            ("Single", [false, false, false, false]), ("End", [true, false, false, false]), ("Straight", [true, false, true, false]),
            ("Turn", [true, true, false, false]), ("T", [true, true, false, true]), ("Cross", [true, true, true, true]),
        ];
        return (from piece in pieces
                from turns in Enumerable.Range(0, 4)
                where Enumerable.Range(0, 4).All(side => open[(side + turns) % 4] == piece.Open[side])
                select (piece.Piece, turns)).First();
    }

    private static void AddCart(ArenaBuildResult arena, Node3D container, Vector3 at, float yaw, int load, SideId side)
    {
        Node3D cart = Add(container, Carts + "cart.tscn", at, yaw, side);
        ShowLoad(cart, load);
        SetLamp(cart, load % 2 == 0);
        ArenaBuilder.CreateUnitNode(
            side, load % 2 == 0 ? UnitIds.Worker : new DefinitionId("human_worker"), Part<Node3D>(cart, "PullerPoint").GlobalPosition,
            Mathf.DegToRad(yaw), arena.Config, container);
    }

    private static void ShowLoad(Node3D cart, int load)
    {
        if (load < 0)
        {
            return;
        }

        Node3D node = Part<Node3D>(cart, _loads[load]);
        node.Visible = true;
        Paint(node, _loadGoods[load]);
    }

    internal static void Paint(Node model, string good) => Part<MeshInstance3D>(model, "Goods").MaterialOverride = new StandardMaterial3D
    {
        AlbedoColor = GoodCatalog.GetDefinition(new DefinitionId(good))!.BarColor,
        Roughness = 0.85f,
    };

    internal static void SetLamp(Node3D model, bool lit)
    {
        MeshInstance3D lamp = Part<MeshInstance3D>(model, "Lamp");
        lamp.MaterialOverride = lit ? null : new StandardMaterial3D { AlbedoColor = new Color(0.1f, 0.11f, 0.13f) };
    }

    internal static Node3D Add(Node3D parent, string scene, Vector3 at, float yaw, SideId side)
    {
        Node3D node = GD.Load<PackedScene>(scene).Instantiate<Node3D>();
        parent.AddChild(node);
        node.Position = at;
        node.RotationDegrees = new Vector3(0f, yaw, 0f);
        foreach (MeshInstance3D mesh in node.FindChildren("SideColor", nameof(MeshInstance3D), owned: false).Cast<MeshInstance3D>())
        {
            mesh.MaterialOverride = SidePaletteResource.Default.Of(side).BuildingMaterial;
        }

        return node;
    }

    /// <summary>The node of that name anywhere in an exported model or its scene.</summary>
    internal static T Part<T>(Node model, string name) where T : Node => (T)model.FindChild(name, owned: false);

    private static Vector3 WirePoint(Node3D building) => Part<Node3D>(building, "WirePoint").GlobalPosition;

    /// <summary>A sagging wire of straight pieces.</summary>
    private static void Wire(Node3D container, Vector3 from, Vector3 to)
    {
        const int Pieces = 8;
        var material = new StandardMaterial3D { AlbedoColor = new Color(0.08f, 0.08f, 0.1f) };
        Vector3 last = from;
        for (int i = 1; i <= Pieces; i++)
        {
            float t = i / (float)Pieces;
            Vector3 next = from.Lerp(to, t) + Vector3.Down * (from.DistanceTo(to) * 0.24f * t * (1f - t));
            var piece = new MeshInstance3D
            {
                Mesh = new BoxMesh { Size = new Vector3(0.05f, 0.05f, last.DistanceTo(next)) },
                MaterialOverride = material,
            };
            container.AddChild(piece);
            piece.LookAtFromPosition((last + next) / 2f, next, Vector3.Up);
            last = next;
        }
    }
}

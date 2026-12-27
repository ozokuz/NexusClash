using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using NexusClash.Entities.Deposits;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.World;
using static NexusClash.Tools.LogisticsStaging;

namespace NexusClash.Tools;

/// <summary>
/// Shots of the models of Map events, Glades and neutral peoples, before their systems place them. Part of
/// <see cref="ParityShotStaging"/>; it holds no rules, but shows how each scene is used.
/// </summary>
internal static partial class PlacesStaging
{
    private const string Prefix = "entity_places_";
    private const string Events = "res://Game/World/Events/";
    private const string Glades = "res://Game/World/Glades/";

    private delegate void Staging(ArenaBuildResult arena, Node3D container, Vector3 spot);

    private static readonly Dictionary<string, (float Distance, Staging Stage)> _shots = new()
    {
        [Prefix + "barge"] = (15f, StageBarge),
        [Prefix + "edge"] = (0f, (arena, container, spot) => StageEdge(arena, container, spot, "thicket")),
        [Prefix + "edge_mineral"] = (0f, (arena, container, spot) => StageEdge(arena, container, spot, "rockfall")),
        [Prefix + "covers_mineral"] = (20f, StageCovers),
        [Prefix + "quiet"] = (22f, (arena, container, spot) => StageRows(arena, container, spot, Quiet)),
        [Prefix + "perilous"] = (22f, (arena, container, spot) => StageRows(arena, container, spot, Perilous)),
        [Prefix + "forbidden"] = (25f, (arena, container, spot) => StageRows(arena, container, spot, Forbidden)),
        [Prefix + "long_events"] = (25f, (arena, container, spot) => StageRows(arena, container, spot, Long)),
        [Prefix + "walkers"] = (23f, (arena, container, spot) => StageRows(arena, container, spot, Walkers)),
        [Prefix + "peoples"] = (25f, (arena, container, spot) => StageRows(arena, container, spot, Settlements)),
        [Prefix + "chains"] = (23f, (arena, container, spot) => StageRows(arena, container, spot, Chains)),
        [Prefix + "short_events"] = (24f, (arena, container, spot) => StageRows(arena, container, spot, Short)),
    };

    public static IEnumerable<string> Shots => _shots.Keys;

    public static bool Has(string shotId) => _shots.ContainsKey(shotId);

    public static bool OnMineralPlanet(string shotId) => Has(shotId) && shotId.EndsWith("_mineral", StringComparison.Ordinal);

    /// <summary>How far the camera stands from the shot, or <paramref name="usual"/> for the default view of a match.</summary>
    public static float Distance(string shotId, float usual) => _shots[shotId].Distance is > 0f and float distance ? distance : usual;

    public static void Stage(ArenaBuildResult arena, Node3D container, Vector3 spot, string shotId)
    {
        foreach (Deposit deposit in arena.MatchController.Deposits.Where(deposit => deposit.GlobalPosition.DistanceTo(spot) < 22f))
        {
            deposit.Visible = false;
        }

        _shots[shotId].Stage(arena, container, spot);
    }

    /// <summary>The barge on its ground: a full hold of two Sides, one half full, one empty.</summary>
    private static void StageBarge(ArenaBuildResult arena, Node3D container, Vector3 spot)
    {
        Add(container, Events + "Ground/event_ground.tscn", spot, 0f, SideId.Cyan);
        Node3D barge = Add(container, Events + "LongBarge/long_barge.tscn", spot, 0f, SideId.Cyan);
        string[] goods = ["planks", "metal", "rations"];
        int[] full = [6, 3, 0];
        for (int hold = 0; hold < goods.Length; hold++)
        {
            Node3D place = Part<Node3D>(barge, $"Hold{hold + 1}");
            Paint(Part<Node3D>(place, "Sign"), goods[hold]);
            for (int i = 0; i < full[hold]; i++)
            {
                Node3D crate = Part<Node3D>(place, $"Crate{i + 1}");
                crate.Visible = true;
                Paint(crate, goods[hold]);
                Dress(crate, i % 3 == 0 ? SideId.Orange : SideId.Cyan);
            }

            Person(arena, container, Part<Node3D>(barge, $"DeliverPoint{hold + 1}").GlobalPosition, hold == 1 ? SideId.Orange : SideId.Cyan);
        }

        Person(arena, container, spot + new Vector3(1.5f, 0f, 2.4f), SideId.Orange);
    }

    /// <summary>A Glade behind its Cover, a lane cut into it, a Camp and the cottage, and the stones of all three kinds.</summary>
    private static void StageEdge(ArenaBuildResult arena, Node3D container, Vector3 spot, string cover)
    {
        const int Outer = 11;
        const int Inner = 7;
        Node pieces = GD.Load<PackedScene>($"{Glades}Covers/{cover}.tscn").Instantiate();
        for (int x = -Outer; x <= Outer; x++)
        {
            for (int z = -Outer; z <= Outer; z++)
            {
                float r = Mathf.Sqrt((x * x) + (z * z));
                if (r > Outer || r < Inner)
                {
                    continue;
                }

                bool cut = Math.Abs(x) < 1 && z > 0;
                if (cut && !pieces.HasNode("Rest"))
                {
                    continue;
                }

                int look = Math.Abs((x * 7) + (z * 13)) % 3;
                var cell = (Node3D)pieces.GetNode(cut ? "Rest" : "ABC"[look].ToString()).Duplicate();
                container.AddChild(cell);
                cell.GlobalPosition = spot + new Vector3(x, 0f, z - 3f);
                cell.RotationDegrees = new Vector3(0f, 90f * (Math.Abs(x + (z * 3)) % 4), 0f);
            }
        }

        pieces.Free();
        Add(container, Glades + "WarmStove/warm_stove.tscn", spot + new Vector3(-1f, 0f, -5f), 0f, SideId.Cyan);
        Add(container, Glades + "Camp/camp.tscn", spot + new Vector3(3f, 0f, -1.5f), 0f, SideId.Cyan);
        Person(arena, container, spot + new Vector3(0f, 0f, 1f), SideId.Cyan);
        Person(arena, container, spot + new Vector3(0f, 0f, 6f), SideId.Cyan);
        string[] stones = ["one_stone", "two_stones", "three_stones", "fallen_stone"];
        for (int i = 0; i < stones.Length; i++)
        {
            Add(container, $"{Glades}Stones/{stones[i]}.tscn", spot + new Vector3(2.5f + (3.4f * i), 0f, 9.3f - i), 0f, SideId.Cyan);
        }
    }

    private static void Dress(Node model, SideId side)
    {
        foreach (MeshInstance3D mesh in model.FindChildren("*SideColor", nameof(MeshInstance3D), owned: false).Cast<MeshInstance3D>())
        {
            mesh.MaterialOverride = Match.SidePaletteResource.Default.Of(side).BuildingMaterial;
        }
    }

    private static void Person(ArenaBuildResult arena, Node3D container, Vector3 at, SideId side) =>
        ArenaBuilder.CreateUnitNode(side, new DefinitionId("human_worker"), at, Mathf.Pi, arena.Config, container);
}

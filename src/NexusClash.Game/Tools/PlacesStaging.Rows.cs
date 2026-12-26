using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using NexusClash.Simulation;
using NexusClash.World;
using static NexusClash.Tools.LogisticsStaging;

namespace NexusClash.Tools;

/// <summary>The shots that only stand scenes beside each other, with some of their parts shown or hidden.</summary>
internal static partial class PlacesStaging
{
    private readonly record struct Place(string Scene, float X, float Z, float Yaw = 0f, string Show = "", string Hide = "");

    private static Place[] Quiet =>
    [
        new(Glades + "StuckMerchant/stuck_merchant.tscn", -9f, -3f),
        new(Glades + "StuckMerchant/merchant.tscn", -10.4f, -1.4f, -20f),
        new(Glades + "KettleSpring/kettle_spring.tscn", -3.5f, -3f, 0f, "Pipe"),
        new(Glades + "KettleSpring/kettle_spring.tscn", 2f, -3f, 0f, "Bathhouse"),
        new(Glades + "StarFloor/star_floor.tscn", 7.5f, -3f),
        new(Glades + "QuietHerd/mosshorn.tscn", -9f, 3f, 60f),
        new(Glades + "QuietHerd/mosshorn.tscn", -5.5f, 3.5f, -30f),
        new(Glades + "QuietHerd/herd_fence.tscn", -8f, 5.6f),
        new(Glades + "QuietHerd/herd_fence.tscn", -7f, 5.6f),
        new(Glades + "QuietHerd/herd_fence.tscn", -6f, 5.6f),
        new(Glades + "Orchard/orchard.tscn", 1.5f, 4f),
        new(Glades + "Covers/old_wall_gate.tscn", 9f, 3f),
        new(Glades + "Covers/old_wall_gate.tscn", 9f, 6.5f),
    ];

    private static Place[] Short =>
    [
        new(Events + "LockedCrate/locked_crate.tscn", -9.5f, -4f),
        new(Events + "LockedCrate/locked_crate.tscn", -5.5f, -4f, 0f, "Opened", "Crate"),
        new(Events + "Tender/tender_table.tscn", -2f, -4f),
        new(Events + "People/clerk.tscn", -2.1f, -4.6f),
        new(Events + "Pact/pact_of_silence.tscn", 2f, -4f),
        new(Events + "Bridge/bridge.tscn", 7f, -5f, 0f, "", ""),
        new(Events + "Bridge/bridge.tscn", 14f, -5f, 0f, "Rest,Gate,Bar1,Bar2", "Blocks"),
        new(Events + "Survey/claim_stake.tscn", -10f, 1f, 0f, "Tripod"),
        new(Events + "People/surveyor.tscn", -9f, 1.4f),
        new(Events + "People/auditor.tscn", -7f, 1.4f),
        new(Events + "PackTrain/pack_beast.tscn", -9f, 4.5f, 40f),
        new(Events + "PackTrain/pack_beast.tscn", -6f, 4.5f, -40f, "", "Load"),
        new(Events + "PackTrain/feed_bowl.tscn", -6.8f, 5.6f),
        new(Events + "Exhibition/exhibition.tscn", -1.5f, 2.5f, 180f, "Medal"),
        new(Events + "Warehouse/burning_warehouse.tscn", 6f, 3.5f, 0f, "Fire1,Fire2", "Row1"),
        new(Events + "Warehouse/burning_warehouse.tscn", 14f, 3.5f, 0f, "Burnt", "Model,Row1,Row2,Row3,Row4,Row5,Row6"),
        new(Events + "Warehouse/well.tscn", 1.7f, 6f),
    ];

    private static Place[] Perilous =>
    [
        new(Glades + "LampMother/lamp_mother.tscn", -9f, -3f, 30f),
        new(Glades + "LampMother/mother_nest.tscn", -5.5f, -5f),
        new(Glades + "LampMother/lampling.tscn", -5.5f, -2.5f, -30f),
        new(Glades + "LampMother/mother_lamp.tscn", -3f, -5f),
        new(Glades + "LampMother/mother_track.tscn", -7f, -1.2f, 20f),
        new(Glades + "Weaver/weaver_web.tscn", 1.5f, -5f),
        new(Glades + "Weaver/weaver.tscn", 2f, -1f, 30f),
        new(Glades + "OldFoundry/old_foundry.tscn", 7f, -5f),
        new(Glades + "OldFoundry/old_foundry.tscn", 7f, -.5f, 0f, "Burst", "Model"),
        new(Glades + "PennedStorm/penned_storm.tscn", -9f, 3f, 0f, "Bolt,Ground"),
        new(Glades + "PennedStorm/storm_cloud.tscn", -5.5f, 2f),
        new(Glades + "RollCall/roll_call.tscn", -3.4f, 5f, 0f, "", ""),
        new(Glades + "RollCall/standing_dead.tscn", -3.8f, 6.6f),
        new(Glades + "RollCall/standing_dead.tscn", -2.95f, 6.6f),
        new(Glades + "MushroomChoir/mushroom_choir.tscn", 1.5f, 4f),
        new(Glades + "MushroomChoir/sleeper.tscn", .9f, 5.5f),
        new(Glades + "TollKing/toll_gate.tscn", 6f, 5.5f),
        new(Glades + "TollKing/toll_throne.tscn", 6f, 3.7f),
        new(Glades + "TollKing/king_subject.tscn", 4.8f, 6.2f),
        new(Glades + "TollKing/king.tscn", 6.6f, 6.6f),
        new(Glades + "AnsweringWell/answering_well.tscn", 9.6f, 5.2f, 0f, "Hat1,Hat2,Hat3"),
        new(Glades + "CourierShip/courier_ship.tscn", 11.5f, 1.5f),
    ];

    /// <summary>Stands the scenes about the middle, a Side's parts in the colours of two Sides by turns, and a Worker for scale.</summary>
    private static void StageRows(ArenaBuildResult arena, Node3D container, Vector3 spot, Place[] places)
    {
        for (int i = 0; i < places.Length; i++)
        {
            Place place = places[i];
            Node3D node = Add(container, place.Scene, spot + new Vector3(place.X, 0f, place.Z), place.Yaw, i % 2 == 0 ? SideId.Cyan : SideId.Orange);
            foreach ((string names, bool shown) in new[] { (place.Show, true), (place.Hide, false) })
            {
                foreach (string name in names.Split(',', StringSplitOptions.RemoveEmptyEntries))
                {
                    Part<Node3D>(node, name).Visible = shown;
                }
            }
        }

        Person(arena, container, spot, SideId.Cyan);
    }

    /// <summary>The Covers of stone and salt, as rings with a way in.</summary>
    private static void StageCovers(ArenaBuildResult arena, Node3D container, Vector3 spot)
    {
        Ring(container, spot + new Vector3(-7f, 0f, 0f), "old_wall", ["A", "B", "C", "A"], 5);
        Add(container, Glades + "Covers/old_wall_gate.tscn", spot + new Vector3(-7f, 0f, 5f), 0f, SideId.Cyan);
        Ring(container, spot + new Vector3(7f, 0f, 0f), "salt_crust", ["A", "B", "C", "B"], 6);
        for (int i = 0; i < 9; i++)
        {
            float a = i * Mathf.Tau / 9f;
            Node3D spire = Piece("salt_crust", i == 4 ? "Broken" : "Spire");
            container.AddChild(spire);
            spire.GlobalPosition = spot + new Vector3(7f + (5f * Mathf.Cos(a)), 0f, 5f * Mathf.Sin(a)).Round();
        }

        Person(arena, container, spot + new Vector3(-7f, 0f, 3f), SideId.Cyan);
        Person(arena, container, spot + new Vector3(7f, 0f, 3f), SideId.Orange);
    }

    private static void Ring(Node3D container, Vector3 middle, string cover, string[] looks, int half)
    {
        IEnumerable<(int X, int Z)> cells = from x in Enumerable.Range(-half, (2 * half) + 1)
                                            from z in Enumerable.Range(-half, (2 * half) + 1)
                                            where Math.Max(Math.Abs(x), Math.Abs(z)) >= half - (cover == "old_wall" ? 0 : 2)
                                                && !(cover == "old_wall" && z == half && Math.Abs(x) < 2)
                                            select (x, z);
        foreach ((int x, int z) in cells)
        {
            bool rest = cover == "old_wall" && x == half && z == 0;
            Node3D cell = Piece(cover, rest ? "Rest" : looks[Math.Abs((x * 5) + (z * 3)) % looks.Length]);
            container.AddChild(cell);
            cell.GlobalPosition = middle + new Vector3(x, 0f, z);
            cell.RotationDegrees = new Vector3(0f, Math.Abs(x) == half ? 90f : 0f, 0f);
        }
    }

    private static Node3D Piece(string cover, string look)
    {
        Node library = GD.Load<PackedScene>($"{Glades}Covers/{cover}.tscn").Instantiate();
        var piece = (Node3D)library.GetNode(look).Duplicate();
        library.Free();
        return piece;
    }
}

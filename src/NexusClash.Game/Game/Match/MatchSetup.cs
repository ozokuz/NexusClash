using System;
using System.Collections.Generic;
using Godot;
using NexusClash.Data;
using NexusClash.Entities.Buildings;
using NexusClash.Entities.Deposits;
using NexusClash.Entities.Units;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.MapGeneration;
using NexusClash.Simulation.Bot;
using NexusClash.Systems.Lan;
using NexusClash.World;

namespace NexusClash.Match;

/// <summary>Spawns opening Workers and Deposits, stops Units on match end, and wires LAN sync setup.</summary>
internal static class MatchSetup
{
    public static Unit SpawnUnit(
        MatchController match,
        MatchViewNodes nodes,
        Systems.FogOfWar.FogOfWarSystem? fogOfWar,
        SideId side,
        DefinitionId type,
        Vector3 worldPosition,
        float yawRadians,
        bool registerImmediately)
    {
        Vector3 spawnPos = match.OnGround(worldPosition);
        if (match.Simulation is { } simulation
            && simulation.TrySampleNavMesh(spawnPos.ToNumerics(), 6f, out System.Numerics.Vector3 sampled))
        {
            spawnPos = match.OnGround(sampled.ToGodot());
        }

        Unit unit = ArenaBuilder.CreateUnitNode(side, type, spawnPos, yawRadians, match.Config, nodes.UnitParent);
        match.KeepOnGround(unit);
        unit.Name = $"{side}_{type}_{nodes.Sides[side].Units.Count + 1}";

        match.BindUnit(unit);
        nodes.List(unit);
        if (registerImmediately)
        {
            nodes.Sides[side].RegisterUnit(unit);
        }

        if (fogOfWar != null && fogOfWar.IsInitialized)
        {
            SideId local = match.LocalSide;
            bool visible = side == local || fogOfWar.IsFullMapRevealEnabled
                || fogOfWar.IsEntityVisibleTo(local, unit);
            unit.SetVisibleToPlayer(visible);
        }

        return unit;
    }

    public static void SpawnDeposits(
        NexusClash.Simulation.Matches.Match simulation,
        GeneratedMap? map,
        MatchConfig config,
        MatchViewNodes nodes)
    {
        nodes.Deposits.Clear();
        if (map == null || map.Clusters.Count == 0)
        {
            return;
        }

        List<Deposit> spawned = DepositSpawner.SpawnViews(simulation, map, config, nodes.EnsureDepositsContainer());
        for (int i = 0; i < spawned.Count; i++)
        {
            nodes.Entities.Add(spawned[i]);
        }

        nodes.Deposits.AddRange(spawned);
    }

    /// <summary>Has a Bot play every Seat a Bot holds, as its character, unless Bots are off for the match. Fills <paramref name="seatedBots"/> by Side.</summary>
    public static void SeatBots(MatchConfig config, bool enabled, Dictionary<SideId, MatchBot> seatedBots)
    {
        seatedBots.Clear();
        if (!enabled)
        {
            return;
        }

        for (int i = 0; i < config.Seats.Count; i++)
        {
            var side = (SideId)i;
            if (config.Seats[side] == SeatOccupant.Bot)
            {
                seatedBots[side] = new MatchBot(side, character: config.CharacterOf(side));
            }
        }
    }

    public static LanMatchSync EnsureLanSync(MatchController match, LanMatchSync? existing)
    {
        LanMatchSync? sync = existing;
        if (sync == null || !GodotObject.IsInstanceValid(sync))
        {
            int childCount = match.GetChildCount();
            for (int i = 0; i < childCount; i++)
            {
                if (match.GetChild(i) is LanMatchSync child && GodotObject.IsInstanceValid(child) && !child.IsQueuedForDeletion())
                {
                    sync = child;
                    break;
                }
            }

            if (sync == null)
            {
                sync = new LanMatchSync { Name = "LanMatchSync" };
                match.AddChild(sync);
            }
        }

        sync.Initialize(match, LanSession.From(match));
        return sync;
    }
}

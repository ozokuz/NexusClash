using System.Collections.Generic;
using System.Text;
using Godot;
using NexusClash.Data;
using NexusClash.Tools;
using NexusClash.Entities.Buildings;
using NexusClash.Entities.Units;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Bot;
using NexusClash.Simulation.Orders;
using NexusClash.World;
using NexusClash.Simulation.Navigation;

namespace NexusClash.Tests.Systems.Bot;

/// <summary>
/// Deterministic simulation stepping, entity spawning, and diagnostic helpers for Bot tests.
/// </summary>
internal static class BotTestHarness
{
    public static void StepSimulation(MatchController match, MatchBot? bot, MatchBot? playerBot, float dt)
    {
        if (match.HasMatchEnded)
        {
            return;
        }

        StepSimulation(match, new[] { bot, playerBot }, dt);
    }

    /// <summary>Runs the match's whole ticks nearest <paramref name="dt"/> (at least one) through its one tick path; its seated Bots decide in it.</summary>
    public static void StepSimulation(MatchController match, IEnumerable<MatchBot?> bots, float dt)
    {
        if (match.HasMatchEnded)
        {
            return;
        }

        match.RunTicks(Mathf.Max(1, Mathf.RoundToInt(dt / NexusClash.Simulation.TickRate.TickSeconds)));
    }

    /// <summary>Has <paramref name="bot"/> decide once now over <paramref name="dt"/> seconds; its orders queue for the next tick.</summary>
    public static void TickBot(this MatchBot bot, float dt, MatchController match) => bot.Decide(match.Simulation!, new QueueingSink(match), dt);

    /// <summary>Queues a Bot's orders through the match as its own Side's.</summary>
    private sealed class QueueingSink(MatchController match) : IOrderSink
    {
        public OrderOutcome Submit(SideId issuer, MatchOrder order)
        {
            OrderTag tag = match.Submit(issuer, order);
            return new OrderOutcome(tag, order.Kind, OrderRejection.None, Accepted: System.Math.Max(1, order.Units.Count));
        }
    }

    public static Building CreateOperationalBuilding(
        Node parent,
        string name,
        SideId side,
        DefinitionId type,
        Vector3 pos,
        MatchConfig config,
        MatchController match)
    {
        Building b = ArenaBuilder.CreateBuildingNode(name, pos, side, type, config, parent, startUnderConstruction: false);
        match.RegisterBuilding(b);
        return b;
    }

    public static Unit SpawnLoadedCombatRobot(MatchController match, SideId side, Vector3 pos)
    {
        Unit unit = match.SpawnUnit(side, UnitIds.CombatRobot, pos);
        MatchStaging.SetAmmo(unit, unit.MagazineCapacity);
        return unit;
    }

    public static int CountBuildings(SideState side, DefinitionId type)
    {
        int count = 0;
        for (int i = 0; i < side.Buildings.Count; i++)
        {
            Building b = side.Buildings[i];
            if (b != null && GodotObject.IsInstanceValid(b) && b.IsAlive && b.Type == type)
            {
                count++;
            }
        }
        return count;
    }

    public static Building? FindFirstBuilding(SideState side, DefinitionId type)
    {
        for (int i = 0; i < side.Buildings.Count; i++)
        {
            Building b = side.Buildings[i];
            if (b != null && GodotObject.IsInstanceValid(b) && b.IsAlive && b.Type == type)
            {
                return b;
            }
        }
        return null;
    }

    public static int CountLiveUnits(SideState side, DefinitionId type)
    {
        int count = 0;
        for (int i = 0; i < side.Units.Count; i++)
        {
            Unit r = side.Units[i];
            if (r != null && GodotObject.IsInstanceValid(r) && r.IsAlive && r.Type == type)
            {
                count++;
            }
        }
        return count;
    }

    public static string DescribeWorkers(SideState side)
    {
        StringBuilder sb = new();
        for (int i = 0; i < side.Units.Count; i++)
        {
            Unit r = side.Units[i];
            if (r == null || !GodotObject.IsInstanceValid(r) || !r.IsAlive || r.Type != UnitIds.Worker || r.Worker == null)
            {
                continue;
            }

            if (sb.Length > 0)
            {
                sb.Append(", ");
            }

            string st = r.Worker.AssignedStation != null ? r.Worker.AssignedStation.Type.ToString() : "None";
            sb.Append($"{r.Worker.Phase}({st},cargo={r.Worker.CargoAmount})");
        }
        return sb.ToString();
    }

    public static string DescribeBuildings(SideState side)
    {
        StringBuilder sb = new();
        for (int i = 0; i < side.Buildings.Count; i++)
        {
            Building b = side.Buildings[i];
            if (b == null || !GodotObject.IsInstanceValid(b))
            {
                continue;
            }

            if (sb.Length > 0)
            {
                sb.Append(", ");
            }

            sb.Append($"{b.Type}(op={b.IsOperational},uc={b.IsUnderConstruction})");
        }
        return sb.ToString();
    }

    public static string FormatTime(float seconds)
    {
        if (seconds < 0f)
        {
            return "n/a";
        }

        int mins = Mathf.FloorToInt(seconds / 60f);
        float secs = seconds - mins * 60f;
        return $"{mins}m {secs:00.0}s ({seconds:0.0}s)";
    }
}

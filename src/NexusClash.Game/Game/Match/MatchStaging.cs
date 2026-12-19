using System;
using Godot;
using NexusClash.Entities;
using NexusClash.Entities.Buildings;
using NexusClash.Entities.Robots;
using NexusClash.Simulation;
using NexusClash.Simulation.Goods;
using NexusClash.World;
using SimulationMatch = NexusClash.Simulation.Matches.Match;

namespace NexusClash.Match;

/// <summary>
/// Sets up a match between ticks for screenshots and tests: every change goes into the match through
/// its staging calls, then the views redraw from it. Views never write the match themselves, and
/// play code never stages: it orders.
/// </summary>
public static class MatchStaging
{
    /// <summary>Deals <paramref name="amount"/> damage to <paramref name="entity"/> at once; a building also counts as under attack. A view outside any match only shows the hit.</summary>
    public static void Damage(SideEntity entity, int amount)
    {
        if (!IsBound(entity))
        {
            entity.ShowUnboundHit(amount);
            return;
        }

        MatchController match = ControllerOf(entity);
        SimulationMatch simulation = SimulationOf(match);
        _ = entity switch
        {
            Robot => simulation.DamageRobot(entity.Id, amount),
            Building => simulation.DamageBuilding(entity.Id, amount),
            _ => throw new ArgumentException($"{entity.Name} is not in the match.", nameof(entity)),
        };
        match.RedrawStaged();
    }

    /// <summary>
    /// Destroys <paramref name="entity"/> and runs one tick, so the match removes it and judges what
    /// its loss means (an HQ's Side may be Defeated).
    /// </summary>
    public static void Destroy(SideEntity entity)
    {
        MatchController match = ControllerOf(entity);
        Damage(entity, entity.CurrentHp);
        match.RunTicks(1);
    }

    /// <summary>Puts <paramref name="robot"/> at <paramref name="position"/>, facing <paramref name="yaw"/> (or its way now).</summary>
    public static void PlaceRobot(Robot robot, Vector3 position, float? yaw = null)
    {
        MatchController match = ControllerOf(robot);
        SimulationOf(match).PlaceRobot(robot.Id, position.ToNumerics(), yaw ?? robot.Rotation.Y);
        match.RedrawStaged();
        robot.DrawStaged();
    }

    /// <summary>Fills Combat robot <paramref name="robot"/>'s Magazine with <paramref name="ammo"/>.</summary>
    public static void SetAmmo(Robot robot, int ammo)
    {
        MatchController match = ControllerOf(robot);
        SimulationOf(match).SetAmmo(robot.Id, ammo);
        match.RedrawStaged();
    }

    /// <summary>Gives Worker <paramref name="robot"/> <paramref name="amount"/> of <paramref name="cargo"/> to carry.</summary>
    public static void SetCargo(Robot robot, RawResourceType cargo, int amount)
    {
        MatchController match = ControllerOf(robot);
        SimulationOf(match).SetWorkerCargo(robot.Id, cargo, amount);
        match.RedrawStaged();
    }

    /// <summary>Switches <paramref name="robot"/>'s navigation off (it finds no path) or back on.</summary>
    public static void SetNavigationEnabled(Robot robot, bool enabled)
    {
        MatchController match = ControllerOf(robot);
        SimulationOf(match).SetNavigationEnabled(robot.Id, enabled);
        match.RedrawStaged();
    }

    /// <summary>Finishes Construction site <paramref name="site"/> at once.</summary>
    public static void FinishConstruction(Building site)
    {
        if (!site.IsBound)
        {
            site.ShowUnboundFinished();
            return;
        }

        MatchController match = ControllerOf(site);
        SimulationOf(match).FinishConstruction(site.Id);
        match.RedrawStaged();
    }

    /// <summary>Sets <paramref name="side"/>'s side-wide Goods to <paramref name="amounts"/>.</summary>
    public static void SetGoods(MatchController match, SideId side, GoodAmounts amounts)
    {
        ArgumentNullException.ThrowIfNull(match);
        if (!match.IsInitialized)
        {
            match.InitializeMatch();
        }

        ILogistics goods = SimulationOf(match).Goods;
        goods.TryCharge(side, GoodsContext.SideWide, goods.Available(side, GoodsContext.SideWide));
        goods.Deposit(side, GoodsContext.SideWide, amounts);
        match.RedrawStaged();
    }

    /// <summary>False for a view outside any match (screenshot previews, scene tests): staging only redraws it.</summary>
    private static bool IsBound(SideEntity entity) => entity switch
    {
        Robot robot => robot.IsBound,
        Building building => building.IsBound,
        _ => false,
    };

    private static MatchController ControllerOf(SideEntity entity) =>
        MatchController.FindFor(entity) ?? throw new InvalidOperationException($"{entity.Name} is in no match.");

    private static SimulationMatch SimulationOf(MatchController match) =>
        match.Simulation ?? throw new InvalidOperationException("Staging needs a match that runs its simulation.");
}

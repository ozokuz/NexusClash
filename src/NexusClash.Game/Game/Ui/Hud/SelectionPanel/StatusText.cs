using Godot;
using NexusClash.Data;
using NexusClash.Entities.Robots.CombatRobot;
using NexusClash.Simulation.Combat;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Views;
using NexusClash.Match;
using NexusClash.Systems.Production;

namespace NexusClash.Ui.Hud.SelectionPanel;

/// <summary>
/// The words the selection panel shows for the status a <see cref="MatchView"/> carries as enums:
/// a Robot's activity and why it stopped, a Turret's state and an automatic factory's cycle.
/// </summary>
public static class StatusText
{
    /// <summary>"Gathering Wood", "Returning to Wood Station", "Attacking Worker", "Idle"…</summary>
    /// <param name="activity">What the Robot does.</param>
    /// <param name="weaponGood">The Good its weapon fires, which it may wait for.</param>
    public static string Activity(RobotActivity activity, DefinitionId? weaponGood, MatchConfig? config = null)
    {
        string? subject = activity.Subject is { } id ? MatchConfig.DisplayNameOf(id, config) : null;
        string? cargo = activity.Good is { } carried ? GoodCatalog.GetDisplayName(carried) : null;
        return activity.Kind switch
        {
            RobotActivityKind.Moving => "Moving",
            RobotActivityKind.AttackMoving => "Attack-moving",
            RobotActivityKind.MovingToDeposit => cargo != null ? $"Moving to {cargo} Deposit" : "Moving to Deposit",
            RobotActivityKind.Gathering => cargo != null ? $"Gathering {cargo}" : "Gathering",
            RobotActivityKind.DeliveringCargo => subject != null && cargo != null ? $"Delivering {cargo} to {subject}" : "Delivering cargo",
            RobotActivityKind.ReturningCargo => subject != null ? $"Returning to {subject}" : "Returning cargo",
            RobotActivityKind.Unloading => subject != null ? $"Unloading at {subject}" : "Unloading",
            RobotActivityKind.MovingToBuild => subject != null ? $"Moving to build {subject}" : "Moving to build",
            RobotActivityKind.Building => subject != null ? $"Building {subject}" : "Building",
            RobotActivityKind.Attacking => subject != null ? $"Attacking {subject}" : "Attacking",
            RobotActivityKind.Rearming => "Rearming",
            RobotActivityKind.WaitingForAmmo => CombatRobotLogic.FormatWaiting(weaponGood),
            _ => "Idle",
        };
    }

    /// <summary>Why a Combat robot stopped; empty when it did not.</summary>
    public static string Stop(CombatStop stop, DefinitionId? weaponGood, string? rearmBuilding) =>
        CombatRobotLogic.FormatStop(stop, weaponGood, rearmBuilding);

    /// <summary>"Firing at Worker  •  Stockpile Ammo: 12", "Ready  •  …", "No Ammo in Stockpile"; an ally's Turret shows no Stockpile.</summary>
    public static string Turret(TurretView turret, DefinitionId? weaponGood, MatchConfig? config = null)
    {
        string good = weaponGood is { } fired ? GoodCatalog.GetDisplayName(fired) : "Goods";
        if (turret.StockpileAmmo is not int stockpile)
        {
            return turret.OutOfAmmo ? $"No {good} in Stockpile"
                : turret.Target is { } aimed ? $"Firing at {MatchConfig.DisplayNameOf(aimed, config)}" : "Ready";
        }

        if (stockpile <= 0)
        {
            return $"No {good} in Stockpile";
        }

        return turret.Target is { } target
            ? $"Firing at {MatchConfig.DisplayNameOf(target, config)}  •  Stockpile {good}: {stockpile}"
            : $"Ready  •  Stockpile {good}: {stockpile}";
    }

    /// <summary>An automatic factory's cycle: "Producing 2 Metal  40% (3.0s left)", "Paused", "Waiting: …", "Idle".</summary>
    public static string AutomaticFactory(FactoryView factory, FactoryRecipeTuning? recipe)
    {
        int pct = Mathf.RoundToInt(factory.Progress * 100f);
        if (factory.IsPaused)
        {
            return factory.IsProducing ? $"Paused ({pct}%)" : "Paused";
        }

        if (factory.IsProducing && recipe is { } producing)
        {
            return $"Producing {producing.OutputAmount} {GoodCatalog.GetDisplayName(producing.OutputGood)}  {pct}% ({factory.RemainingSeconds:0.0}s left)";
        }

        string reason = ProductionStatusText.Format(factory.Block, factory.Missing);
        return string.IsNullOrEmpty(reason) ? "Idle" : $"Waiting: {reason}";
    }
}

using Godot;
using NexusClash.Data;
using NexusClash.Entities.Units;
using NexusClash.Simulation.Combat;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Production;
using NexusClash.Simulation.Views;
using NexusClash.Match;
using NexusClash.Systems.Production;

namespace NexusClash.Ui.Hud.SelectionPanel;

/// <summary>
/// The words the selection panel shows for the status a <see cref="MatchView"/> carries as enums:
/// a Unit's activity and why it stopped, a Turret's state and an automatic factory's cycle.
/// </summary>
public static class StatusText
{
    /// <summary>"Gathering Wood", "Returning to Wood Station", "Attacking Worker", "Idle"…</summary>
    /// <param name="activity">What the Unit does.</param>
    /// <param name="weaponGood">The Good its weapon fires, which it may wait for.</param>
    public static string Activity(UnitActivity activity, DefinitionId? weaponGood, MatchConfig? config = null)
    {
        string? subject = activity.Subject is { } id ? MatchConfig.DisplayNameOf(id, config) : null;
        string? cargo = activity.Good is { } carried ? GoodsOf(config).GetDisplayName(carried) : null;
        string? job = activity.Job is { } trained ? MatchConfig.DisplayNameOf(trained, config) : null;
        return activity.Kind switch
        {
            UnitActivityKind.Moving => "Moving",
            UnitActivityKind.AttackMoving => "Attack-moving",
            UnitActivityKind.MovingToDeposit => cargo != null ? $"Moving to {cargo} Deposit" : "Moving to Deposit",
            UnitActivityKind.Gathering => cargo != null ? $"Gathering {cargo}" : "Gathering",
            UnitActivityKind.DeliveringCargo => subject != null && cargo != null ? $"Delivering {cargo} to {subject}" : "Delivering cargo",
            UnitActivityKind.ReturningCargo => subject != null ? $"Returning to {subject}" : "Returning cargo",
            UnitActivityKind.Unloading => subject != null ? $"Unloading at {subject}" : "Unloading",
            UnitActivityKind.MovingToBuild => subject != null ? $"Moving to build {subject}" : "Moving to build",
            UnitActivityKind.Building => subject != null ? $"Building {subject}" : "Building",
            UnitActivityKind.Attacking => subject != null ? $"Attacking {subject}" : "Attacking",
            UnitActivityKind.Rearming => "Rearming",
            UnitActivityKind.WaitingForAmmo => CombatUnitLogic.FormatWaiting(weaponGood, config?.Goods),
            UnitActivityKind.MovingToRetrain => job != null ? $"Moving to Retrain as {job}" : "Moving to Retrain",
            UnitActivityKind.WaitingToRetrain => job != null ? $"Waiting to Retrain as {job}" : "Waiting to Retrain",
            UnitActivityKind.MovingToCrew => subject != null ? $"Moving to crew {subject}" : "Moving to crew",
            _ => "Idle",
        };
    }

    /// <summary>Why a Combat unit stopped; empty when it did not.</summary>
    public static string Stop(CombatStop stop, DefinitionId? weaponGood, string? rearmBuilding, MatchConfig? config = null) =>
        CombatUnitLogic.FormatStop(stop, weaponGood, rearmBuilding, config?.Goods);

    private static MatchGoods GoodsOf(MatchConfig? config) => config?.Goods ?? MatchGoods.Shipped;

    /// <summary>"Firing at Worker  •  Stockpile Ammo: 12", "Ready  •  …", "No Ammo in Stockpile"; an ally's Turret shows no Stockpile.</summary>
    public static string Turret(TurretView turret, DefinitionId? weaponGood, MatchConfig? config = null)
    {
        string good = weaponGood is { } fired ? GoodsOf(config).GetDisplayName(fired) : "Goods";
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

    /// <summary>What a finished building does for its Side's Unit cap: "Housing 4  •  Next Worker in 12s"; empty when it neither houses nor brings anyone.</summary>
    /// <param name="housing">How many Units it has room for.</param>
    /// <param name="arrivals">Its countdown; null when it brings nobody or the viewer may not know it.</param>
    public static string Housing(int housing, ArrivalView? arrivals, MatchConfig? config = null)
    {
        string room = housing > 0 ? $"Housing {housing}" : string.Empty;
        if (arrivals == null)
        {
            return room;
        }

        string unit = MatchConfig.DisplayNameOf(arrivals.Unit, config);
        string next = arrivals.IsAtUnitCap
            ? $"Unit cap reached, next {unit} waits"
            : $"Next {unit} in {Mathf.CeilToInt(arrivals.RemainingSeconds)}s";
        return room.Length > 0 ? $"{room}  •  {next}" : next;
    }

    /// <summary>An automatic factory's cycle: "Producing 2 Metal  40% (3.0s left)", "Paused", "No crew", "Waiting: …", "Idle".</summary>
    public static string AutomaticFactory(FactoryView factory, FactoryRecipeTuning? recipe, MatchGoods goods)
    {
        int pct = Mathf.RoundToInt(factory.Progress * 100f);
        if (factory.IsPaused)
        {
            return factory.IsProducing ? $"Paused ({pct}%)" : "Paused";
        }

        if (factory.Block == ProductionBlock.NoCrew)
        {
            return factory.IsProducing ? $"No crew ({pct}%)" : "No crew";
        }

        if (factory.IsProducing && recipe is { } producing)
        {
            return $"Producing {producing.OutputAmount} {goods.GetDisplayName(producing.OutputGood)}  {pct}% ({factory.RemainingSeconds:0.0}s left)";
        }

        string reason = ProductionStatusText.Format(factory.Block, factory.Missing, goods);
        return string.IsNullOrEmpty(reason) ? "Idle" : $"Waiting: {reason}";
    }
}

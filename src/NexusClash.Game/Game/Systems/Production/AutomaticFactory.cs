using System;
using Godot;
using NexusClash.Data;
using NexusClash.Entities.Buildings;
using NexusClash.Match;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Production;
using NexusClash.Simulation.Views;

namespace NexusClash.Systems.Production;

/// <summary>
/// The view of a Metal or Munitions Factory's cycle. The match owns it: inputs taken from the
/// Side's Goods when a cycle starts, the output deposited when it ends. This node reads it from
/// the local viewer's match view (<see cref="FactoryView"/>) on a Host, a Guest and in a Replay
/// alike; pausing is recorded for Replays and goes to the match.
/// </summary>
public sealed partial class AutomaticFactory : Node
{
    [Export] private Building? _building;

    public event Action<AutomaticFactory>? ProductionChanged;

    /// <summary>Raises <see cref="ProductionChanged"/> after an order or a new match view changed this factory.</summary>
    internal void NotifyProductionChanged() => ProductionChanged?.Invoke(this);

    public Building? Building => _building ??= GetParentOrNull<Building>();

    /// <summary>The factory's cycle as the match view shows it; null outside a match or to another Team.</summary>
    public FactoryView? Shown => Building?.ShownDetail?.AutomaticFactory;

    public bool IsPaused => Shown?.IsPaused ?? false;
    public bool IsProducing => Shown?.IsProducing ?? false;
    public float CycleDuration => Shown is FactoryView view ? ProductionStatusText.Timing(view.Progress, view.RemainingSeconds).Duration : 0f;
    public float CycleElapsed => Shown is FactoryView view ? ProductionStatusText.Timing(view.Progress, view.RemainingSeconds).Elapsed : 0f;
    public float Progress => IsProducing ? Mathf.Clamp(Shown!.Progress, 0f, 1f) : 0f;
    public float RemainingSeconds => IsProducing ? Mathf.Max(0f, Shown!.RemainingSeconds) : 0f;

    /// <summary>Why no cycle runs: "Paused", "Waiting for 2 Ore"; empty when nothing holds it up.</summary>
    public string BlockReason
    {
        get
        {
            if (Shown is not FactoryView view)
            {
                return string.Empty;
            }

            if (view.IsPaused)
            {
                return "Paused";
            }

            return view.IsProducing ? string.Empty : ProductionStatusText.Format(view.Block, view.Missing, GoodsOf(MatchController.FindFor(this)));
        }
    }

    public bool TryGetRecipe(out FactoryRecipeTuning recipe, MatchController? match = null)
    {
        MatchController? controller = match ?? MatchController.FindFor(this);
        if (controller == null || controller.Config == null || Building == null)
        {
            recipe = default;
            return false;
        }

        return controller.Config.TryGetAutomaticRecipe(Building.Type, out recipe);
    }

    public string GetStatusLabel(MatchController? match = null)
    {
        Building? ownerBuilding = Building;
        if (ownerBuilding == null || !ownerBuilding.IsAlive)
        {
            return "Destroyed";
        }

        if (ownerBuilding.IsUnderConstruction)
        {
            return "Under construction";
        }

        if (IsPaused)
        {
            return IsProducing
                ? $"Paused ({Mathf.RoundToInt(Progress * 100f)}%)"
                : "Paused";
        }

        if (IsProducing && TryGetRecipe(out FactoryRecipeTuning recipe, match))
        {
            int pct = Mathf.RoundToInt(Progress * 100f);
            return $"Producing {recipe.OutputAmount} {GoodsOf(match ?? MatchController.FindFor(this)).GetDisplayName(recipe.OutputGood)}  {pct}% ({RemainingSeconds:0.0}s left)";
        }

        string reason = BlockReason;
        return string.IsNullOrEmpty(reason) ? "Idle" : $"Waiting: {reason}";
    }

    private static MatchGoods GoodsOf(MatchController? match) => match?.Config?.Goods ?? MatchGoods.Shipped;

    public override void _Ready()
    {
        _building ??= GetParentOrNull<Building>();
    }

    public void SetPaused(bool paused)
    {
        if (IsPaused == paused || Building is not Building owner || owner.Id.IsNone)
        {
            return;
        }

        MatchController.FindFor(this)?.Submit(MatchOrders.ForBuilding(MatchOrderKind.PauseAutomaticFactory, owner, paused ? 1 : 0));
    }

    public void TogglePaused()
    {
        SetPaused(!IsPaused);
    }

}

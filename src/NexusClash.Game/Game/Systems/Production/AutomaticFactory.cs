using System;
using Godot;
using NexusClash.Data;
using NexusClash.Entities.Buildings;
using NexusClash.Match;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Production;
using NexusClash.Simulation.Views;
using SimulationMatch = NexusClash.Simulation.Matches.Match;

namespace NexusClash.Systems.Production;

/// <summary>
/// The view of a Metal or Munitions Factory's cycle. The match owns it
/// (<see cref="AutomaticFactoryState"/>): inputs taken from the Side's Goods when a cycle starts,
/// the output deposited when it ends. Pausing is recorded for Replays and goes to the match. A LAN
/// Guest's view shows the Host's cycle from its match view.
/// </summary>
public sealed partial class AutomaticFactory : Node
{
    [Export] private Building? _building;
    private bool _isPaused;
    private bool _isProducing;
    private float _cycleDuration;
    private float _cycleElapsed;
    private string _blockReason = string.Empty;

    public event Action<AutomaticFactory>? ProductionChanged;

    /// <summary>Raises <see cref="ProductionChanged"/> after an order changed this factory.</summary>
    internal void NotifyProductionChanged() => ProductionChanged?.Invoke(this);

    public Building? Building => _building ??= GetParentOrNull<Building>();

    /// <summary>The match's cycle of this factory; null while unbound (a LAN Guest's view of a Host building) or once it left the match.</summary>
    public AutomaticFactoryState? State => Building?.BoundState?.AutomaticFactory;

    public bool IsPaused => State?.IsPaused ?? _isPaused;
    public bool IsProducing => State?.IsProducing ?? _isProducing;
    public float CycleDuration => State?.Duration ?? _cycleDuration;
    public float CycleElapsed => State?.Elapsed ?? _cycleElapsed;
    public float Progress => !IsProducing || CycleDuration <= 0f ? 0f : Mathf.Clamp(CycleElapsed / CycleDuration, 0f, 1f);
    public float RemainingSeconds => IsProducing ? Mathf.Max(0f, CycleDuration - CycleElapsed) : 0f;

    /// <summary>Why no cycle runs: "Paused", "Waiting for 2 Ore"; empty when nothing holds it up.</summary>
    public string BlockReason
    {
        get
        {
            if (State is not AutomaticFactoryState state)
            {
                return _blockReason;
            }

            if (state.IsPaused)
            {
                return "Paused";
            }

            return state.IsProducing ? string.Empty : ProductionStatusText.Format(state.Block, state.Missing);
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
            return $"Producing {recipe.OutputAmount} {recipe.OutputGood}  {pct}% ({RemainingSeconds:0.0}s left)";
        }

        string reason = BlockReason;
        return string.IsNullOrEmpty(reason) ? "Idle" : $"Waiting: {reason}";
    }

    public override void _Ready()
    {
        _building ??= GetParentOrNull<Building>();
    }

    /// <summary>Shows the cycle of a LAN Guest's view of the Host's automatic factory.</summary>
    internal void ShowView(FactoryView view)
    {
        _isPaused = view.IsPaused;
        _isProducing = view.IsProducing;
        (_cycleDuration, _cycleElapsed) = ProductionStatusText.Timing(view.Progress, view.RemainingSeconds);
        _blockReason = view.IsPaused ? "Paused" : ProductionStatusText.Format(view.Block, view.Missing);
        ProductionChanged?.Invoke(this);
    }

    public void SetPaused(bool paused)
    {
        if (IsPaused == paused || Building is not Building owner || owner.Simulation is not SimulationMatch)
        {
            return;
        }

        MatchController.FindFor(this)?.Submit(MatchOrders.ForBuilding(MatchOrderKind.PauseAutomaticFactory, owner, paused ? 1 : 0));
    }

    public void TogglePaused()
    {
        SetPaused(!IsPaused);
    }

    /// <summary>Runs one production step of <paramref name="deltaTime"/> through the match: staging and tests. The tick runs production itself.</summary>
    public void TickProduction(float deltaTime, MatchController? match = null)
    {
        MatchController? controller = match ?? MatchController.FindFor(this);
        if (Building is Building owner && owner.Simulation is SimulationMatch simulation && controller != null && !controller.HasMatchEnded)
        {
            simulation.TickProduction(owner.Id, deltaTime);
        }
    }
}

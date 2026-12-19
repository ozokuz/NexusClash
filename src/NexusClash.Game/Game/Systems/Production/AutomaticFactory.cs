using System;
using Godot;
using NexusClash.Data;
using NexusClash.Entities.Buildings;
using NexusClash.Match;
using NexusClash.Systems.Goods;

namespace NexusClash.Systems.Production;

/// <summary>
/// Runs automatic recipe production for Metal Factory and Munitions Factory.
/// Draws inputs from the owning side's Stockpile at cycle start, outputs Goods on completion,
/// and supports per-factory pause controls.
/// </summary>
public sealed partial class AutomaticFactory : Node
{
    [Export] private Building? building;
    private bool isPaused;
    private bool isProducing;
    private float cycleDuration;
    private float cycleElapsed;
    private string blockReason = string.Empty;

    public event Action<AutomaticFactory>? ProductionChanged;

    /// <summary>Adds this factory's cycle to the state hash.</summary>
    public void AppendStateHash(StateHasher hasher)
    {
        hasher.Add(isPaused);
        hasher.Add(isProducing);
        hasher.Add(cycleDuration);
        hasher.Add(cycleElapsed);
    }

    public Building? Building => building ??= GetParentOrNull<Building>();
    public bool IsPaused => isPaused;
    public bool IsProducing => isProducing;
    public float CycleDuration => cycleDuration;
    public float CycleElapsed => cycleElapsed;
    public float Progress => !isProducing || cycleDuration <= 0f ? 0f : Mathf.Clamp(cycleElapsed / cycleDuration, 0f, 1f);
    public float RemainingSeconds => isProducing ? Mathf.Max(0f, cycleDuration - cycleElapsed) : 0f;
    public string BlockReason => blockReason;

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

        if (isPaused)
        {
            return isProducing
                ? $"Paused ({Mathf.RoundToInt(Progress * 100f)}%)"
                : "Paused";
        }

        if (isProducing && TryGetRecipe(out FactoryRecipeTuning recipe, match))
        {
            int pct = Mathf.RoundToInt(Progress * 100f);
            return $"Producing {recipe.OutputAmount} {recipe.OutputGood}  {pct}% ({RemainingSeconds:0.0}s left)";
        }

        if (!string.IsNullOrEmpty(blockReason))
        {
            return $"Waiting: {blockReason}";
        }

        return "Idle";
    }

    public override void _Ready()
    {
        building ??= GetParentOrNull<Building>();
    }

    internal void ApplyReplicatedState(bool paused, bool producing, float duration, float elapsed, string? reason)
    {
        isPaused = paused;
        isProducing = producing;
        cycleDuration = duration;
        cycleElapsed = elapsed;
        blockReason = reason ?? string.Empty;
        ProductionChanged?.Invoke(this);
    }

    public void SetPaused(bool paused)
    {
        if (isPaused == paused)
        {
            return;
        }

        if (Building is Building owner)
        {
            MatchController.FindFor(this)?.RecordOrder(MatchOrder.ForBuilding(MatchOrderKind.PauseAutomaticFactory, owner, paused ? 1 : 0));
        }

        isPaused = paused;
        if (isPaused)
        {
            blockReason = "Paused";
        }
        else if (!isProducing)
        {
            blockReason = string.Empty;
            TryStartCycle(MatchController.FindFor(this));
        }

        ProductionChanged?.Invoke(this);
    }

    public void TogglePaused()
    {
        SetPaused(!isPaused);
    }

    public void TickProduction(float deltaTime, MatchController? match = null)
    {
        Building? ownerBuilding = Building;
        if (ownerBuilding == null || !ownerBuilding.IsOperational)
        {
            return;
        }

        MatchController? controller = match ?? MatchController.FindFor(this);
        if (controller == null || controller.Config == null || controller.HasMatchEnded)
        {
            return;
        }

        if (!controller.Config.TryGetAutomaticRecipe(ownerBuilding.Type, out FactoryRecipeTuning recipe))
        {
            return;
        }

        if (isPaused)
        {
            blockReason = "Paused";
            return;
        }

        if (!isProducing)
        {
            TryStartCycle(controller);
            if (!isProducing)
            {
                return;
            }
        }

        if (deltaTime <= 0f)
        {
            return;
        }

        cycleElapsed += deltaTime;
        if (cycleElapsed >= cycleDuration)
        {
            Stockpile stockpile = controller.GetStockpile(ownerBuilding.Side);
            if (stockpile != null)
            {
                stockpile.Add(recipe.OutputGood, recipe.OutputAmount);
            }

            isProducing = false;
            cycleElapsed = 0f;
            cycleDuration = 0f;

            TryStartCycle(controller);
            ProductionChanged?.Invoke(this);
        }
    }

    private bool TryStartCycle(MatchController? controller)
    {
        Building? ownerBuilding = Building;
        if (ownerBuilding == null || !ownerBuilding.IsOperational || isPaused || isProducing)
        {
            return false;
        }

        if (controller == null || controller.Config == null)
        {
            return false;
        }

        if (!controller.Config.TryGetAutomaticRecipe(ownerBuilding.Type, out FactoryRecipeTuning recipe))
        {
            return false;
        }

        Stockpile stockpile = controller.GetStockpile(ownerBuilding.Side);
        if (stockpile == null)
        {
            return false;
        }

        if (!stockpile.TrySpend(recipe.InputCost))
        {
            blockReason = BuildingCatalog.FormatShortage(recipe.InputCost, stockpile);
            return false;
        }

        isProducing = true;
        cycleDuration = Mathf.Max(0.05f, recipe.CycleSeconds);
        cycleElapsed = 0f;
        blockReason = string.Empty;
        ProductionChanged?.Invoke(this);
        return true;
    }
}

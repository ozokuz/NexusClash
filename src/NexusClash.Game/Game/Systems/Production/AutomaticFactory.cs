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
    [Export] private Building? _building;
    private bool _isPaused;
    private bool _isProducing;
    private float _cycleDuration;
    private float _cycleElapsed;
    private string _blockReason = string.Empty;

    public event Action<AutomaticFactory>? ProductionChanged;

    /// <summary>Adds this factory's cycle to the state hash.</summary>
    public void AppendStateHash(StateHasher hasher)
    {
        hasher.Add(_isPaused);
        hasher.Add(_isProducing);
        hasher.Add(_cycleDuration);
        hasher.Add(_cycleElapsed);
    }

    public Building? Building => _building ??= GetParentOrNull<Building>();
    public bool IsPaused => _isPaused;
    public bool IsProducing => _isProducing;
    public float CycleDuration => _cycleDuration;
    public float CycleElapsed => _cycleElapsed;
    public float Progress => !_isProducing || _cycleDuration <= 0f ? 0f : Mathf.Clamp(_cycleElapsed / _cycleDuration, 0f, 1f);
    public float RemainingSeconds => _isProducing ? Mathf.Max(0f, _cycleDuration - _cycleElapsed) : 0f;
    public string BlockReason => _blockReason;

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

        if (_isPaused)
        {
            return _isProducing
                ? $"Paused ({Mathf.RoundToInt(Progress * 100f)}%)"
                : "Paused";
        }

        if (_isProducing && TryGetRecipe(out FactoryRecipeTuning recipe, match))
        {
            int pct = Mathf.RoundToInt(Progress * 100f);
            return $"Producing {recipe.OutputAmount} {recipe.OutputGood}  {pct}% ({RemainingSeconds:0.0}s left)";
        }

        if (!string.IsNullOrEmpty(_blockReason))
        {
            return $"Waiting: {_blockReason}";
        }

        return "Idle";
    }

    public override void _Ready()
    {
        _building ??= GetParentOrNull<Building>();
    }

    internal void ApplyReplicatedState(bool paused, bool producing, float duration, float elapsed, string? reason)
    {
        _isPaused = paused;
        _isProducing = producing;
        _cycleDuration = duration;
        _cycleElapsed = elapsed;
        _blockReason = reason ?? string.Empty;
        ProductionChanged?.Invoke(this);
    }

    public void SetPaused(bool paused)
    {
        if (_isPaused == paused)
        {
            return;
        }

        if (Building is Building owner)
        {
            MatchController.FindFor(this)?.RecordOrder(MatchOrder.ForBuilding(MatchOrderKind.PauseAutomaticFactory, owner, paused ? 1 : 0));
        }

        _isPaused = paused;
        if (_isPaused)
        {
            _blockReason = "Paused";
        }
        else if (!_isProducing)
        {
            _blockReason = string.Empty;
            TryStartCycle(MatchController.FindFor(this));
        }

        ProductionChanged?.Invoke(this);
    }

    public void TogglePaused()
    {
        SetPaused(!_isPaused);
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

        if (_isPaused)
        {
            _blockReason = "Paused";
            return;
        }

        if (!_isProducing)
        {
            TryStartCycle(controller);
            if (!_isProducing)
            {
                return;
            }
        }

        if (deltaTime <= 0f)
        {
            return;
        }

        _cycleElapsed += deltaTime;
        if (_cycleElapsed >= _cycleDuration)
        {
            Stockpile stockpile = controller.GetStockpile(ownerBuilding.Side);
            if (stockpile != null)
            {
                stockpile.Add(recipe.OutputGood, recipe.OutputAmount);
            }

            _isProducing = false;
            _cycleElapsed = 0f;
            _cycleDuration = 0f;

            TryStartCycle(controller);
            ProductionChanged?.Invoke(this);
        }
    }

    private bool TryStartCycle(MatchController? controller)
    {
        Building? ownerBuilding = Building;
        if (ownerBuilding == null || !ownerBuilding.IsOperational || _isPaused || _isProducing)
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
            _blockReason = BuildingCatalog.FormatShortage(recipe.InputCost, stockpile);
            return false;
        }

        _isProducing = true;
        _cycleDuration = Mathf.Max(0.05f, recipe.CycleSeconds);
        _cycleElapsed = 0f;
        _blockReason = string.Empty;
        ProductionChanged?.Invoke(this);
        return true;
    }
}

using NexusClash.Data;
using NexusClash.Match;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Production;

namespace NexusClash.Systems.Production;

/// <summary>The words the HUD shows for a factory held up by a <see cref="ProductionBlock"/>.</summary>
public static class ProductionStatusText
{
    /// <summary>Why a factory cannot start: "Under construction", "Unit cap reached (12/12)", "Waiting for 5 Wood"; empty when nothing holds it up.</summary>
    public static string Format(ProductionBlock block, GoodAmounts missing, MatchGoods goods, int usedUnitCap = 0, int maxUnits = 0) => block switch
    {
        ProductionBlock.UnderConstruction => "Under construction",
        ProductionBlock.UnitCap => $"Unit cap reached ({usedUnitCap}/{maxUnits})",
        ProductionBlock.MissingGoods => $"Waiting for {goods.FormatMissing(missing, default)}",
        ProductionBlock.NoCrew => "No crew",
        ProductionBlock.Resting => "Resting",
        ProductionBlock.Switching => "Switching recipe",
        ProductionBlock.Closed => "Closed",
        ProductionBlock.Stopped => "Work has stopped",
        ProductionBlock.OutTrayFull => "Out-tray is full",
        ProductionBlock.NoPower => "No power",
        ProductionBlock.NoLight => "In the dark: no lamp shines here",
        ProductionBlock.HeldUp => "Something out of a Glade keeps it from working",
        ProductionBlock.MadeInMould => "The Mould makes this Good now, and nobody else can",
        ProductionBlock.CrewResting => "The crew rests after a long shift",
        ProductionBlock.FaultyPattern => "One of its type is badly damaged",
        ProductionBlock.CrewNextDoor => "Its crew works next door",
        ProductionBlock.FireOut => "Workers have to turn its wheel",
        _ => string.Empty,
    };

    /// <summary>The Production building block reason the LAN snapshot and the Bot read.</summary>
    public static UnitProductionBlockReason ReasonOf(ProductionBlock block) => block switch
    {
        ProductionBlock.UnderConstruction => UnitProductionBlockReason.FactoryNotOperational,
        ProductionBlock.UnitCap => UnitProductionBlockReason.UnitCapReached,
        ProductionBlock.MissingGoods => UnitProductionBlockReason.InsufficientResources,
        _ => UnitProductionBlockReason.None,
    };

    /// <summary>A cycle's length and time run so far, from a factory view's <paramref name="progress"/> (0 to 1) and seconds left.</summary>
    public static (float Duration, float Elapsed) Timing(float progress, float remainingSeconds)
    {
        float done = Godot.Mathf.Clamp(progress, 0f, 1f);
        float duration = done < 1f ? remainingSeconds / (1f - done) : remainingSeconds;
        return (duration, duration * done);
    }
}

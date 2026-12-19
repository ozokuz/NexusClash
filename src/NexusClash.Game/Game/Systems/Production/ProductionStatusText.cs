using NexusClash.Data;
using NexusClash.Match;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Production;

namespace NexusClash.Systems.Production;

/// <summary>The words the HUD shows for a factory held up by a <see cref="ProductionBlock"/>.</summary>
public static class ProductionStatusText
{
    /// <summary>Why a factory cannot start: "Under construction", "Robot cap reached (12/12)", "Waiting for 5 Wood"; empty when nothing holds it up.</summary>
    public static string Format(ProductionBlock block, GoodAmounts missing, int usedRobotCap = 0, int maxRobots = 0) => block switch
    {
        ProductionBlock.UnderConstruction => "Under construction",
        ProductionBlock.RobotCap => $"Robot cap reached ({usedRobotCap}/{maxRobots})",
        ProductionBlock.MissingGoods => $"Waiting for {GoodCatalog.FormatMissing(missing, default)}",
        _ => string.Empty,
    };

    /// <summary>The Robot Factory block reason the LAN snapshot and the Bot read.</summary>
    public static RobotProductionBlockReason ReasonOf(ProductionBlock block) => block switch
    {
        ProductionBlock.UnderConstruction => RobotProductionBlockReason.FactoryNotOperational,
        ProductionBlock.RobotCap => RobotProductionBlockReason.RobotCapReached,
        ProductionBlock.MissingGoods => RobotProductionBlockReason.InsufficientResources,
        _ => RobotProductionBlockReason.None,
    };

    /// <summary>A cycle's length and time run so far, from a factory view's <paramref name="progress"/> (0 to 1) and seconds left.</summary>
    public static (float Duration, float Elapsed) Timing(float progress, float remainingSeconds)
    {
        float done = Godot.Mathf.Clamp(progress, 0f, 1f);
        float duration = done < 1f ? remainingSeconds / (1f - done) : remainingSeconds;
        return (duration, duration * done);
    }
}

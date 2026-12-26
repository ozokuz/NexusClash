using NexusClash.Simulation;
using NexusClash.Simulation.Views;

namespace NexusClash.Ui.Hud.Flow;

/// <summary>What a line delivers in a cycle, as the panel and the flow view say it: the last whole one, or what there is so far while there was none.</summary>
public static class FlowText
{
    public static int There(LineView line, long tick, float cycleSeconds) => IsFirst(tick, cycleSeconds) ? line.Delivered : line.LastDelivered;

    public static int Back(LineView line, long tick, float cycleSeconds) => IsFirst(tick, cycleSeconds) ? line.Returned : line.LastReturned;

    /// <summary>"40 in 60 s", or "40 so far" before a cycle is over.</summary>
    public static string Rate(int amount, long tick, float cycleSeconds) => IsFirst(tick, cycleSeconds) ? $"{amount} so far" : $"{amount} in {cycleSeconds:0} s";

    private static bool IsFirst(long tick, float cycleSeconds) => tick * TickRate.TickSeconds < cycleSeconds;
}

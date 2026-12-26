using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Views;

namespace NexusClash.Ui.Hud.SelectionPanel;

/// <summary>Who hauls, in words for the HUD.</summary>
public static class HaulingText
{
    public const string InNoCircle = "In no Depot's circle: nobody hauls for it";

    /// <summary>For a post with a shelf that nothing it could be filled from is close to.</summary>
    public const string TooFarForShelf = "Too far from any HQ, Depot or Waystation: nobody would fill it";

    /// <summary>Why nobody hauls for a building whose HQ or Depot is called <paramref name="depot"/>; empty while somebody does.</summary>
    public static string Of(HaulingView? hauling, string depot) => hauling?.State switch
    {
        HaulingState.InNoCircle => InNoCircle,
        HaulingState.NoHaulersWanted => $"Nobody hauls for it: the {depot} has 0 haulers",
        HaulingState.NoIdleWorkers => $"Nobody hauls for it: no Worker near the {depot} is idle",
        HaulingState.NoRoad => $"Nobody hauls for it: no road joins it to the {depot}",
        HaulingState.Shares => $"Shares all that is in the {depot}: nothing is carried",
        HaulingState.NoWayThere => "Haulers find no way to it",
        _ => string.Empty,
    };

    /// <summary>What the haulers of an HQ or a Depot do, and how many it still waits for.</summary>
    public static string Of(HaulersView haulers) =>
        haulers.Wanted == 0 ? "Nobody hauls in its circle"
        : haulers.Count < haulers.Wanted ? $"{haulers.Busy} carrying, waits for {haulers.Wanted - haulers.Count} idle {(haulers.Wanted - haulers.Count == 1 ? "Worker" : "Workers")}"
        : $"{haulers.Busy} carrying, {haulers.Count - haulers.Busy} waiting for a job";

    /// <summary>What a Depot that stood at the spot under the cursor would serve.</summary>
    public static string Serves(int buildings) => buildings switch
    {
        0 => "Would serve no building yet",
        1 => "Would serve 1 building",
        _ => $"Would serve {buildings} buildings",
    };
}

using System.Linq;
using Godot;
using NexusClash.Simulation.Views;

namespace NexusClash.Ui.Hud.SelectionPanel;

/// <summary>The words for long shifts and Tools on the Info card.</summary>
public static class WorkshopText
{
    /// <summary>What a long shift costs so far and how long its Tools last: "The crew owes 24s of rest", "Tools for 7 more batches"; empty for neither.</summary>
    /// <param name="workshop">How the building works now; null for one without any of this.</param>
    /// <param name="interior">Who is inside.</param>
    /// <param name="tools">What Tools are called.</param>
    public static string Of(WorkshopView? workshop, InteriorView? interior, string tools)
    {
        if (workshop == null)
        {
            return string.Empty;
        }

        float rest = interior?.Units.Count > 0 ? interior.Units.Max(unit => unit.RestSeconds) : 0f;
        string shift = rest <= 0f ? string.Empty : workshop.IsLongShift ? $"The crew owes {Mathf.CeilToInt(rest)}s of rest" : $"Rests after a long shift: {Mathf.CeilToInt(rest)}s left";
        string wear = !workshop.UsesTools ? string.Empty : workshop.ToolBatches > 0 ? $"{tools} for {workshop.ToolBatches} more {(workshop.ToolBatches == 1 ? "batch" : "batches")}" : $"New {tools} with the next batch, if there are any";
        return string.Join("\n", new[] { shift, wear }.Where(line => line.Length > 0));
    }

    /// <summary>"Release Worker", and how long that one still rests.</summary>
    public static string Release(string name, float restSeconds) => restSeconds > 0f ? $"Release {name} (owes {Mathf.CeilToInt(restSeconds)}s of rest)" : $"Release {name}";
}

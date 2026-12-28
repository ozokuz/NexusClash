using System.Linq;
using Godot;
using NexusClash.Entities.Deposits;
using NexusClash.Match;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Fog;

namespace NexusClash.Tools;

/// <summary>Puts Deposits that no match holds into a picture, and takes those of the match out of its way.</summary>
internal static class DepositStaging
{
    /// <summary>Stands a full Deposit of <paramref name="good"/> at <paramref name="at"/>, seen by everybody.</summary>
    public static void Add(Node3D container, DefinitionId good, Vector3 at, float yawDegrees = 0f)
    {
        DepositBatches? batches = container.GetChildren().OfType<DepositBatches>().FirstOrDefault();
        if (batches == null)
        {
            batches = new DepositBatches { Name = "StagedDeposits" };
            container.AddChild(batches);
        }

        var deposit = Deposit.Create(good);
        deposit.SetAppearance(yawDegrees, 1f);
        deposit.GlobalPosition = at - container.GlobalPosition;
        deposit.SetPlayerVisibility(VisibilityState.Visible, reveal: true);
        batches.Add(deposit);
    }

    /// <summary>Draws the Deposits of <paramref name="match"/> within <paramref name="radius"/> of <paramref name="spot"/> no longer.</summary>
    public static void Clear(MatchController match, Vector3 spot, float radius)
    {
        foreach (Deposit deposit in match.Deposits.Where(deposit => deposit.GlobalPosition.DistanceTo(spot) < radius))
        {
            match.DepositsContainer?.Remove(deposit);
        }
    }
}

using System.Numerics;
using NexusClash.Data;
using NexusClash.Entities.Deposits;
using NexusClash.Match;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Views;
using NexusClash.World;

namespace NexusClash.Player;

/// <summary>Deposits under the cursor: how full one is, and whether it grows, as the local viewer sees or remembers it.</summary>
public sealed partial class HumanPlayerInput
{
    /// <summary>What the Deposit at <paramref name="screenPos"/> holds: "Wood 140/200, growing"; empty where there is none the viewer knows of.</summary>
    public string DepositHintAt(Godot.Vector2 screenPos)
    {
        if (_mainCamera == null || _isBoxDragging || _placementController is { IsPlacing: true }
            || ActiveMatch is not { LastView: MatchView view, Config: MatchConfig config, Definitions: MatchDefinitions definitions }
            || !PlayerWorldPicking.TryRaycastWorld(_mainCamera, screenPos, out Godot.Node? hitNode, out Godot.Vector3 hitPoint))
        {
            return string.Empty;
        }

        DepositView? shown = PlayerWorldPicking.FindAncestor<Deposit>(hitNode) is Deposit deposit
            ? view.TryGetDeposit(deposit.Id, out DepositView hit) ? hit : null
            : ReturningDepositAt(view, hitPoint.ToNumerics(), config.MapGeneration.DepositFootprint * 0.5f);
        return shown == null
            ? string.Empty
            : DepositText.Of(shown, config.Goods.GetDisplayName(shown.Good), definitions.ModeOrDefault(config.Mode).DepositGrowth);
    }

    /// <summary>The emptied Deposit that is to come back at <paramref name="point"/>, where nothing of it stands to point at; null when none is.</summary>
    private static DepositView? ReturningDepositAt(MatchView view, Vector3 point, Vector2 halfSize)
    {
        foreach (DepositView deposit in view.Deposits)
        {
            Vector3 offset = Vector3.Abs(deposit.Position - point);
            if (deposit.WillReturn && offset.X <= halfSize.X && offset.Z <= halfSize.Y)
            {
                return deposit;
            }
        }

        return null;
    }
}

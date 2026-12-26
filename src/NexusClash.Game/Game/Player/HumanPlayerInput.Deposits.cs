using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NexusClash.Data;
using NexusClash.Entities.Deposits;
using NexusClash.Match;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Views;
using NexusClash.World;

namespace NexusClash.Player;

/// <summary>Deposits under the cursor: how full one is, whether it grows, and whose roof it is in the coming Storm, as the local viewer sees or remembers it.</summary>
public sealed partial class HumanPlayerInput
{
    /// <summary>What the Deposit at <paramref name="screenPos"/> holds: "Wood 140/200, growing"; empty where there is none the viewer knows of.</summary>
    public string DepositHintAt(Godot.Vector2 screenPos)
    {
        if (_mainCamera == null || _isBoxDragging || _placementController is { IsPlacing: true }
            || ActiveMatch is not { LastView: MatchView view, Config: MatchConfig config }
            || !PlayerWorldPicking.TryRaycastWorld(_mainCamera, screenPos, out Godot.Node? hitNode, out Godot.Vector3 hitPoint))
        {
            return string.Empty;
        }

        DepositView? shown = PlayerWorldPicking.FindAncestor<Deposit>(hitNode) is Deposit deposit
            ? view.TryGetDeposit(deposit.Id, out DepositView hit) ? hit : null
            : ReturningDepositAt(view, hitPoint.ToNumerics(), config.MapGeneration.DepositFootprint * 0.5f);
        return shown == null ? string.Empty : DepositHintFor(shown);
    }

    /// <summary>What is said of <paramref name="shown"/> under the cursor.</summary>
    public string DepositHintFor(DepositView shown)
    {
        if (ActiveMatch is not { LastView: MatchView view, Config: MatchConfig config, Definitions: MatchDefinitions definitions })
        {
            return string.Empty;
        }

        string text = DepositText.Of(shown, config.Goods.GetDisplayName(shown.Good), definitions.ModeOrDefault(config.Mode).DepositGrowth);
        IReadOnlyList<BuildingView> spared = ActiveMatch.Cover?.SparedBy(shown.Id, view) ?? [];
        return spared.Count == 0 ? text : $"{text}\n{DepositText.Spares([.. spared.Select(building => NameOf(building, config))])}";
    }

    /// <summary>True while a selected Unit could fell a tree.</summary>
    public bool HasGatherersSelected => ActiveMatch?.Definitions is MatchDefinitions definitions
        && _selection.SelectedUnits.Any(unit => unit.Side == LocalSide && definitions.GetUnit(unit.Type).Gathering != null);

    /// <summary>"your Sawmill", or "Magenta's Sawmill" for an ally's.</summary>
    private string NameOf(BuildingView building, MatchConfig config) =>
        $"{(building.Side == LocalSide ? "your" : $"{SideNames.Of(building.Side)}'s")} {config.Buildings.GetDisplayName(building.Definition)}";

    /// <summary>The emptied Deposit that is to come back at <paramref name="point"/>, where nothing of it stands to point at; null when none is.</summary>
    private static DepositView? ReturningDepositAt(MatchView view, Vector3 point, Vector2 halfSize)
    {
        foreach (DepositView deposit in view.Deposits)
        {
            var offset = Vector3.Abs(deposit.Position - point);
            if (deposit.WillReturn && offset.X <= halfSize.X && offset.Z <= halfSize.Y)
            {
                return deposit;
            }
        }

        return null;
    }
}

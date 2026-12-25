using System.Collections.Generic;
using System.Linq;
using Godot;
using NexusClash.Entities.Units;
using NexusClash.Match;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Views;
using NexusClash.Systems.Orders;
using NexusClash.World.Stakes;

namespace NexusClash.Player;

/// <summary>Stakes from the local player: a right-click on one sends a selected Worker to pull it out, if the player may.</summary>
public sealed partial class HumanPlayerInput
{
    /// <summary>What a right-click on <paramref name="stake"/> does, or how long until it does something; empty without a selected Unit that builds.</summary>
    public string StakeHintFor(ClaimStake stake)
    {
        if (ActiveMatch is not { HasMatchEnded: false } || SelectedBuilders().Count == 0)
        {
            return string.Empty;
        }

        return MayPull(stake.Shown) ? "Right-click to pull out this stake"
            : $"{SideNames.Of(stake.Shown.Side)}'s stake: anyone may pull it out in {Mathf.CeilToInt(stake.Shown.SecondsLeft)} s";
    }

    /// <summary>Takes a right-click on <paramref name="stake"/> as an Order to pull it out; false when the player may not or nobody selected can, so the click means the ground.</summary>
    private bool TryRightClickStake(ClaimStake stake)
    {
        List<Unit> able = SelectedBuilders();
        if (able.Count == 0 || !MayPull(stake.Shown) || RefusalToGiveOrders() != null || ActiveMatch is not MatchController match)
        {
            return false;
        }

        SetRetrainJob(null);
        PingOrder(MatchOrderKind.PullStake, null, stake.GlobalPosition);
        match.Submit(
            MatchOrder.ForUnits(MatchOrderKind.PullStake, LocalSide, [.. able.Select(unit => unit.Id)], stake.Shown.Id),
            outcome => match.ReportRefusal(OrderRejectionText.Format(outcome)));
        return true;
    }

    private bool MayPull(StakeView stake) => stake.Side == LocalSide || stake.IsExpired;

    private List<Unit> SelectedBuilders() => ActiveMatch?.Definitions is not MatchDefinitions definitions ? []
        : [.. _selection.SelectedUnits.Where(unit => unit.Shown is UnitView shown && definitions.GetUnit(shown.Definition).CanBuild)];
}

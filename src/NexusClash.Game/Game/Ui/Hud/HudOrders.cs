using System;
using Godot;
using NexusClash.Match;
using NexusClash.Simulation.Orders;
using NexusClash.Systems.Orders;
using NexusClash.App;
using NexusClash.Systems.Lan;

namespace NexusClash.Ui.Hud;

/// <summary>How a button of the HUD gives an Order: with a click, and with the reason said when the match refuses it.</summary>
public static class HudOrders
{
    /// <summary>Gives <paramref name="order"/> for <paramref name="control"/> and answers true; nothing before a LAN match has started, or once the match is over.</summary>
    /// <param name="answered">Told what the Order did as well.</param>
    public static bool Give(Node control, MatchController? match, MatchOrder order, Action<OrderOutcome>? answered = null)
    {
        if (match == null || match.HasMatchEnded || LanSession.From(control) is { IsLanMatch: true, IsGameplayReady: false })
        {
            return false;
        }

        NexusClashAudio.PlayCue(control, AudioCue.UiClick);
        match.Submit(order, outcome =>
        {
            match.ReportRefusal(OrderRejectionText.Format(outcome));
            answered?.Invoke(outcome);
        });
        return true;
    }
}

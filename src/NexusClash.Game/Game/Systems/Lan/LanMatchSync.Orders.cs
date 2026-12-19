using NexusClash.Simulation;
using NexusClash.Simulation.Net;
using NexusClash.Simulation.Orders;

namespace NexusClash.Systems.Lan;

/// <summary>
/// The one order-forwarding path (ADR 0001): a Guest's <see cref="Match.MatchController.Submit(SideId, MatchOrder, System.Action{OrderOutcome}?)"/>
/// sends each order here in the core <see cref="OrderCodec"/> format, tagged by the Guest; the Host
/// authenticates only which Side the Guest's Seat plays, submits the order as that Side's to its own
/// match, and sends the match's <see cref="OrderOutcome"/> back under the Guest's tag
/// (<see cref="OrderOutcomeCodec"/>). Every rule check, and the wording of a refusal, stays out of the LAN layer.
/// </summary>
public sealed partial class LanMatchSync
{
    /// <summary>On a Guest: how many outcomes the Host sent back, and the last one.</summary>
    public int OrderOutcomesReceived { get; private set; }

    public OrderOutcome? LastOrderOutcome { get; private set; }

    /// <summary>On the Host: how many Guest orders arrived.</summary>
    public int OrdersReceived { get; private set; }

    /// <summary>On a Guest: how many orders it sent the Host.</summary>
    public int OrdersSentToHost { get; private set; }

    /// <summary>
    /// On a Guest: sends <paramref name="tagged"/> to the Host. False when it could not go (no session, or
    /// the match not playing yet), so no outcome will come back for it.
    /// </summary>
    public bool SendOrderToHost(TaggedOrder tagged)
    {
        if (_session == null || _session.Mode != NetworkRole.LanGuest || !_session.IsGameplayReady)
        {
            return false;
        }

        OrdersSentToHost++;
        using PacketWriter writer = new(64 + (tagged.Order.Robots.Count * 4));
        OrderCodec.Write(writer, tagged);
        _session.SendMessageToHost(LanMessages.CmdOrder, writer);
        return true;
    }

    private void HandleOrderReceived(ulong senderClientId, PacketReader reader)
    {
        if (_session == null || _session.Mode != NetworkRole.LanHost)
        {
            return;
        }

        TaggedOrder tagged = OrderCodec.Read(reader);
        if (!TryGetCommandSide(senderClientId, out SideId side))
        {
            // A Spectator, or an order before the match plays: refused, so the Guest hears an outcome for every order.
            SendOutcomeToGuest(senderClientId, OrderOutcome.Refuse(tagged.Tag, tagged.Order.Kind, OrderRejection.InvalidOrder));
            return;
        }

        OrdersReceived++;
        _match!.Submit(side, tagged.Order, outcome => SendOutcomeToGuest(senderClientId, outcome with { Tag = tagged.Tag }));

        // A Guest's Surrender of its own, still-playing Side is decided at once, as the Host's own is
        // (MatchController.Surrender); any other order, a refused Surrender included, waits for the next tick.
        if (tagged.Order.Kind == MatchOrderKind.Surrender && tagged.Order.Side == side && !_match.IsDefeated(side)
            && !_match.IsInTick && !_match.HasMatchEnded)
        {
            _match.RunTicks(1);
        }
    }

    private void SendOutcomeToGuest(ulong guestPeerId, OrderOutcome outcome)
    {
        if (_session == null || _session.Mode != NetworkRole.LanHost)
        {
            return;
        }

        using PacketWriter writer = new(32);
        OrderOutcomeCodec.Write(writer, outcome);
        _session.SendMessageToGuest(guestPeerId, LanMessages.OrderOutcome, writer);
    }

    private void HandleOrderOutcomeReceived(ulong senderClientId, PacketReader reader)
    {
        OrderOutcome outcome = OrderOutcomeCodec.Read(reader);
        OrderOutcomesReceived++;
        LastOrderOutcome = outcome;
        _match?.AnswerForwardedOrder(outcome);
    }

    /// <summary>On a Guest: the refusal text its own orders got, as the player saw it.</summary>
    private void HandleGuestOrderRefused(string reason) => LastFeedbackMessage = reason;
}

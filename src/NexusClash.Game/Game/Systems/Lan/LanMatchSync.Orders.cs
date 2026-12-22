using System.Collections.Generic;
using NexusClash.Simulation;
using NexusClash.Simulation.Net;
using NexusClash.Simulation.Orders;

namespace NexusClash.Systems.Lan;

/// <summary>
/// The one order-forwarding path (ADR 0001): a Guest's <see cref="Match.MatchController.Submit(SideId, MatchOrder, System.Action{OrderOutcome}?)"/>
/// sends each order here in the core <see cref="OrderCodec"/> format, tagged by the Guest; the Host
/// authenticates only which Side the Guest's Seat plays, submits the order as that Side's to its own
/// match, and sends the match's <see cref="OrderOutcome"/> back under the Guest's tag
/// (<see cref="OrderOutcomeCodec"/>). Every rule check, and the wording of a refusal, stays out of the LAN layer;
/// the LAN layer only refuses a Guest's orders beyond <see cref="MaxGuestOrdersPerTick"/> in one tick.
/// </summary>
public sealed partial class LanMatchSync
{
    /// <summary>
    /// The most orders the Host takes from one Guest for one tick. A player gives a handful a tick at
    /// most; beyond it the rest are refused at once, so a flood of packets cannot stall the Host's tick.
    /// </summary>
    public const int MaxGuestOrdersPerTick = 16;

    /// <summary>On the Host: how many orders each Guest gave for the tick <see cref="_orderCountTick"/>.</summary>
    private readonly Dictionary<ulong, int> _ordersThisTick = new();
    private long _orderCountTick = -1;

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
        if (!TakeOrderAllowance(senderClientId))
        {
            SendOutcomeToGuest(senderClientId, OrderOutcome.Refuse(tagged.Tag, tagged.Order.Kind, OrderRejection.InvalidOrder));
            return;
        }

        // A Guest's Surrender the match would accept is decided at once, as the Host's own is
        // (MatchController.Surrender); any other order, a refused Surrender included, waits for the next tick.
        bool decideNow = !_match!.IsInTick && _match.Simulation is { } simulation && simulation.WouldAcceptSurrender(side, tagged.Order);
        _match.Submit(side, tagged.Order, outcome => SendOutcomeToGuest(senderClientId, outcome with { Tag = tagged.Tag }));
        if (decideNow)
        {
            _match.RunTicks(1);
        }
    }

    /// <summary>Counts one more order from Guest <paramref name="guestPeerId"/> for the next tick; false once it gave <see cref="MaxGuestOrdersPerTick"/>.</summary>
    private bool TakeOrderAllowance(ulong guestPeerId) =>
        TakeAllowance(_ordersThisTick, ref _orderCountTick, guestPeerId, MaxGuestOrdersPerTick);

    /// <summary>
    /// Counts one more message from Guest <paramref name="guestPeerId"/> in <paramref name="given"/>,
    /// which counts the tick <paramref name="countedTick"/>; false once it sent <paramref name="max"/> this tick.
    /// </summary>
    private bool TakeAllowance(Dictionary<ulong, int> given, ref long countedTick, ulong guestPeerId, int max)
    {
        long tick = _match!.CurrentTick;
        if (tick != countedTick)
        {
            countedTick = tick;
            given.Clear();
        }

        int count = given.GetValueOrDefault(guestPeerId);
        if (count >= max)
        {
            return false;
        }

        given[guestPeerId] = count + 1;
        return true;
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

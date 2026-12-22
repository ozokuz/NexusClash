using System;
using NexusClash.Simulation.Net;

namespace NexusClash.Systems.Lan;

/// <summary>
/// The one order route between Guest and Host (ADR 0001): every order a Guest gives travels as a
/// <see cref="LanMessages.CmdOrder"/> and its outcome comes back as a <see cref="LanMessages.OrderOutcome"/>,
/// both in the core codecs' format. A Guest's placement queries (#54) travel the same way.
/// </summary>
public sealed partial class LanSession
{
    /// <summary>Raised on the Host when a Guest sends an order.</summary>
    public event Action<ulong, PacketReader>? OrderReceived;

    /// <summary>Raised on a Guest when the Host answers one of its orders.</summary>
    public event Action<ulong, PacketReader>? OrderOutcomeReceived;

    private void HandleOrderMessage(ulong senderClientId, PacketReader reader)
    {
        if (_mode == NetworkRole.LanHost)
        {
            OrderReceived?.Invoke(senderClientId, reader);
        }
    }

    private void HandleOrderOutcomeMessage(ulong senderClientId, PacketReader reader)
    {
        if (_mode == NetworkRole.LanGuest)
        {
            OrderOutcomeReceived?.Invoke(senderClientId, reader);
        }
    }

    /// <summary>Raised on the Host when a Guest asks whether a placement would be accepted.</summary>
    public event Action<ulong, PacketReader>? PlacementQueryReceived;

    /// <summary>Raised on a Guest when the Host answers one of its placement queries.</summary>
    public event Action<ulong, PacketReader>? PlacementAnswerReceived;

    private void HandlePlacementQueryMessage(ulong senderClientId, PacketReader reader)
    {
        if (_mode == NetworkRole.LanHost)
        {
            PlacementQueryReceived?.Invoke(senderClientId, reader);
        }
    }

    private void HandlePlacementAnswerMessage(ulong senderClientId, PacketReader reader)
    {
        if (_mode == NetworkRole.LanGuest)
        {
            PlacementAnswerReceived?.Invoke(senderClientId, reader);
        }
    }
}

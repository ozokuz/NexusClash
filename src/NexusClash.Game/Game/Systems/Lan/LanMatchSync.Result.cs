using System;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Victory;
using NexusClash.Simulation.Net;

namespace NexusClash.Systems.Lan;

/// <summary>
/// How a LAN match ends: a seated Guest's Surrender is a command the Host applies (ADR 0001); every
/// Guest plays the defeats and the end from the events in the Host's snapshots.
/// </summary>
public sealed partial class LanMatchSync
{
    public int SurrendersSentToHost { get; private set; }

    /// <summary>Sends the Guest's Surrender to the Host, which applies it and broadcasts the result.</summary>
    public void SendSurrenderToHost()
    {
        if (_session == null || _session.Mode != NetworkRole.LanGuest)
        {
            return;
        }

        SurrendersSentToHost++;
        _session.SendMessageToHost(LanMessages.CmdSurrender, null);
    }
}

namespace NexusClash.Systems.Lan;

/// <summary>Why the Host closed the LAN session on the Guest, sent with <see cref="LanMessages.MatchClosed"/>.</summary>
public enum MatchClosedReason
{
    /// <summary>The Host cancelled Match setup or quit to the title.</summary>
    HostClosed = 0,
    /// <summary>The Host switched Match setup from LAN to Solo.</summary>
    HostSwitchedToSolo = 1,
}

using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using Godot;

namespace NexusClash.Tests.Shared;

/// <summary>
/// Stands in for the shipped build before #101, which has no join handshake, over raw ENet on
/// 127.0.0.1. It frames packets as that build did (message name, payload length, payload). As a
/// Host it sends its six-byte Match settings (Mode, Starting resources, Deposit yield and three
/// Cluster levels) the moment a Guest connects and ignores everything it doesn't know. As a Guest it
/// never sends a version, and it reads a Match closed message as that build would.
/// </summary>
internal sealed class PreHandshakeLanPeer : IDisposable
{
    private const string MatchSettingsMessage = "NexusClash.MatchSettings";
    private const string MatchClosedMessage = "NexusClash.MatchClosed";

    private readonly ENetMultiplayerPeer _peer = new();
    private readonly bool _isHost;

    private PreHandshakeLanPeer(bool isHost)
    {
        this._isHost = isHost;
        _peer.PeerConnected += OnPeerConnected;
    }

    /// <summary>The names of the messages received, in order.</summary>
    public List<string> Received { get; } = new();

    /// <summary>
    /// What the shipped build's title menu would show after the Host closed the session, from the
    /// Match closed reason byte; empty until one arrives.
    /// </summary>
    public string TitleNotice { get; private set; } = string.Empty;

    /// <summary>True once the other side has dropped this Guest (or this peer was closed).</summary>
    public bool IsDisconnected => _peer.GetConnectionStatus() == MultiplayerPeer.ConnectionStatus.Disconnected;

    public static PreHandshakeLanPeer Host(int port)
    {
        PreHandshakeLanPeer host = new(isHost: true);
        if (host._peer.CreateServer(port, maxClients: 2) != Error.Ok)
        {
            throw new InvalidOperationException($"Could not listen on {port}.");
        }

        return host;
    }

    public static PreHandshakeLanPeer Guest(int port)
    {
        PreHandshakeLanPeer guest = new(isHost: false);
        if (guest._peer.CreateClient("127.0.0.1", port) != Error.Ok)
        {
            throw new InvalidOperationException($"Could not connect to {port}.");
        }

        return guest;
    }

    /// <summary>Polls the connection and reads any packets that arrived.</summary>
    public void Poll()
    {
        if (_peer.GetConnectionStatus() == MultiplayerPeer.ConnectionStatus.Disconnected)
        {
            return;
        }

        _peer.Poll();
        while (_peer.GetAvailablePacketCount() > 0)
        {
            byte[] packet = _peer.GetPacket();
            using BinaryReader reader = new(new MemoryStream(packet), Encoding.UTF8);
            string name = reader.ReadString();
            int length = reader.ReadInt32();
            Received.Add(name);
            if (name == MatchClosedMessage && length > 0)
            {
                TitleNotice = reader.ReadByte() == 1 ? "Host switched to Solo" : "Host closed the match";
            }
        }
    }

    public void Dispose()
    {
        _peer.PeerConnected -= OnPeerConnected;
        if (_peer.GetConnectionStatus() != MultiplayerPeer.ConnectionStatus.Disconnected)
        {
            _peer.Close();
        }

        _peer.Dispose();
    }

    private void OnPeerConnected(long peerId)
    {
        if (!_isHost)
        {
            return;
        }

        // Solo, Standard, Standard, then the retired Home, Neutral and Crystal Cluster levels.
        byte[] payload = [0, 1, 1, 1, 1, 1];
        using MemoryStream stream = new();
        using (BinaryWriter writer = new(stream, Encoding.UTF8, leaveOpen: true))
        {
            writer.Write(MatchSettingsMessage);
            writer.Write(payload.Length);
            writer.Write(payload);
        }

        _peer.TransferMode = MultiplayerPeer.TransferModeEnum.Reliable;
        _peer.TransferChannel = 0;
        _peer.SetTargetPeer((int)peerId);
        _peer.PutPacket(stream.ToArray());
    }
}

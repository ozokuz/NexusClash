using Godot;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.MapGeneration;
using NexusClash.Simulation.Net;
using NexusClash.Simulation.Replays;

namespace NexusClash.Systems.Lan;

/// <summary>
/// The game and Map generator versions a LAN Guest must share with the Host. A seed only builds
/// the same Map within one version (ADR 0008), so the join handshake turns away any mismatch.
/// The game version carries the <see cref="Simulation.SimulationVersion"/> (ADR 0011), so a Replay or Guest
/// from another simulation version is refused like one from another game version; over LAN it
/// travels as the core <see cref="Handshake"/>, which names the simulation version on its own too.
/// </summary>
public sealed record LanBuildVersion(string GameVersion, int MapGeneratorVersion, int SimulationVersion = Simulation.SimulationVersion.Current)
{
    /// <summary>The join handshake a Guest on this version sends.</summary>
    public Handshake ToHandshake() => new(GameVersion, SimulationVersion, MapGeneratorVersion);

    /// <summary>The version a Guest's <paramref name="handshake"/> names.</summary>
    public static LanBuildVersion From(Handshake handshake)
    {
        System.ArgumentNullException.ThrowIfNull(handshake);
        return new LanBuildVersion(handshake.Build, handshake.MapGeneratorVersion, handshake.SimulationVersion);
    }

    /// <summary>The version of this running build. One whose worlds have their unlisted fills (<see cref="FillSwitch"/>) makes other Maps, so it says so, and plays only with others like it.</summary>
    public static LanBuildVersion Current => new(
        $"{ProjectSettings.GetSetting("application/config/version", string.Empty).AsString()}+sim{Simulation.SimulationVersion.Current}{(FillSwitch.IsOn ? "+fills" : string.Empty)}",
        MapGenerator.Version);

    /// <summary>The version as shown to players, such as "v2.0.0+sim2 (Map generator 4)".</summary>
    public override string ToString() => $"v{GameVersion} (Map generator {MapGeneratorVersion})";

    /// <summary>The reason a Guest on <paramref name="guest"/> is turned away by a Host on <paramref name="host"/>.</summary>
    public static string DescribeMismatch(LanBuildVersion host, LanBuildVersion guest)
        => $"Host is running a different version: {host}. You have {guest}.";

    /// <summary>The reason a Guest on <paramref name="guest"/> leaves a Host whose build has no join handshake.</summary>
    public static string DescribePreHandshakeHost(LanBuildVersion guest)
        => $"Host is running an older version without the version check. You have {guest}.";

    /// <summary>What a Host on <paramref name="host"/> is told after turning away a Guest that never sent its version.</summary>
    public static string DescribePreHandshakeGuestTurnedAway(LanBuildVersion host)
        => $"A Guest on an older version without the version check was turned away. You have {host}.";

    /// <summary>The reason a Guest that never sent its version is given, should it be a slow build with the handshake.</summary>
    public static string DescribeNoVersionSent(LanBuildVersion host)
        => $"Host is running {host} and got no version from this game in time.";

    /// <summary>What a Host on <paramref name="host"/> is told after turning away a Guest on <paramref name="guest"/>.</summary>
    public static string DescribeTurnedAway(LanBuildVersion host, LanBuildVersion guest)
        => $"A Guest on {guest} was turned away. You have {host}.";
}

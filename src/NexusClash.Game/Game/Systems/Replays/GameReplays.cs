using System;
using System.Collections.Generic;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.MapGeneration;
using NexusClash.Simulation.Net;
using NexusClash.Simulation.Replays;
using NexusClash.Simulation.Victory;
using NexusClash.Systems.Lan;

namespace NexusClash.Systems.Replays;

/// <summary>
/// The game's part of a core <see cref="Replay"/> (ADR 0009): its header's opaque settings hold the
/// <see cref="Match.MatchSettings"/> in their LAN encoding, then the Sides that started knowing the
/// enemy starting HQs, which playback builds its Fog of war from.
/// </summary>
public static class GameReplays
{
    /// <summary>A header for a match played on this build with <paramref name="settings"/>.</summary>
    public static ReplayHeader NewHeader(
        MatchSettings settings,
        IReadOnlyList<SideId> sidesKnowingEnemyHqs,
        DateTime recordedAtUtc,
        long lengthTicks,
        bool finished,
        SideId? winner,
        MatchEndReason endReason,
        bool kept = false)
    {
        ArgumentNullException.ThrowIfNull(settings);
        ArgumentNullException.ThrowIfNull(sidesKnowingEnemyHqs);
        using PacketWriter writer = new(128);
        LanMessages.WriteMatchSettings(writer, settings.WithCharactersDrawn());
        writer.WriteCount(sidesKnowingEnemyHqs.Count);
        foreach (SideId side in sidesKnowingEnemyHqs)
        {
            writer.Write(side);
        }

        return new ReplayHeader(
            SimulationVersion.Current,
            MapGenerator.Version,
            LanBuildVersion.Current.GameVersion,
            recordedAtUtc.ToUniversalTime().Ticks,
            writer.ToArray(),
            lengthTicks,
            finished,
            winner,
            endReason,
            kept)
        {
            Mode = settings.Mode,
            Environment = settings.Environment,
        };
    }

    /// <summary>The Match settings the recorded match was played with.</summary>
    public static MatchSettings MatchSettings(this ReplayHeader header)
    {
        ArgumentNullException.ThrowIfNull(header);
        using PacketReader reader = new(header.Settings);
        return ReadMatchSettings(reader, header);
    }

    /// <summary>The Sides whose Team started knowing the enemy starting HQs in the recorded match.</summary>
    public static IReadOnlyList<SideId> SidesKnowingEnemyHqs(this ReplayHeader header)
    {
        ArgumentNullException.ThrowIfNull(header);
        using PacketReader reader = new(header.Settings);
        ReadMatchSettings(reader, header);
        var sides = new SideId[reader.ReadCount()];
        for (int i = 0; i < sides.Length; i++)
        {
            sides[i] = reader.ReadSide();
        }

        return sides;
    }

    /// <summary>The first <see cref="SimulationVersion"/> whose Replays carry the characters of the Bots.</summary>
    private const int CharactersSince = 93;

    /// <summary>The first one whose Replays carry what the Host changed about the economy.</summary>
    private const int EconomySince = 94;

    /// <summary>The first one whose Replays say whether there are Schemes, Patents and shocks.</summary>
    private const int CardSwitchesSince = 106;

    /// <summary>The first one whose Replays say how often Map events come.</summary>
    private const int MapEventsSince = 132;

    /// <summary>The first one whose Replays say how many Glades there are.</summary>
    private const int GladesSince = 133;

    /// <summary>The first one whose Replays say whether neutral peoples live on the Map.</summary>
    private const int PeoplesSince = 151;

    /// <summary>The first one whose Replays say which kinds of Map event come and how dangerous Glades may be.</summary>
    private const int KindsSince = 159;

    /// <summary>The first one whose Replays say what is changed about the world.</summary>
    private const int ModifiersSince = 186;

    private static MatchSettings ReadMatchSettings(PacketReader reader, ReplayHeader header) => LanMessages.ReadMatchSettings(reader, FormatOf(header));

    /// <summary>What the header's Match settings hold: one that names no Match mode or no Environment is from before they did.</summary>
    private static MatchSettingsFormat FormatOf(ReplayHeader header) => header switch
    {
        { Mode: null } => MatchSettingsFormat.Original,
        { Environment: null } => MatchSettingsFormat.WithMode,
        { SimulationVersion: < CharactersSince } => MatchSettingsFormat.WithEnvironment,
        { SimulationVersion: < EconomySince } => MatchSettingsFormat.WithCharacters,
        { SimulationVersion: < CardSwitchesSince } => MatchSettingsFormat.WithEconomy,
        { SimulationVersion: < MapEventsSince } => MatchSettingsFormat.WithCardSwitches,
        { SimulationVersion: < GladesSince } => MatchSettingsFormat.WithMapEvents,
        { SimulationVersion: < PeoplesSince } => MatchSettingsFormat.WithGlades,
        { SimulationVersion: < KindsSince } => MatchSettingsFormat.WithPeoples,
        { SimulationVersion: < ModifiersSince } => MatchSettingsFormat.WithKinds,
        _ => MatchSettingsFormat.Current,
    };

    /// <summary>The build that recorded the Replay, as players see it: "v2.0.0+sim2 (Map generator 4)".</summary>
    public static string VersionOf(ReplayHeader header)
    {
        ArgumentNullException.ThrowIfNull(header);
        return new LanBuildVersion(header.GameVersion, header.MapGeneratorVersion, header.SimulationVersion).ToString();
    }

    /// <summary>When the recorded match ended or stopped being recorded.</summary>
    public static DateTime RecordedAtUtc(this ReplayHeader header)
    {
        ArgumentNullException.ThrowIfNull(header);
        return new DateTime(header.RecordedAtUtcTicks, DateTimeKind.Utc);
    }

    /// <summary>The Match settings playback builds its match from: the recorded ones with every Seat a Bot, so nobody holds a Seat, and the Factions the header says the Sides played.</summary>
    public static MatchSettings PlaybackSettings(this Replay replay)
    {
        ArgumentNullException.ThrowIfNull(replay);
        MatchSettings recorded = replay.Header.MatchSettings();
        var bots = new SeatOccupant[recorded.Seats.Count];
        Array.Fill(bots, SeatOccupant.Bot);
        return recorded with { Seats = MatchSeats.Of(bots), Factions = replay.Header.Factions, AreCharactersDrawn = true };
    }
}

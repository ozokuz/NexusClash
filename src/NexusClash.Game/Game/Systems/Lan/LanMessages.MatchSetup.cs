using System;
using System.IO;
using NexusClash.Match;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation;
using NexusClash.Simulation.Net;
using NexusClash.Simulation.MapGeneration;

namespace NexusClash.Systems.Lan;

public static partial class LanMessages
{
    /// <summary>
    /// Host → Guest: the Host's current Match settings, sent on join and after every change. They
    /// carry the Match mode, the Environment, each Seat's Faction and Bot character, Hidden map, the preset names, the Map seed, every Map setting and what the Host changed about the economy, so the Guest shows them
    /// and generates the same Map (ADR 0008).
    /// </summary>
    public const string MatchSettingsUpdate = "NexusClash.MatchSettings";

    /// <summary>Guest → Host: the Guest's <see cref="LanBuildVersion"/>, sent once connected; the Host answers with its Match settings or <see cref="JoinRejected"/>.</summary>
    public const string JoinRequest = "NexusClash.JoinRequest";

    /// <summary>Host → Guest: the Guest was turned away, with the reason to show on the Join Match dialog.</summary>
    public const string JoinRejected = "NexusClash.JoinRejected";

    /// <summary>Host → Guest: the Host closed the session, with a <see cref="MatchClosedReason"/>.</summary>
    public const string MatchClosed = "NexusClash.MatchClosed";

    /// <summary>Guest → Host: the Guest is leaving the session to the title menu.</summary>
    public const string GuestLeave = "NexusClash.GuestLeave";

    /// <summary>Host → Guest: the Host went from the result screen back to Match setup; the Guest follows.</summary>
    public const string ReturnToMatchSetup = "NexusClash.ReturnToMatchSetup";

    public static void WriteMatchClosed(PacketWriter writer, MatchClosedReason reason)
    {
        ArgumentNullException.ThrowIfNull(writer);
        writer.Write((byte)reason);
    }

    /// <summary>Reads a reason written by <see cref="WriteMatchClosed"/>; throws on an unknown reason.</summary>
    public static MatchClosedReason ReadMatchClosed(PacketReader reader)
    {
        ArgumentNullException.ThrowIfNull(reader);
        return ReadLevel<MatchClosedReason>(reader);
    }

    /// <summary>The message the Guest sees on the title menu for <paramref name="reason"/>.</summary>
    public static string Describe(MatchClosedReason reason) => reason switch
    {
        MatchClosedReason.HostSwitchedToSolo => "Host switched to Solo",
        _ => "Host closed the match",
    };

    public static void WriteJoinRequest(PacketWriter writer, LanBuildVersion version)
    {
        ArgumentNullException.ThrowIfNull(writer);
        ArgumentNullException.ThrowIfNull(version);
        using PacketWriter handshake = new(64);
        version.ToHandshake().Write(handshake);
        writer.WriteRaw(handshake.ToArray());
    }

    /// <summary>Reads a version written by <see cref="WriteJoinRequest"/>.</summary>
    public static LanBuildVersion ReadJoinRequest(PacketReader reader)
    {
        ArgumentNullException.ThrowIfNull(reader);
        using PacketReader handshake = new(reader.ReadBytes(reader.Remaining));
        try
        {
            return LanBuildVersion.From(Handshake.Read(handshake));
        }
        catch (InvalidDataException e)
        {
            throw new EndOfStreamException(e.Message, e);
        }
    }

    public static void WriteMatchSettings(PacketWriter writer, MatchSettings settings)
    {
        ArgumentNullException.ThrowIfNull(writer);
        ArgumentNullException.ThrowIfNull(settings);
        writer.Write(settings.Mode);
        writer.Write(settings.Environment);
        writer.Write((byte)settings.Format);
        SeatOccupant[] seats = settings.Seats.ToArray();
        writer.Write((byte)seats.Length);
        foreach (SeatOccupant occupant in seats)
        {
            writer.Write((byte)occupant);
        }

        writer.Write((byte)settings.Factions.Count);
        foreach (DefinitionId faction in settings.Factions)
        {
            writer.Write(faction);
        }

        writer.Write((byte)settings.Characters.Count);
        foreach (DefinitionId? character in settings.Characters)
        {
            writer.WriteOptional(character);
        }

        writer.Write((byte)settings.StartingResources);
        writer.Write((byte)settings.DepositYield);
        writer.Write(settings.HiddenMap);
        writer.Write(settings.MapPresetName);
        writer.Write(settings.MatchPresetName);
        writer.Write(settings.MapSeed);
        writer.Write((byte)((int)settings.Map.Shape | ((settings.Map.FillDensity is { } density ? FillDensity.Dense - density : UsualDensity) << DensityShift)));
        writer.Write(settings.Map.Width);
        writer.Write(settings.Map.Depth);
        writer.Write((byte)settings.Map.Clusters.Count);
        foreach (ClusterCount clusters in settings.Map.Clusters)
        {
            writer.Write(clusters.Good);
            writer.Write(clusters.Count);
        }

        writer.Write(settings.Map.StarterClustersPerSide);
        writer.Write(settings.Map.ClusterSpread);
        writer.Write(settings.Map.PreferHighGround);
        writer.Write(settings.Map.ElevationLevels);
        writer.Write(settings.Map.ElevationCoverage);
        writer.Write(settings.Map.ObstacleDensity);
        writer.Write(settings.Map.ObstacleBias);
        WriteOptional(writer, settings.Economy.LengthSeconds);
        WriteOptional(writer, settings.Economy.OpeningCredits);
        writer.Write(settings.Economy.HasClaims);
        writer.Write(settings.Economy.HasTraders);
        writer.Write(settings.Economy.HasSchemes);
        writer.Write(settings.Economy.HasPatents);
        writer.Write(settings.Economy.HasShocks);
        writer.Write((byte)settings.Economy.Events.Pace);
        writer.Write((byte)settings.Economy.Events.Prizes);
        writer.Write(settings.Economy.Events.IsCallOnly);
        writer.Write((byte)settings.Glades);
        writer.Write((byte)settings.Economy.Events.Peoples);
        writer.Write((byte)settings.Economy.Events.LeftOutKinds);
        writer.Write((byte)settings.GladeDangers);
        writer.Write((byte)settings.Modifiers.Count);
        foreach (WorldModifier modifier in settings.Modifiers)
        {
            writer.Write((byte)modifier.Kind);
            writer.WriteOptional(modifier.StormOf);
        }
    }

    private static ValueList<WorldModifier> ReadModifiers(PacketReader reader)
    {
        var modifiers = new WorldModifier[Math.Min((int)reader.ReadByte(), WorldModifiers.Most + 1)];
        for (int i = 0; i < modifiers.Length; i++)
        {
            modifiers[i] = new WorldModifier(ReadLevel<WorldModifierKind>(reader), reader.ReadOptionalDefinitionId());
        }

        ValueList<WorldModifier> read = [.. modifiers];
        return WorldModifiers.AreSound(read) ? read : throw new InvalidDataException("No match can have these modifiers.");
    }

    private static void WriteOptional(PacketWriter writer, int? value)
    {
        writer.Write(value.HasValue);
        if (value is int number)
        {
            writer.Write(number);
        }
    }

    private static int? ReadOptional(PacketReader reader) => reader.ReadBool() ? reader.ReadInt32() : null;

    private static EconomySettings ReadEconomy(PacketReader reader, MatchSettingsFormat format)
    {
        EconomySettings read = new() { LengthSeconds = ReadOptional(reader), OpeningCredits = ReadOptional(reader), HasClaims = reader.ReadBool(), HasTraders = reader.ReadBool() };
        if (format >= MatchSettingsFormat.WithCardSwitches)
        {
            read = read with { HasSchemes = reader.ReadBool(), HasPatents = reader.ReadBool(), HasShocks = reader.ReadBool() };
        }

        if (format >= MatchSettingsFormat.WithMapEvents)
        {
            read = read with { Events = new MapEventSettings { Pace = ReadLevel<EventPace>(reader), Prizes = ReadLevel<EventPrizes>(reader), IsCallOnly = reader.ReadBool() } };
        }

        return read.IsSound ? read : throw new InvalidDataException("No match can have these economy settings.");
    }

    /// <summary>
    /// Reads settings written by <see cref="WriteMatchSettings"/>; false when the packet is not one,
    /// such as the shorter settings a build without the join handshake sends.
    /// </summary>
    public static bool TryReadMatchSettings(PacketReader reader, out MatchSettings settings)
    {
        ArgumentNullException.ThrowIfNull(reader);
        try
        {
            MatchSettings read = ReadMatchSettings(reader);
            if (!reader.HasRemaining)
            {
                settings = read;
                return true;
            }
        }
        catch (Exception ex) when (ex is EndOfStreamException or InvalidDataException)
        {
        }

        settings = MatchSettings.Default;
        return false;
    }

    /// <summary>
    /// Reads settings written by <see cref="WriteMatchSettings"/>; throws on an unknown level. Those
    /// in an older <paramref name="format"/> are in Short Combat or in the Forest World where they name neither, leave Bot characters to chance and the economy as the mode has it.
    /// </summary>
    public static MatchSettings ReadMatchSettings(PacketReader reader, MatchSettingsFormat format = MatchSettingsFormat.Current)
    {
        ArgumentNullException.ThrowIfNull(reader);
        // Read in wire order before constructing: the Map comes last on the wire but is a constructor
        // argument, and supplying it keeps decoding free of the match rules.
        DefinitionId mode = format >= MatchSettingsFormat.WithMode ? reader.ReadDefinitionId() : MatchSettings.ShortCombat;
        DefinitionId environment = format >= MatchSettingsFormat.WithEnvironment ? reader.ReadDefinitionId() : MatchSettings.ForestWorld;
        MatchFormat matchFormat = ReadLevel<MatchFormat>(reader);
        int seatCount = reader.ReadByte();
        if (seatCount != MatchFormats.SideCount(matchFormat))
        {
            throw new InvalidDataException($"{seatCount} Seats don't fit Format {matchFormat}.");
        }

        var seats = new SeatOccupant[seatCount];
        for (int i = 0; i < seatCount; i++)
        {
            seats[i] = ReadLevel<SeatOccupant>(reader);
        }

        int factionCount = reader.ReadByte();
        if (factionCount > seatCount)
        {
            throw new InvalidDataException($"{factionCount} Factions don't fit {seatCount} Seats.");
        }

        var factions = new DefinitionId[factionCount];
        for (int i = 0; i < factionCount; i++)
        {
            factions[i] = reader.ReadDefinitionId();
        }

        int characterCount = format >= MatchSettingsFormat.WithCharacters ? reader.ReadByte() : 0;
        if (characterCount > seatCount)
        {
            throw new InvalidDataException($"{characterCount} Bot characters don't fit {seatCount} Seats.");
        }

        var characters = new DefinitionId?[characterCount];
        for (int i = 0; i < characterCount; i++)
        {
            characters[i] = reader.ReadOptionalDefinitionId();
        }

        StartingResourcesLevel startingResources = ReadLevel<StartingResourcesLevel>(reader);
        DepositYieldLevel depositYield = ReadLevel<DepositYieldLevel>(reader);
        bool hiddenMap = reader.ReadBool();
        string mapPresetName = reader.ReadString();
        string matchPresetName = reader.ReadString();
        int mapSeed = reader.ReadInt32();
        MapSettings map = ReadMap(reader);
        EconomySettings economy = format >= MatchSettingsFormat.WithEconomy ? ReadEconomy(reader, format) : new EconomySettings();

        // There were none before they were a setting.
        GladeAmount glades = format >= MatchSettingsFormat.WithGlades ? ReadLevel<GladeAmount>(reader) : GladeAmount.Off;
        if (format >= MatchSettingsFormat.WithPeoples)
        {
            economy = economy with { Events = economy.Events with { Peoples = ReadLevel<PeoplesChoice>(reader) } };
        }

        GladeDangers dangers = GladeDangers.All;
        if (format >= MatchSettingsFormat.WithKinds)
        {
            economy = economy with { Events = economy.Events with { LeftOutKinds = reader.ReadByte() } };
            dangers = ReadLevel<GladeDangers>(reader);
            if (!economy.IsSound)
            {
                throw new InvalidDataException("There is no such kind of Map event.");
            }
        }

        return new MatchSettings(startingResources, depositYield, map)
        {
            Mode = mode,
            Environment = environment,
            Format = matchFormat,
            Seats = MatchSeats.Of(seats),
            Factions = [.. factions],
            Characters = [.. characters],
            HiddenMap = hiddenMap,
            MapPresetName = mapPresetName,
            MatchPresetName = matchPresetName,
            MapSeed = mapSeed,
            Economy = economy,
            Glades = glades,
            GladeDangers = dangers,
            Modifiers = format >= MatchSettingsFormat.Current ? ReadModifiers(reader) : [],
        };
    }

    /// <summary>
    /// Where in the byte of the Shape the density of the fill is, counted down from dense: settings from before there were fills have a 0 there and read as dense,
    /// so neither they nor the Replays that hold them need a format of their own.
    /// </summary>
    private const int DensityShift = 4;

    /// <summary>Stands there for the density a fill usually has.</summary>
    private const int UsualDensity = 3;

    private static MapSettings ReadMap(PacketReader reader)
    {
        int first = reader.ReadByte();
        MapShape shape = LevelOf<MapShape>(first & ((1 << DensityShift) - 1));
        int down = first >> DensityShift;
        FillDensity? density = down == UsualDensity ? null : LevelOf<FillDensity>((int)FillDensity.Dense - down);
        return new MapSettings(shape, reader.ReadInt32(), reader.ReadInt32())
        {
            FillDensity = density,
            Clusters = ReadClusters(reader),
            StarterClustersPerSide = reader.ReadInt32(),
            ClusterSpread = reader.ReadSingle(),
            PreferHighGround = reader.ReadBool(),
            ElevationLevels = reader.ReadInt32(),
            ElevationCoverage = reader.ReadInt32(),
            ObstacleDensity = reader.ReadInt32(),
            ObstacleBias = reader.ReadInt32()
        };
    }

    private static ValueList<ClusterCount> ReadClusters(PacketReader reader)
    {
        var clusters = new ClusterCount[reader.ReadByte()];
        for (int i = 0; i < clusters.Length; i++)
        {
            clusters[i] = new ClusterCount(reader.ReadDefinitionId(), reader.ReadInt32());
        }

        return [.. clusters];
    }

    private static T ReadLevel<T>(PacketReader reader) where T : struct, Enum => LevelOf<T>(reader.ReadByte());

    private static T LevelOf<T>(int raw) where T : struct, Enum
    {
        if (!MatchSettings.TryReadLevel(raw, out T level))
        {
            throw new InvalidDataException($"Unknown {typeof(T).Name} value {raw}.");
        }

        return level;
    }
}

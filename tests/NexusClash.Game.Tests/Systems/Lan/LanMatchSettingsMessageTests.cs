using System;
using System.Collections.Generic;
using GdUnit4;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.MapGeneration;
using NexusClash.Systems.Lan;
using NexusClash.Tests.Shared;
using static GdUnit4.Assertions;
using NexusClash.Simulation.Net;

namespace NexusClash.Tests.Systems.Lan;

/// <summary>
/// The Host → Guest Match settings message (ADR 0005 raw-packet style) carries every
/// combination of Seats and option levels, plus the Match mode, the Environment, Hidden map, the Map seed, every Map setting and the
/// preset names, unchanged.
/// </summary>
[TestSuite]
public sealed class LanMatchSettingsMessageTests
{
    private static IEnumerable<MatchSettings> AllCombinations()
    {
        MatchSeats[] allSeats = [MatchSeats.HostVsBot, MatchSeats.HostVsGuest, MatchSeats.BotVsBot];
        for (int mode = 0; mode < allSeats.Length; mode++)
        {
            foreach (StartingResourcesLevel starting in Enum.GetValues<StartingResourcesLevel>())
            {
                foreach (DepositYieldLevel yield in Enum.GetValues<DepositYieldLevel>())
                {
                    foreach (MapShape shape in Enum.GetValues<MapShape>())
                    {
                        yield return new MatchSettings(
                            starting,
                            yield,
                            new MapSettings(shape, 64 + (int)yield * 40, 72 + (int)starting * 30)
                            {
                                Clusters = TestMapSettings.Clusters(wood: 6 + (int)shape * 2, ore: 6 + (int)starting * 2, crystal: 2 + (int)yield * 2),
                                StarterClustersPerSide = (int)starting,
                                ClusterSpread = (int)shape * 0.25f,
                                PreferHighGround = ((int)shape + mode) % 2 == 1,
                                ElevationLevels = (int)shape % 4,
                                ElevationCoverage = 10 * (int)yield + 5 * (int)starting,
                                ObstacleDensity = 15 * (int)shape + 5 * (int)yield,
                                ObstacleBias = 100 - 20 * (int)shape - 5 * (int)starting,
                                FillDensity = (int)shape % 4 is int density and < 3 ? (FillDensity)density : null
                            })
                        {
                            Mode = mode == 0 ? MatchSettings.ShortCombat : new DefinitionId("long_combined"),
                            Environment = mode == 0 ? MatchSettings.ForestWorld : new DefinitionId("other_world"),
                            Seats = allSeats[mode],
                            HiddenMap = ((int)shape + (int)yield) % 2 == 0,
                            Economy = new EconomySettings { Events = new MapEventSettings { Peoples = mode == 1 ? PeoplesChoice.None : PeoplesChoice.LiveHere, LeftOutKinds = (int)shape * 3 } },
                            GladeDangers = (GladeDangers)(int)yield,
                            Modifiers = mode == 0 ? [] : [new WorldModifier(WorldModifierKind.BorrowedStorm, new DefinitionId("third_world")), new WorldModifier(WorldModifierKind.ThinGround)],
                            MapPresetName = shape == MapShape.Round ? string.Empty : $"Highlands {(int)shape} – Größe",
                            MatchPresetName = allSeats[mode].HasGuest ? $"Friday night {(int)yield}" : string.Empty,
                            MapSeed = -1_000_003 * ((int)starting + 1) * (mode + 1)
                        };
                    }
                }
            }
        }
    }

    [TestCase]
    public void MatchSettingsMessageRoundTripsEveryCombination()
    {
        int count = 0;
        foreach (MatchSettings settings in AllCombinations())
        {
            using PacketWriter writer = new();
            LanMessages.WriteMatchSettings(writer, settings);
            using PacketReader reader = new(writer.ToArray());
            MatchSettings decoded = LanMessages.ReadMatchSettings(reader);
            AssertThat(decoded).IsEqual(settings);
            AssertThat(reader.HasRemaining).IsFalse();
            count++;
        }

        AssertThat(count).IsEqual(3 * 3 * 3 * 5);
    }

    [TestCase]
    public void MatchSettingsMessageRejectsUnknownLevels()
    {
        using PacketWriter writer = new();
        writer.Write(MatchSettings.ShortCombat);
        writer.Write(MatchSettings.ForestWorld);
        writer.Write((byte)0);
        writer.Write((byte)9);
        writer.Write((byte)1);
        using PacketReader reader = new(writer.ToArray());

        AssertThrown(() => LanMessages.ReadMatchSettings(reader)).IsInstanceOf<System.IO.InvalidDataException>();
    }

    [TestCase]
    public void MatchSettingsMessageRejectsUnknownSeatOccupants()
    {
        using PacketWriter writer = new();
        writer.Write(MatchSettings.ShortCombat);
        writer.Write(MatchSettings.ForestWorld);
        writer.Write((byte)MatchFormat.OneVsOne);
        writer.Write((byte)2);
        writer.Write((byte)SeatOccupant.Host);
        writer.Write((byte)7);
        using PacketReader reader = new(writer.ToArray());

        AssertThrown(() => LanMessages.ReadMatchSettings(reader)).IsInstanceOf<System.IO.InvalidDataException>();
    }
}

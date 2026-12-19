using GdUnit4;
using Godot;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Systems.Lan;
using static GdUnit4.Assertions;

namespace NexusClash.Tests.Systems.Lan;

/// <summary>
/// A Side travels over LAN as one byte that never changes, its Seat number less one, and each
/// Side's HQ has a fixed net ID, its Seat number, the same on every machine.
/// </summary>
[TestSuite]
[RequireGodotRuntime]
public sealed class SideOnTheWireTests
{
    [TestCase]
    public void EachSideIsAStableByteAndItsHqAFixedNetId()
    {
        SideId[] seats = [SideId.Cyan, SideId.Orange, SideId.Lime, SideId.Magenta];
        for (int i = 0; i < seats.Length; i++)
        {
            AssertThat((byte)seats[i]).IsEqual((byte)i);
            AssertThat(MatchController.HqNetId(seats[i])).IsEqual(i + 1);
        }
    }

    [TestCase]
    public void EverySideRoundTripsInAShotEventAndAMatchResult()
    {
        foreach (SideId side in new[] { SideId.Cyan, SideId.Orange, SideId.Lime, SideId.Magenta })
        {
            using LanPacketWriter writer = new();
            LanMessages.WriteCombatShotEvent(writer, Vector3.Zero, Vector3.One, side);
            LanMessages.WriteMatchResult(writer, side, MatchEndReason.HqDestroyed);
            using LanPacketReader reader = new(writer.ToArray());
            LanMessages.ReadCombatShotEvent(reader, out _, out _, out SideId shooter, out _);
            LanMessages.ReadMatchResult(reader, out SideId? winner, out _);

            AssertThat(shooter).IsEqual(side);
            AssertThat(winner).IsEqual(side);
        }
    }

    [TestCase]
    public void ADrawRoundTripsAsAMatchResultWithNoWinner()
    {
        using LanPacketWriter writer = new();
        LanMessages.WriteMatchResult(writer, null, MatchEndReason.HqDestroyed);
        using LanPacketReader reader = new(writer.ToArray());
        LanMessages.ReadMatchResult(reader, out SideId? winner, out MatchEndReason reason);

        AssertThat(winner).IsNull();
        AssertThat(reason).IsEqual(MatchEndReason.HqDestroyed);
    }

    [TestCase]
    public void MatchSettingsWithEveryFormatRoundTrip()
    {
        foreach (MatchFormat format in new[] { MatchFormat.OneVsOne, MatchFormat.TwoVsTwo, MatchFormat.FreeForAllThree, MatchFormat.FreeForAllFour })
        {
            MatchSettings settings = MatchSettings.Default with { Format = format, Seats = MatchSeats.DefaultFor(format) };
            using LanPacketWriter writer = new();
            LanMessages.WriteMatchSettings(writer, settings);
            using LanPacketReader reader = new(writer.ToArray());

            AssertThat(LanMessages.ReadMatchSettings(reader)).IsEqual(settings);
        }
    }
}

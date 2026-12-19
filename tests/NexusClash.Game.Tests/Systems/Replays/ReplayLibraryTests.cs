using System;
using System.Collections.Generic;
using System.IO;
using GdUnit4;
using Godot;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Systems.Lan;
using NexusClash.Systems.Replays;
using static GdUnit4.Assertions;
using NexusClash.Simulation.Orders;
using NexusClash.World;
using NexusClash.Simulation.Victory;
using NexusClash.Simulation.Replays;

namespace NexusClash.Tests.Systems.Replays;

/// <summary>
/// Saved Replays: a file holds everything a Replay recorded, a list reads each one's header (date,
/// Format, Seats, Map seed, length and winner) newest first, and a Replay can be marked Kept or deleted.
/// </summary>
[TestSuite]
[RequireGodotRuntime]
public sealed class ReplayLibraryTests
{
    private const string Folder = "user://test_replays_library/";

    private static ReplayLibrary Library => new(Folder);

    [BeforeTest]
    public void SetUp()
    {
        foreach (ReplayEntry entry in Library.List())
        {
            ReplayLibrary.Delete(entry.Path);
        }
    }

    [TestCase]
    public void ASavedReplayLoadsBackWithEverythingItRecorded()
    {
        Replay replay = Sample(new DateTime(2026, 12, 1, 18, 30, 0, DateTimeKind.Utc));

        Replay loaded = ReplayLibrary.Load(Library.Save(replay));

        byte[] none = [];
        AssertThat(loaded.Header with { Settings = none }).IsEqual(replay.Header with { Settings = none });
        AssertThat(loaded.Header.MatchSettings()).IsEqual(replay.Header.MatchSettings());
        AssertThat(loaded.Header.SidesKnowingEnemyHqs()).ContainsExactly(SideId.Lime, SideId.Magenta);
        AssertThat(loaded.HashIntervalTicks).IsEqual(30);
        AssertThat(loaded.Hashes).ContainsExactly(new StateHashEntry(30, 0xDEADBEEFCAFEUL), new StateHashEntry(60, 7UL));
        AssertThat(loaded.Orders.Count).IsEqual(2);
        AppliedOrder move = loaded.Orders[0];
        AssertThat(move.Tick).IsEqual(12L);
        AssertThat(move.Phase).IsEqual(MatchOrderPhase.Bots);
        AssertThat(move.Order.Kind).IsEqual(MatchOrderKind.Move);
        AssertThat(move.Order.Side).IsEqual(SideId.Lime);
        AssertThat(move.Order.Robots).ContainsExactly(new NexusClash.Simulation.Matches.EntityId(5), new NexusClash.Simulation.Matches.EntityId(9));
        AssertThat(move.Order.Point.ToGodot()).IsEqual(new Vector3(1.25f, 0.5f, -3f));
        AssertThat(move.Order.Spacing).IsEqual(-1f);
        AssertThat(move.Order.StoppingDistance).IsEqual(1.5f);
        AssertThat(loaded.Orders[1].Tick).IsEqual(40L);
        AssertThat(loaded.Orders[1].Order.Kind).IsEqual(MatchOrderKind.Surrender);
        AssertThat(loaded.Orders[1].Order.Side).IsEqual(SideId.Orange);
    }

    [TestCase]
    public void TheListShowsEachReplaysHeaderNewestFirstAndSkipsOtherFiles()
    {
        Library.Save(Sample(new DateTime(2026, 12, 1, 9, 0, 0, DateTimeKind.Utc)));
        Library.Save(Sample(new DateTime(2026, 12, 3, 9, 0, 0, DateTimeKind.Utc)));
        File.WriteAllBytes(Path.Combine(ProjectSettings.GlobalizePath(Folder), "broken" + ReplayLibrary.FileExtension), [1, 2, 3]);

        IReadOnlyList<ReplayEntry> entries = Library.List();

        AssertThat(entries.Count).IsEqual(2);
        ReplayHeader newest = entries[0].Header;
        AssertThat(newest.RecordedAtUtc().Day).IsEqual(3);
        AssertThat(newest.MatchSettings().Format).IsEqual(MatchFormat.TwoVsTwo);
        AssertThat(newest.MatchSettings().Seats).IsEqual(MatchSeats.Of(SeatOccupant.Host, SeatOccupant.Guest, SeatOccupant.Bot, SeatOccupant.Bot));
        AssertThat(newest.MatchSettings().MapSeed).IsEqual(77);
        AssertThat(newest.LengthTicks).IsEqual(1800);
        AssertThat(newest.Winner).IsEqual(SideId.Lime);
        AssertThat(entries[1].Header.RecordedAtUtc().Day).IsEqual(1);
        File.Delete(Path.Combine(ProjectSettings.GlobalizePath(Folder), "broken" + ReplayLibrary.FileExtension));
    }

    [TestCase]
    public void AReplayCanBeKeptAndDeleted()
    {
        string path = Library.Save(Sample(DateTime.UtcNow));
        AssertThat(Library.List()[0].Header.Kept).IsFalse();

        ReplayLibrary.SetKept(path, true);
        AssertThat(Library.List()[0].Header.Kept).IsTrue();
        AssertThat(ReplayLibrary.Load(path).Orders.Count).IsEqual(2);

        AssertThat(ReplayLibrary.Delete(path)).IsTrue();
        AssertThat(Library.List().Count).IsEqual(0);
        AssertThat(ReplayLibrary.Delete(path)).IsFalse();
    }

    [TestCase]
    public void SavingRemovesOldUnkeptReplaysBeyondTheNewestThirty()
    {
        DateTime start = new(2026, 11, 1, 12, 0, 0, DateTimeKind.Utc);
        for (int i = 0; i < 33; i++)
        {
            Library.Save(Sample(start.AddMinutes(i)));
        }

        IReadOnlyList<ReplayEntry> entries = Library.List();

        AssertThat(entries.Count).IsEqual(30);
        AssertThat(entries[0].Header.RecordedAtUtc()).IsEqual(start.AddMinutes(32));
        AssertThat(entries[29].Header.RecordedAtUtc()).IsEqual(start.AddMinutes(3));
    }

    [TestCase]
    public void KeptReplaysAreNeverRemovedAutomatically()
    {
        DateTime start = new(2026, 11, 1, 12, 0, 0, DateTimeKind.Utc);
        ReplayLibrary.SetKept(Library.Save(Sample(start)), true);
        ReplayLibrary.SetKept(Library.Save(Sample(start.AddMinutes(1))), true);
        for (int i = 2; i < 40; i++)
        {
            Library.Save(Sample(start.AddMinutes(i)));
        }

        IReadOnlyList<ReplayEntry> entries = Library.List();

        AssertThat(entries.Count).IsEqual(32);
        AssertThat(entries[0].Header.RecordedAtUtc()).IsEqual(start.AddMinutes(39));
        AssertThat(entries[29].Header.RecordedAtUtc()).IsEqual(start.AddMinutes(10));
        AssertThat(entries[30].Header.Kept).IsTrue();
        AssertThat(entries[31].Header.Kept).IsTrue();
        AssertThat(entries[31].Header.RecordedAtUtc()).IsEqual(start);
    }

    [TestCase]
    public void BytesThatArentAReplayAreRejected()
    {
        byte[] bytes = ReplayCodec.Encode(Sample(DateTime.UtcNow));

        AssertThrown(() => ReplayCodec.Decode(bytes[..^3])).IsInstanceOf<InvalidDataException>();
        AssertThrown(() => ReplayCodec.Decode([9, 9, 9, 9, 1, 0, 0, 0])).IsInstanceOf<InvalidDataException>();
    }

    private static Replay Sample(DateTime recordedAt)
    {
        MatchSettings settings = MatchSettings.Default with
        {
            Format = MatchFormat.TwoVsTwo,
            Seats = MatchSeats.Of(SeatOccupant.Host, SeatOccupant.Guest, SeatOccupant.Bot, SeatOccupant.Bot),
            MapSeed = 77,
        };
        ReplayHeader header = GameReplays.NewHeader(
            settings, [SideId.Lime, SideId.Magenta], recordedAt, 1800, true, SideId.Lime, MatchEndReason.HqDestroyed);
        List<AppliedOrder> orders =
        [
            new(12, MatchOrderPhase.Bots, new MatchOrder(MatchOrderKind.Move, SideId.Lime, [new NexusClash.Simulation.Matches.EntityId(5), new NexusClash.Simulation.Matches.EntityId(9)], default, new System.Numerics.Vector3(1.25f, 0.5f, -3f), -1f, 1.5f)),
            new(40, MatchOrderPhase.BetweenTicks, MatchOrder.Surrender(SideId.Orange)),
        ];
        return new Replay(header, orders, 30, [new StateHashEntry(30, 0xDEADBEEFCAFEUL), new StateHashEntry(60, 7UL)]);
    }
}

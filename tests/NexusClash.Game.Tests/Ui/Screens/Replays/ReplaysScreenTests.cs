using System;
using System.Collections.Generic;
using System.Linq;
using GdUnit4;
using Godot;
using NexusClash.App;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Net;
using NexusClash.Systems.Lan;
using NexusClash.Systems.Replays;
using NexusClash.Tests.Shared;
using NexusClash.Ui.Screens.Replays;
using NexusClash.Ui.Screens.Title;
using static GdUnit4.Assertions;
using NexusClash.Simulation.Victory;
using NexusClash.Simulation.Replays;

namespace NexusClash.Tests.Ui.Screens.Replays;

/// <summary>
/// The Replays screen off the title menu: it lists saved Replays newest first with date, Format,
/// Seats, Map seed, length and winner, greys out Replays from other Game versions, and lets the
/// player mark a Replay Kept, delete it or watch it.
/// </summary>
[TestSuite]
[RequireGodotRuntime]
public sealed class ReplaysScreenTests
{
    private const string Folder = "user://test_replays_screen/";

    private Node3D? _host;
    private IDisposable? _isolated;

    private static ReplayLibrary Library => new(Folder);

    [BeforeTest]
    public void SetUp()
    {
        foreach (ReplayEntry entry in Library.List())
        {
            ReplayLibrary.Delete(entry.Path);
        }

        _isolated = UiTestHelper.UseIsolatedSettings("user://test_settings_replays_screen.cfg");
    }

    [AfterTest]
    public void TearDown()
    {
        if (_host != null)
        {
            UiTestHelper.CleanupUiSingletonsAndHost(_host);
        }

        _host = null;
        _isolated?.Dispose();
        _isolated = null;
    }

    private TitleScreenController OpenReplays()
    {
        TitleSceneRoot scene = UiTestHelper.CreateTitleScene(out Node3D created);
        _host = created;
        TitleScreenController title = scene.TitleController;
        title.Replays.Library = Library;
        title.ReplaysButton.InvokeClick();
        return title;
    }

    [TestCase]
    public void TheTitleMenuOpensTheReplaysListedNewestFirstWithTheirSettingsLengthAndWinner()
    {
        Library.Save(Sample(new DateTime(2026, 12, 1, 12, 0, 0, DateTimeKind.Utc), MatchFormat.OneVsOne, MatchSeats.HostVsBot, 5, 1800, SideId.Orange));
        Library.Save(Sample(new DateTime(2026, 12, 3, 12, 0, 0, DateTimeKind.Utc), MatchFormat.TwoVsTwo,
            MatchSeats.Of(SeatOccupant.Host, SeatOccupant.Guest, SeatOccupant.Bot, SeatOccupant.Bot), 77, 30 * 754, SideId.Lime));

        TitleScreenController title = OpenReplays();

        AssertThat(title.IsReplaysOpen).IsTrue();
        AssertThat(title.Card.Visible).IsFalse();
        AssertThat(title.GetTitleActionButtons().All(b => !b.Interactable)).IsTrue();
        IReadOnlyList<ReplayRow> rows = title.Replays.Rows;
        AssertThat(rows.Count).IsEqual(2);
        AssertThat(rows[0].DateText.Text).Contains("2026-12-03");
        AssertThat(rows[0].DetailText.Text).IsEqual("Short Combat  ·  Forest World  ·  2v2  ·  Host + Guest vs Bot + Bot  ·  Seed 77  ·  12:34");
        AssertThat(rows[0].WinnerText.Text).IsEqual("Lime + Magenta win");
        AssertThat(rows[1].DateText.Text).Contains("2026-12-01");
        AssertThat(rows[1].DetailText.Text).IsEqual("Short Combat  ·  Forest World  ·  1v1  ·  Host vs Bot  ·  Seed 5  ·  1:00");
        AssertThat(rows[1].WinnerText.Text).IsEqual("Orange wins");
        AssertThat(rows.All(r => !r.IsGreyedOut && r.WatchButton.Interactable)).IsTrue();

        title.Replays.CloseButton.InvokeClick();
        AssertThat(title.IsReplaysOpen).IsFalse();
        AssertThat(title.Card.Visible).IsTrue();
        AssertThat(title.ReplaysButton.HasFocus()).IsTrue();
    }

    [TestCase]
    public void AReplayFromAnotherGameVersionIsGreyedOutAndCannotBeWatched()
    {
        Replay old = Sample(new DateTime(2026, 12, 2, 12, 0, 0, DateTimeKind.Utc), MatchFormat.OneVsOne, MatchSeats.BotVsBot, 3, 900, null);
        Library.Save(old.WithHeader(old.Header with { GameVersion = "1.9.0", SimulationVersion = 1 }));

        TitleScreenController title = OpenReplays();

        ReplayRow row = title.Replays.Rows.Single();
        AssertThat(row.IsGreyedOut).IsTrue();
        AssertThat(row.WatchButton.Interactable).IsFalse();
        AssertThat(row.VersionNote.Visible).IsTrue();
        AssertThat(row.VersionNote.Text).Contains("v1.9.0");
        AssertThat(row.WinnerText.Text).IsEqual("Draw");
    }

    [TestCase]
    public void AReplayCanBeMarkedKeptAndDeleted()
    {
        Library.Save(Sample(new DateTime(2026, 12, 1, 12, 0, 0, DateTimeKind.Utc), MatchFormat.OneVsOne, MatchSeats.HostVsBot, 5, 1800, SideId.Cyan));
        Library.Save(Sample(new DateTime(2026, 12, 2, 12, 0, 0, DateTimeKind.Utc), MatchFormat.OneVsOne, MatchSeats.HostVsBot, 6, 1800, SideId.Cyan));
        TitleScreenController title = OpenReplays();

        ReplayRow newest = title.Replays.Rows[0];
        AssertThat(newest.KeptToggle.IsOn).IsFalse();
        newest.KeptToggle.Toggle.InvokeClick();
        AssertThat(Library.List()[0].Header.Kept).IsTrue();
        AssertThat(title.Replays.Rows[0].KeptToggle.IsOn).IsTrue();

        title.Replays.Rows[1].DeleteButton.InvokeClick();
        AssertThat(Library.List().Count).IsEqual(1);
        AssertThat(Library.List()[0].Header.MatchSettings().MapSeed).IsEqual(6);
        AssertThat(title.Replays.Rows.Count).IsEqual(1);

        title.Replays.Rows[0].DeleteButton.InvokeClick();
        AssertThat(title.Replays.Rows.Count).IsEqual(0);
        AssertThat(title.Replays.EmptyText.Visible).IsTrue();
    }

    [TestCase]
    public void WatchPlaysTheReplay()
    {
        Library.Save(Sample(new DateTime(2026, 12, 1, 12, 0, 0, DateTimeKind.Utc), MatchFormat.OneVsOne, MatchSeats.HostVsBot, 5, 1800, SideId.Cyan));
        List<string> loads = new();
        TitleScreenController title = OpenReplays();
        SceneRoutes.SceneChanger = loads.Add;

        title.Replays.Rows[0].WatchButton.InvokeClick();

        AssertThat(loads).ContainsExactly(SceneRoutes.MatchSceneName);
        AssertThat(SceneRoutes.CurrentReplay).IsNotNull();
        AssertThat(SceneRoutes.CurrentReplay!.Header.MatchSettings().MapSeed).IsEqual(5);
    }

    [TestCase(56, false, false, false, false, false, false, false, false)]
    [TestCase(58, true, false, false, false, false, false, false, false)]
    [TestCase(92, true, true, false, false, false, false, false, false)]
    [TestCase(93, true, true, true, false, false, false, false, false)]
    [TestCase(105, true, true, true, true, false, false, false, false)]
    [TestCase(131, true, true, true, true, true, false, false, false)]
    [TestCase(132, true, true, true, true, true, true, false, false)]
    [TestCase(150, true, true, true, true, true, true, true, false)]
    [TestCase(158, true, true, true, true, true, true, true, true)]
    public void AReplayFromBeforeMatchModesEnvironmentsBotCharactersEconomySettingsMapEventsGladesPeoplesOrKindsIsStillListed(int version, bool hasMode, bool hasEnvironment, bool hasCharacters, bool hasEconomy, bool hasCardSwitches, bool hasEvents, bool hasGlades, bool hasPeoples)
    {
        Replay old = Sample(new DateTime(2026, 12, 2, 12, 0, 0, DateTimeKind.Utc), MatchFormat.TwoVsTwo, MatchSeats.DefaultFor(MatchFormat.TwoVsTwo), 3, 900, SideId.Lime);
        byte[] now = old.Header.Settings;
        using PacketWriter start = new();
        start.Write(MatchSettings.ShortCombat);
        int modeEnd = start.ToArray().Length;
        start.Write(MatchSettings.ForestWorld);
        int environmentEnd = start.ToArray().Length;
        // The Format, the count of Seats, four Seats and the count of Factions, none of them named, come before the count of characters.
        int factionsEnd = environmentEnd + 7;
        // Without anything set, what the Host changed about the economy is ten bytes, three for Schemes, Patents and shocks and the last three for Map events, how many Glades there are is one, whether peoples live there another, and the kinds of events and of Glades two more, before the count of Sides that know the enemy HQs.
        int economyStart = now.Length - 18;
        byte[] settings = [.. hasMode ? now[..modeEnd] : [], .. hasEnvironment ? now[modeEnd..environmentEnd] : [], .. now[environmentEnd..factionsEnd], .. now[(hasCharacters ? factionsEnd : factionsEnd + 1)..economyStart], .. hasEconomy ? now[economyStart..(economyStart + 4)] : [], .. hasCardSwitches ? now[(economyStart + 4)..(economyStart + 7)] : [], .. hasEvents ? now[(economyStart + 7)..(economyStart + 10)] : [], .. hasGlades ? now[(economyStart + 10)..(economyStart + 11)] : [], .. hasPeoples ? now[(economyStart + 11)..(economyStart + 12)] : [], .. now[(economyStart + 14)..]];
        Library.Save(old.WithHeader(old.Header with { SimulationVersion = version, Mode = hasMode ? old.Header.Mode : null, Environment = hasEnvironment ? old.Header.Environment : null, Settings = settings }));

        ReplayRow row = OpenReplays().Replays.Rows.Single();

        AssertThat(row.DetailText.Text).StartsWith("Short Combat  ·  Forest World  ·  2v2").Contains("Seed 3");
        AssertThat(row.WinnerText.Text).IsEqual("Lime + Magenta win");
    }

    private static Replay Sample(DateTime recordedAt, MatchFormat format, MatchSeats seats, int seed, long ticks, SideId? winner)
    {
        MatchSettings settings = MatchSettings.Default with { Format = format, Seats = seats, MapSeed = seed };
        ReplayHeader header = GameReplays.NewHeader(settings, [], recordedAt, ticks, true, winner,
            winner == null ? MatchEndReason.None : MatchEndReason.HqDestroyed);
        return new Replay(header, [], 30, []);
    }
}

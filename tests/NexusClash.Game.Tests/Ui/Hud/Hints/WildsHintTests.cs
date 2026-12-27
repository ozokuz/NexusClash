using System;
using System.Collections.Generic;
using System.Linq;
using GdUnit4;
using Godot;
using NexusClash.App;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Views;
using NexusClash.Tests.Shared;
using NexusClash.Tools;
using NexusClash.Ui.Hud.Hints;
using NexusClash.World;
using static GdUnit4.Assertions;

namespace NexusClash.Tests.Ui.Hud.Hints;

/// <summary>What a player is told and hears at their first Glades, Map events and neutral peoples, and that neither comes before they could know of it.</summary>
[TestSuite]
[RequireGodotRuntime]
public sealed class WildsHintTests
{
    private readonly List<AudioCue> _heard = [];
    private IDisposable? _settings;
    private Node3D? _host;
    private NavSceneRoot _nav = null!;
    private MatchController _match = null!;

    private FirstMatchHints Hints => _nav.Hud!.Hints;

    [BeforeTest]
    public void SetUp() => _settings = UiTestHelper.UseIsolatedSettings("user://wilds_hint_test.cfg");

    [AfterTest]
    public void TearDown()
    {
        if (NexusClashAudio.From(_match) is NexusClashAudio audio)
        {
            audio.CuePlayed -= _heard.Add;
        }

        UiTestHelper.CleanupUiSingletonsAndHost(_host!);
        TestSceneRoutes.Reset();
        _settings?.Dispose();
    }

    [TestCase]
    public void AGladeIsExplainedOnceItsStonesAreSeenAndAForbiddenOneTellsNothingOfItsInside()
    {
        Begin(new DefinitionId("long_combined"));
        AssertThat(Hints.IsVisible).IsFalse();

        GladeView glade = GladeStaging.AddNearCyan(_match, new DefinitionId("warm_stove"), new DefinitionId("thicket"));
        EntityId[] workers = GladeStaging.SpawnAtEdge(_match, SideId.Cyan, glade, 3);
        AssertThat(WaitFor(5)).IsEqual("The first white stones");
        GladeStaging.OpenUp(_match, SideId.Cyan, glade, workers);
        _match.Submit(TestUnits.Move(SideId.Cyan, [workers[0]], glade.Position.ToGodot()));
        AssertThat(WaitFor(30)).IsEqual("The first Glade you can walk into");
        AssertThat(_heard).Contains(AudioCue.GladeOpens).NotContains(AudioCue.ForbiddenOpens);

        // Far away, where the player has never been.
        DefinitionId inside = new("old_shoulder");
        Vector3 rival = _match.GetHq(SideId.Orange)!.GlobalPosition;
        EntityId theirs = _match.Simulation!.AddGlade((rival + ((-rival with { Y = 0f }).Normalized() * 20f)).Round().ToNumerics(), inside, new DefinitionId("thicket"));
        _match.RunTicks(1);
        GladeView far = _match.LastView!.Glades!.Find(theirs)!;
        AssertThat(far.Danger).IsNull();
        _match.Submit(SideId.Orange, MatchOrder.OpenGlade(SideId.Orange, GladeStaging.SpawnAtEdge(_match, SideId.Orange, far, 3), theirs, GladeStaging.EdgeOf(_match, SideId.Orange, far).ToNumerics()));
        AssertThat(WaitFor(240, out string text)).IsEqual("The first Forbidden Glade is open");
        AssertThat(text).NotContains(_match.Config.FindGlade(inside)!.DisplayName);
        AssertThat(_heard).Contains(AudioCue.ForbiddenOpens);
    }

    [TestCase]
    public void ARumourAndACallAreExplainedAndSoundApart()
    {
        // A Glade that is called sounds the same horn.
        Begin(new DefinitionId("short_economy"), GladeAmount.Off);
        foreach (string known in new[] { FirstMatchHints.Forecast, FirstMatchHints.Auction })
        {
            GameSettings.From(_match)!.SetHintSeen(known);
        }

        AssertThat(WaitFor(400)).IsEqual("The first Rumour");
        AssertThat(_heard).Contains(AudioCue.Rumour).NotContains(AudioCue.EventCall);
        AssertThat(WaitFor(120)).IsEqual("The first Map event");
        AssertThat(_heard).Contains(AudioCue.EventCall);
    }

    [TestCase]
    public void APeopleIsExplainedWhenSomebodyOfThePlayerMeetsIt()
    {
        PeoplesStaging.ChooseMatch(string.Empty);
        Create();
        AssertThat(WaitFor(3)).IsEmpty();
        MapEventsView events = _match.LastView!.Events!;
        MatchStaging.SpawnUnit(_match, SideId.Cyan, UnitIds.Worker, events.Grounds[_match.LastView.Peoples[0].Ground].Position.ToGodot() + new Vector3(8f, 0f, 0f));
        AssertThat(WaitFor(5, "The first neighbours", out string text)).IsEqual("The first neighbours");
        AssertThat(text).NotContains("{");
    }

    private void Begin(DefinitionId mode, GladeAmount glades = GladeAmount.Normal)
    {
        SceneRoutes.UseMatchSettings(PresetLibrary.BuiltIn.ApplyMode(MatchSettings.Default with { MapSeed = 4242, Seats = MatchSeats.HostVsBot }, mode) with { Glades = glades });

        // A burning warehouse has no Rumour: with this seed another event comes first.
        SceneRoutes.EventSeed = 5;
        Create();
    }

    private void Create()
    {
        _nav = UiTestHelper.CreateMatchScene(out Node3D created);
        _host = created;
        _match = _nav.MatchController;
        _match.SetBotEnabled(false);
        _heard.Clear();
        NexusClashAudio audio = NexusClashAudio.From(_match)!;
        audio.ResetPlayCounts();
        audio.CuePlayed += _heard.Add;
        _match.RunTicks(1);
    }

    private string WaitFor(int seconds) => WaitFor(seconds, out _);

    private string WaitFor(int seconds, out string text) => WaitFor(seconds, null, out text);

    /// <summary>The title of the next hint, or of the next called <paramref name="title"/>, closed again; empty when none comes in so many seconds.</summary>
    private string WaitFor(int seconds, string? title, out string text)
    {
        for (int half = 0; half <= seconds * 2; half++)
        {
            _nav.Hud!.EventCard.Refresh();
            if (Hints.IsVisible)
            {
                (string told, text) = (Hints.Title, Hints.Text);
                Hints.CloseButton.InvokeClick();
                if (title == null || told == title)
                {
                    return told;
                }
            }

            _match.RunTicks(TickRate.TicksPerSecond / 2);
        }

        text = string.Empty;
        return string.Empty;
    }
}

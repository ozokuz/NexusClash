using System;
using System.Linq;
using GdUnit4;
using Godot;
using NexusClash.App;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Net;
using NexusClash.Simulation.Replays;
using NexusClash.Simulation.Victory;
using NexusClash.Systems.Lan;
using NexusClash.Systems.Replays;
using NexusClash.Tests.Shared;
using NexusClash.Ui.Screens.Replays;
using static GdUnit4.Assertions;

namespace NexusClash.Tests.Match;

/// <summary>The character of each Bot as part of the Match settings: picked or drawn, the same for Host, Guests and Replays, and shown to the players.</summary>
[TestSuite]
[RequireGodotRuntime]
public sealed class MatchSettingsCharacterTests
{
    private static readonly DefinitionId _shark = new("shark");

    private Node3D? _host;

    [AfterTest]
    public void TearDown()
    {
        if (_host != null)
        {
            UiTestHelper.CleanupUiSingletonsAndHost(_host);
        }

        _host = null;
        TestSceneRoutes.Reset();
    }

    private static MatchSettings FourSeats(int seed) =>
        PresetLibrary.BuiltIn.ApplyMode(
            MatchSettings.Default with { Format = MatchFormat.FreeForAllFour, Seats = MatchSeats.DefaultFor(MatchFormat.FreeForAllFour), MapSeed = seed },
            new DefinitionId("short_economy"))
        .WithCharacter(SideId.Lime, _shark);

    [TestCase]
    public void GuestsDrawTheSameCharactersAsTheHostAndPlayersGetNone()
    {
        MatchSettings sent = FourSeats(seed: 5);
        using PacketWriter writer = new();
        LanMessages.WriteMatchSettings(writer, sent);
        using PacketReader reader = new(writer.ToArray());
        MatchSettings received = LanMessages.ReadMatchSettings(reader);

        MatchSettings drawn = sent.WithCharactersDrawn();

        AssertThat(received).IsEqual(sent);
        AssertThat(received.WithCharactersDrawn()).IsEqual(drawn);
        AssertThat(drawn.CharacterOf(SideId.Cyan)).IsNull();
        AssertThat(drawn.CharacterOf(SideId.Lime)).IsEqual(_shark);
        AssertThat(drawn.Characters.Skip(1).Distinct().Count()).IsEqual(3);
        AssertThat(Enumerable.Range(0, 20).Select(seed => FourSeats(seed).WithCharactersDrawn().CharacterOf(SideId.Orange)).Distinct().Count()).IsGreater(1);
    }

    [TestCase]
    public void AMatchSeatsTheBotAsItsCharacterAndNamesItInTheRivalsPanelAndTheReplay()
    {
        MatchSettings settings = PresetLibrary.BuiltIn.ApplyMode(MatchSettings.Default with { MapSeed = 7 }, new DefinitionId("short_economy")).WithCharacter(SideId.Orange, _shark);
        SceneRoutes.UseMatchSettings(settings);
        NavSceneRoot nav = UiTestHelper.CreateMatchScene(out Node3D created);
        _host = created;

        AssertThat(nav.MatchController.BotFor(SideId.Orange)!.Character).IsEqual(_shark);
        AssertThat(nav.Hud!.Rivals.Rows[1].NameText).IsEqual("Orange, Shark");
        ReplayHeader header = GameReplays.NewHeader(settings, [], DateTime.UtcNow, 30, true, SideId.Orange, MatchEndReason.None);
        AssertThat(ReplayDescriptions.Seats(header.MatchSettings())).IsEqual("Host vs Shark");
    }
}

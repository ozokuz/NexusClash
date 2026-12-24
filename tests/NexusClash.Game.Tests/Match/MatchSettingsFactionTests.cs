using System;
using System.IO;
using GdUnit4;
using Godot;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Net;
using NexusClash.Systems.Lan;
using NexusClash.Tests.Shared;
using static GdUnit4.Assertions;

namespace NexusClash.Tests.Match;

/// <summary>
/// The Faction each Seat plays as part of the Match settings: applied to the match, saved for the
/// next Match setup and sent to Guests.
/// </summary>
[TestSuite]
[RequireGodotRuntime]
public sealed class MatchSettingsFactionTests
{
    private const string Section = "match";
    private static readonly DefinitionId _unknown = new("gone");

    private IDisposable? _secondFaction;

    [BeforeTest]
    public void SetUp() => _secondFaction = SecondFaction.Install();

    [AfterTest]
    public void TearDown() => _secondFaction?.Dispose();

    private static MatchSettings With(MatchFormat format, params DefinitionId[] factions) =>
        MatchSettings.Default with { Format = format, Seats = MatchSeats.DefaultFor(format), Factions = [.. factions] };

    private static MatchSettings SaveAndRead(MatchSettings settings)
    {
        using ConfigFile file = new();
        settings.WriteTo(file, Section);
        return MatchSettings.ReadFrom(file, Section);
    }

    [TestCase]
    public void SeatsLeftAlonePlayTheDefaultFaction()
    {
        MatchConfig config = MatchConfig.LoadDefault();

        With(MatchFormat.FreeForAllThree).WithFaction(SideId.Orange, SecondFaction.Homesteaders, SecondFaction.Clankers)
            .ApplyTo(config, MatchConfig.LoadDefaultRules());

        AssertThat(string.Join(" ", config.SideFactions)).IsEqual("clankers test_homesteaders clankers");
    }

    [TestCase]
    public void TheFactionsComeBackFromTheSettingsFile()
    {
        MatchSettings saved = With(MatchFormat.OneVsOne, SecondFaction.Homesteaders, SecondFaction.Clankers);

        AssertThat(SaveAndRead(saved).Factions).IsEqual(saved.Factions);
    }

    [TestCase]
    public void AnUnknownSavedFactionBecomesTheDefaultOneAndTheOthersStay()
    {
        MatchSettings read = SaveAndRead(With(MatchFormat.OneVsOne, _unknown, SecondFaction.Homesteaders));

        AssertThat(string.Join(" ", read.Factions)).IsEqual("clankers test_homesteaders");
    }

    [TestCase]
    public void TheMessageToGuestsCarriesTheFactions()
    {
        MatchSettings sent = With(MatchFormat.TwoVsTwo, SecondFaction.Clankers, SecondFaction.Homesteaders, SecondFaction.Homesteaders);
        using PacketWriter writer = new();
        LanMessages.WriteMatchSettings(writer, sent);
        using PacketReader reader = new(writer.ToArray());

        AssertThat(LanMessages.ReadMatchSettings(reader)).IsEqual(sent);
        AssertThat(reader.HasRemaining).IsFalse();
    }

    [TestCase]
    public void AMessageWithMoreFactionsThanSeatsIsRefused()
    {
        using PacketWriter writer = new();
        LanMessages.WriteMatchSettings(writer, With(MatchFormat.OneVsOne, SecondFaction.Clankers, SecondFaction.Clankers, SecondFaction.Clankers));
        using PacketReader reader = new(writer.ToArray());

        AssertThrown(() => LanMessages.ReadMatchSettings(reader)).IsInstanceOf<InvalidDataException>();
    }
}

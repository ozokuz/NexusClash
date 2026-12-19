using GdUnit4;
using Godot;
using NexusClash.Match;
using NexusClash.Simulation;
using static GdUnit4.Assertions;

namespace NexusClash.Tests.Match;

/// <summary>
/// Seam tests for the Format and Seats of the Match settings: one Seat per Side, each held by the
/// Host, a Guest or a Bot; a match runs over LAN exactly when a Guest holds a Seat; and saved
/// settings, including those saved with the retired Mode, read back.
/// </summary>
[TestSuite]
[RequireGodotRuntime]
public sealed class MatchSeatsTests
{
    [TestCase]
    public void DefaultsAreOneVsOneWithTheHostAgainstABot()
    {
        MatchSettings defaults = MatchSettings.Default;

        AssertThat(defaults.Format).IsEqual(MatchFormat.OneVsOne);
        AssertThat(defaults.Seats.Count).IsEqual(2);
        AssertThat(defaults.Seats[SideId.Cyan]).IsEqual(SeatOccupant.Host);
        AssertThat(defaults.Seats[SideId.Orange]).IsEqual(SeatOccupant.Bot);
        AssertThat(defaults.Seats.HasGuest).IsFalse();
    }

    [TestCase]
    public void SeatsHaveAGuestOnlyWhenAGuestHoldsOne()
    {
        AssertThat(MatchSeats.HostVsGuest.HasGuest).IsTrue();
        AssertThat(MatchSeats.HostVsBot.HasGuest).IsFalse();
        AssertThat(MatchSeats.BotVsBot.HasGuest).IsFalse();
    }

    [TestCase]
    public void TheHostSpectatesWhenEverySeatIsABot()
    {
        AssertThat(MatchSeats.BotVsBot.HostSide).IsNull();
        AssertThat(MatchSeats.HostVsBot.HostSide).IsEqual(SideId.Cyan);
        AssertThat(MatchSeats.HostVsGuest.HostSide).IsEqual(SideId.Cyan);
    }

    [TestCase]
    public void SeatsCompareByTheirOccupants()
    {
        MatchSeats seats = MatchSeats.HostVsBot.With(SideId.Cyan, SeatOccupant.Bot);

        AssertThat(seats).IsEqual(MatchSeats.BotVsBot);
        AssertThat(seats.GetHashCode()).IsEqual(MatchSeats.BotVsBot.GetHashCode());
        AssertThat(MatchSeats.HostVsBot).IsNotEqual(MatchSeats.HostVsGuest);
        AssertThat(MatchSettings.Default with { Seats = seats })
            .IsEqual(MatchSettings.Default with { Seats = MatchSeats.BotVsBot });
    }

    [TestCase]
    public void SeatsNeedAtMostOneHostAndAtMostThreeGuests()
    {
        AssertThat(MatchSeats.HostVsBot.Problem).IsEmpty();
        AssertThat(MatchSeats.HostVsGuest.Problem).IsEmpty();
        AssertThat(MatchSeats.BotVsBot.Problem).IsEmpty();
        AssertThat(MatchSeats.HostVsBot.With(SideId.Orange, SeatOccupant.Host).Problem).IsNotEmpty();
        AssertThat(MatchSeats.HostVsGuest.With(SideId.Cyan, SeatOccupant.Guest).Problem).IsEmpty();
        AssertThat(MatchSeats.Of(SeatOccupant.Host, SeatOccupant.Guest, SeatOccupant.Guest, SeatOccupant.Bot).Problem).IsEmpty();
        AssertThat(MatchSeats.Of(SeatOccupant.Guest, SeatOccupant.Guest, SeatOccupant.Guest, SeatOccupant.Bot).Problem).IsEmpty();
        AssertThat(MatchSeats.Of(SeatOccupant.Guest, SeatOccupant.Guest, SeatOccupant.Guest, SeatOccupant.Guest).Problem)
            .Contains("three Guests");
    }

    [TestCase]
    public void FormatAndSeatsSurviveSavingAndLoading()
    {
        ConfigFile file = new();
        MatchSettings chosen = MatchSettings.Default with { Seats = MatchSeats.BotVsBot };
        chosen.WriteTo(file, "match");

        AssertThat(MatchSettings.ReadFrom(file, "match")).IsEqual(chosen);
    }

    [TestCase]
    public void SettingsSavedWithTheRetiredModeLoadTheirSeats()
    {
        ConfigFile solo = new();
        solo.SetValue("match", "mode", 0);
        solo.SetValue("match", "starting_resources", 2);
        ConfigFile lan = new();
        lan.SetValue("match", "mode", 1);

        var fromSolo = MatchSettings.ReadFrom(solo, "match");
        AssertThat(fromSolo.Seats).IsEqual(MatchSeats.HostVsBot);
        AssertThat(fromSolo.StartingResources).IsEqual(StartingResourcesLevel.Plentiful);
        AssertThat(MatchSettings.ReadFrom(lan, "match").Seats).IsEqual(MatchSeats.HostVsGuest);
    }

    [TestCase]
    public void SeatsThatDoNotFitTheFormatFallBackToTheDefault()
    {
        ConfigFile file = new();
        MatchSettings.Default.WriteTo(file, "match");
        file.SetValue("match", "seats", new int[] { 2, 2, 2 });
        AssertThat(MatchSettings.ReadFrom(file, "match").Seats).IsEqual(MatchSeats.HostVsBot);

        file.SetValue("match", "seats", new int[] { 0, 0 });
        AssertThat(MatchSettings.ReadFrom(file, "match").Seats).IsEqual(MatchSeats.HostVsBot);
    }
}

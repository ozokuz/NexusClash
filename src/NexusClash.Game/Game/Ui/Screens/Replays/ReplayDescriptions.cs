using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Systems.Replays;
using NexusClash.Ui.Screens.Result;
using NexusClash.Ui.Screens.Title;
using NexusClash.Simulation.Replays;

namespace NexusClash.Ui.Screens.Replays;

/// <summary>
/// The words the Replays screen shows for a <see cref="ReplayHeader"/>: when it was recorded, its
/// Match mode, Environment, Format, Seats by Team, Map seed and length, who won, and why another Game version can't play it.
/// </summary>
public static class ReplayDescriptions
{
    public const string Separator = "  ·  ";

    /// <summary>When the match was recorded, in local time: "2026-12-03 14:05".</summary>
    public static string Date(ReplayHeader header) =>
        header.RecordedAtUtc().ToLocalTime().ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture);

    /// <summary>"Short Combat  ·  Forest World  ·  2v2  ·  Host + Guest vs Bot + Bot  ·  Seed 77  ·  12:34".</summary>
    public static string Detail(ReplayHeader header)
    {
        MatchSettings settings = header.MatchSettings();
        return string.Join(Separator,
            MatchConfig.GetModeDisplayName(settings.Mode),
            MatchConfig.GetEnvironmentDisplayName(settings.Environment),
            MatchSettingsDescriptions.Format(settings.Format).Title ?? string.Empty,
            Seats(settings),
            $"Seed {settings.MapSeed.ToString(CultureInfo.InvariantCulture)}",
            Length(header.LengthSeconds));
    }

    /// <summary>Who held each Seat, Teams joined by "vs" and allies by "+": "Host + Guest vs Bot + Bot", or a Bot's character where it had one.</summary>
    public static string Seats(MatchSettings settings)
    {
        MatchFormat format = settings.Format;
        MatchSeats seats = settings.Seats;
        IReadOnlyList<SideId> sides = MatchFormats.Sides(format);
        IEnumerable<string> teams = sides
            .Where(side => (int)side < seats.Count)
            .GroupBy(side => MatchFormats.TeamOf(format, side))
            .Select(team => string.Join(" + ", team.Select(side => NameOf(settings, side))));
        return string.Join(" vs ", teams);
    }

    private static string NameOf(MatchSettings settings, SideId side) =>
        settings.CharacterOf(side) is DefinitionId id && settings.CharacterChoices.FirstOrDefault(character => character.Id == id.Value) is { } known
            ? known.DisplayName
            : SeatOccupants.Name(settings.Seats[side]);

    /// <summary>"m:ss", or "h:mm:ss" from an hour on.</summary>
    public static string Length(float seconds)
    {
        var length = TimeSpan.FromSeconds(Math.Max(0, Math.Floor(seconds)));
        return length.TotalHours >= 1
            ? length.ToString(@"h\:mm\:ss", CultureInfo.InvariantCulture)
            : length.ToString(@"m\:ss", CultureInfo.InvariantCulture);
    }

    /// <summary>"Lime + Magenta win", "Orange wins", "Draw", or "Unfinished" when the match was left.</summary>
    public static string Winner(ReplayHeader header)
    {
        if (!header.Finished)
        {
            return "Unfinished";
        }

        return header.Winner is SideId winner
            ? MatchStandings.WinnerLine(MatchFormats.AlliesOf(header.MatchSettings().Format, winner))
            : MatchStandings.WinnerLine([]);
    }

    /// <summary>Why this build can't play the Replay, or empty when it can.</summary>
    public static string VersionNote(ReplayHeader header) =>
        header.IsPlayable ? string.Empty : $"Recorded on {GameReplays.VersionOf(header)}; only that version can play it.";
}

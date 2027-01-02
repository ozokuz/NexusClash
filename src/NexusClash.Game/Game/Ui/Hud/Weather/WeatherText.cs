using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using NexusClash.Data;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Views;
using NexusClash.Simulation.Weather;
using NexusClash.Ui.Hud.Minimap;
using NexusClash.Ui.Hud.Shocks;
using NexusClash.World.Environments;

namespace NexusClash.Ui.Hud.Weather;

/// <summary>The words for the Weather cycle.</summary>
public static class WeatherText
{
    private static readonly string[] _winds = ["south", "south-east", "east", "north-east", "north", "north-west", "west", "south-west"];

    /// <summary>"Calm", "Omen" or "Storm".</summary>
    public static string Phase(WeatherPhase phase) => phase.ToString();

    /// <summary>"Thunderstorm in 1:12", or "Thunderstorm, 0:48 left".</summary>
    public static string Title(WeatherView weather, StormDefinition? storm)
    {
        ArgumentNullException.ThrowIfNull(weather);
        string name = storm?.NameOf(weather.KnownNumber) ?? "Storm";
        return weather.Phase == WeatherPhase.Storm ? $"{name}, {ShockText.Clock(weather.SecondsLeft)} left" : $"{name} in {ShockText.Clock(weather.SecondsLeft)}";
    }

    /// <summary>What the ring tells in full: what comes when, what it does and what helps, and for a Spectator how each Side is prepared.</summary>
    public static string Body(WeatherView weather, StormDefinition? storm, MatchController match)
    {
        ArgumentNullException.ThrowIfNull(weather);
        ArgumentNullException.ThrowIfNull(match);
        bool hasBell = match.LastView?.Sides.Any(side => side.Shelter != null) == true;
        bool isOnlyOne = match.Config.PlayedEnvironment.WeatherIn(match.Config.PlayedMode)?.Storms == 1;
        List<string> lines = [weather.Phase switch
        {
            WeatherPhase.Calm => $"The Omen of Storm {weather.Number} begins in {ShockText.Clock(weather.SecondsLeft)}.",
            WeatherPhase.Omen => $"Storm {weather.Number} breaks in {ShockText.Clock(weather.SecondsLeft)}.{(hasBell ? " Ring the bell to call everybody in." : string.Empty)}",
            _ => $"Storm {weather.Number} is over in {ShockText.Clock(weather.SecondsLeft)}.",
        }];
        if (isOnlyOne)
        {
            lines.Add("It is the only one of this match.");
        }
        else if (weather.Strength > 0)
        {
            lines.Add($"Strength {weather.Strength}%. Each Storm is stronger than the one before, up to {storm?.MostPercent}%.");
        }
        else
        {
            lines.Add("Each Storm is stronger than the one before. A Weather Vane tells how strong the next one is, and when it comes.");
        }

        if (weather.WorseHalves != MapHalves.None)
        {
            lines.Add($"A Weather Engine made it {weather.WorsePercent}% stronger in the {MinimapHalves.NamesOf(weather.WorseHalves, match)} of the Minimap.");
        }

        if (weather.IsHeldBack)
        {
            lines.Add("A Weather Engine held it back. Nobody can do that to it again.");
        }

        lines.AddRange(weather.Coming.Select(coming => $"Storm {coming.Number}: {storm?.NameOf(coming.Number) ?? "Storm"}, strength {coming.Strength}%, wind to the {Compass(coming.WindYaw)}."));

        if (weather.IsMuddy)
        {
            lines.Add(storm?.Hazards.FirstOrDefault(hazard => hazard.MudText.Length > 0)?.MudText ?? "Dirt roads are slow.");
        }

        if (weather.IsUnnamed && storm != null)
        {
            lines.Add($"Nobody knows what it brings. It may be any of these, and not all at once: {string.Join(", ", storm.Hazards.Select(hazard => hazard.DisplayName).Distinct())}.");
        }

        lines.AddRange((storm?.HazardsOf(weather.KnownNumber) ?? []).Select(hazard =>
            $"{hazard.DisplayName}: {hazard.Description}{(hazard.WetDescription.Length > 0 && IsWetHarmful(match) ? " " + hazard.WetDescription : string.Empty)}"));
        if (match.IsSpectating && match.LastView is MatchView view)
        {
            lines.AddRange(view.Sides.Where(side => side.Shelter != null).Select(side => $"{SideNames.Of(side.Side)}: {side.Shelter!.Places} places, {side.Shelter.Outside} outside{(side.Shelter.IsBellOn ? ", its bell is on" : string.Empty)}"));
        }

        return string.Join("\n", lines);
    }

    /// <summary>"north-east": where a wind with <paramref name="yaw"/> blows to on a Map with north on top.</summary>
    public static string Compass(float yaw) => _winds[Mathf.PosMod(Mathf.RoundToInt(yaw / Mathf.Tau * _winds.Length), _winds.Length)];

    /// <summary>What a Weather Engine does: "holds the Storm back".</summary>
    public static string Pulled(WeatherLever lever, MatchController match) => lever switch
    {
        WeatherLever.Now => "brings the Storm on: its Omen begins now",
        WeatherLever.Back => "holds the Storm back",
        _ => $"makes the Storm worse in the {MinimapHalves.NamesOf(lever.HalfOf(), match)} of the Minimap",
    };

    /// <summary>True when the player's Units want a dry place, or for a Spectator those of any Side.</summary>
    private static bool IsWetHarmful(MatchController match) => match.ControlledSeat is SideId seat
        ? match.Config.NeedOf(seat, NeedKind.DryPlace) != null
        : match.LastView?.Sides.Any(side => match.Config.NeedOf(side.Side, NeedKind.DryPlace) != null) == true;

    /// <summary>"people outside", or "outside, 4 in the lee", with what the cover of this Storm is called.</summary>
    public static string OutsideOf(int covered, CoverKindDefinition? kind) => covered <= 0 || kind == null ? "people outside" : $"outside, {covered} {kind.Place}";

    /// <summary>"3 have no place. Worker is the farthest"; empty while there is a place for everybody.</summary>
    public static string NoPlace(int withoutPlace, string farthest) =>
        withoutPlace <= 0 ? string.Empty : $"{withoutPlace} {(withoutPlace == 1 ? "has" : "have")} no place. {farthest} is the farthest";

    /// <summary>What a Side is told once a Storm is over.</summary>
    public static string Passed(StormPassed passed, bool hasTiers)
    {
        ArgumentNullException.ThrowIfNull(passed);
        return !passed.CouldHarm ? $"The Storm is over. It harmed nobody{(hasTiers ? ", so no Tier counts it" : string.Empty)}" : passed.Caught == 0 ? "The Storm is over. Nobody was left outside" : $"The Storm is over. It caught {passed.Caught} of your people outside";
    }

    /// <summary>What everybody is told when people were driven out of a Shelter.</summary>
    public static string Broken(ShelterBroken broken, MatchController match)
    {
        ArgumentNullException.ThrowIfNull(broken);
        ArgumentNullException.ThrowIfNull(match);
        string by = match.Controls(broken.By) ? "You drove" : $"{SideNames.Of(broken.By)} drove";
        return $"{by} {(match.Controls(broken.Side) ? "your people" : $"the people of {SideNames.Of(broken.Side)}")} out into the Storm";
    }
}

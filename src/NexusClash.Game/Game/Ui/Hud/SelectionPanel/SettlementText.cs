using System.Collections.Generic;
using NexusClash.Cards.Effects;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Views;
using NexusClash.Simulation.Weather;
using NexusClash.Ui.Hud.Weather;

namespace NexusClash.Ui.Hud.SelectionPanel;

/// <summary>What the HUD says about a building of what research opened in Survival, Exploration and Statecraft, for everyone who sees it.</summary>
public static class SettlementText
{
    /// <summary>One line for each thing there is to say; empty for a building with nothing of that.</summary>
    public static string Of(BuildingView building, MatchController match)
    {
        List<string> lines = [.. GuardianText.At(building, match)];
        if (building.KnowHow is not KnowHowView now)
        {
            return string.Join("\n", lines);
        }

        if (now.Rations is int step && match.Config.TechnologyEffect<SetRationsDefinition>() is SetRationsDefinition rations && step < rations.Steps.Length)
        {
            lines.Add($"Rations: {rations.Steps[step].DisplayName}");
        }

        if (now.CellarPlaces > 0)
        {
            lines.Add(now.DiggingSeconds > 0 ? $"People dig a cellar, {KnowHowText.Clock(now.DiggingSeconds)} left"
                : now.IsHatchShut ? "The hatch is shut: nobody gets out before the Storm is over" : $"A cellar with room for {now.CellarPlaces}");
        }

        if (now.CaughtPercent is int full && match.Definitions?.GetBuilding(building.Definition).KnowHow?.Catcher is CatcherRecord catcher)
        {
            string what = catcher.Good is DefinitionId good ? $"{now.Caught} {match.Config.Goods.GetDisplayName(good)}" : $"{now.Caught} power";
            lines.Add(full == 0 ? "Empty: it fills in a Storm" : full >= 100 ? $"Full: {what} to take out before the Storm ends" : $"{what} caught, {full}% full");
        }

        if (now.Sounding is SoundingView sounding && match.Definitions?.GetBuilding(building.Definition).KnowHow?.Sounder is SounderRecord sounder)
        {
            lines.Add(sounding.Digs != null ? $"The crew digs a Deposit open, {sounding.Percent}%"
                : sounding.Strikes < sounder.Strikes ? $"{sounding.Strikes} of {sounder.Strikes} strikes, the next is {sounding.Percent}% ready" : $"It has heard all there is within {sounder.Strikes * sounder.ReachPerStrike:0} m");
            if (match.Controls(building.Side) && sounding.Strikes > 0)
            {
                lines.Add(sounding.Heard.Count == 0 ? "Nothing buried so far" : $"{sounding.Heard.Count} buried {(sounding.Heard.Count == 1 ? "Deposit" : "Deposits")} heard");
            }
        }

        if (now.Engine is EngineView engine)
        {
            lines.Add(engine.Pulled is WeatherLever lever ? $"It {WeatherText.Pulled(lever, match)}" : engine.HasPower ? "Ready: one lever for this Storm" : "It stands still: it needs all its power");
        }

        if (now.Roof is RoofView roof)
        {
            lines.Add(!roof.IsWhole ? "The glass is broken: whoever is under it stands outside. Mend it" : roof.HasPower ? "No Storm gets in here" : "It keeps no Storm off: it needs all its power");
        }

        if (now.Crop is CropView crop && match.Definitions?.GetBuilding(building.Definition).KnowHow?.Crop is CropRecord sort)
        {
            string plant = match.Config.Goods.GetDisplayName(sort.Good);
            lines.Add(crop.Stage switch
            {
                CropStage.Growing => $"{plant} grows, {crop.Percent}%",
                CropStage.Ripe => crop.SecondsLeft > 0 ? $"Ripe: bring the {plant} in, it rots in {KnowHowText.Clock(crop.SecondsLeft)}" : "The rest rots now",
                CropStage.Rotten => $"The {plant} rotted. It comes up again with the next Storm",
                _ => $"{plant} is sown: it grows in a Storm",
            });
        }

        if (now.LevySeconds is int levy)
        {
            lines.Add($"The Workers fight for another {KnowHowText.Clock(levy)}");
        }

        if (now.Posted > 0)
        {
            lines.Add($"{now.Posted} of {match.Definitions?.GetBuilding(building.Definition).KnowHow?.PostPlaces ?? now.Posted} fighters have their post here");
        }

        return string.Join("\n", lines);
    }
}

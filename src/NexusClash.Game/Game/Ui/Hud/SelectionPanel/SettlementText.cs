using System.Collections.Generic;
using NexusClash.Cards.Effects;
using NexusClash.Match;
using NexusClash.Simulation.Views;

namespace NexusClash.Ui.Hud.SelectionPanel;

/// <summary>What the HUD says about a building of what research opened in Survival, Exploration and Statecraft, for everyone who sees it.</summary>
public static class SettlementText
{
    /// <summary>One line for each thing there is to say; empty for a building with nothing of that.</summary>
    public static string Of(BuildingView building, MatchController match)
    {
        if (building.KnowHow is not KnowHowView now)
        {
            return string.Empty;
        }

        List<string> lines = [];
        if (now.Rations is int step && match.Config.TechnologyEffect<SetRationsDefinition>() is SetRationsDefinition rations && step < rations.Steps.Length)
        {
            lines.Add($"Rations: {rations.Steps[step].DisplayName}");
        }

        return string.Join("\n", lines);
    }
}

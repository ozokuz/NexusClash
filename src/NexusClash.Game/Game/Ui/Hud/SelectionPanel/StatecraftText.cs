using System.Collections.Generic;
using System.Linq;
using NexusClash.Cards.Effects;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Statecraft;
using NexusClash.Simulation.Views;
using NexusClash.Ui.Hud.Research;
using NexusClash.Ui.Kit;

namespace NexusClash.Ui.Hud.SelectionPanel;

/// <summary>What the HUD says of what Sides do about each other: ears, ports, letters, the Assembly, colonies.</summary>
public static class StatecraftText
{
    /// <summary>What a notice says of <paramref name="news"/>, which is the player's own.</summary>
    public static string News(EarNews news) => news.What switch
    {
        EarNewsKind.Found => "There was an ear in your building. Now you decide what it hears",
        EarNewsKind.NothingFound => "Your people looked everywhere and found no new ear",
        EarNewsKind.Unpaid => "You couldn't pay one of your ears, and it has left",
        _ => "One of your ears has nothing left to listen to",
    };

    /// <summary>What a notice says of <paramref name="news"/>, which everybody hears.</summary>
    public static string News(StatecraftNews news, bool isMine, MatchConfig config)
    {
        string who = isMine ? "You" : SideNames.Of(news.Side);
        string law = news.About is DefinitionId about && LawText.Find(about, config) is { } found ? LawText.NameOf(found, news.Other) : string.Empty;
        return news.What switch
        {
            StatecraftNewsKind.PortOpened => $"{who} {(isMine ? "have" : "has")} opened a port for all: nobody does harm there",
            StatecraftNewsKind.VoteCalled => $"{who} {(isMine ? "call" : "calls")} all to a vote: {law}",
            StatecraftNewsKind.LawPassed => $"It is law until the next Storm: {law}",
            StatecraftNewsKind.LawRefused => $"It is no law: {law}",
            StatecraftNewsKind.LawEnded => $"The law is over: {law}",
            StatecraftNewsKind.LawBroken => $"{who} broke the law: {law}",
            StatecraftNewsKind.ColonyFounded => $"{who} {(isMine ? "have" : "has")} founded a colony",
            StatecraftNewsKind.ColonyLost => $"{(isMine ? "Your" : $"{who}'s")} colony is gone",
            _ => isMine ? "Your port is closed" : $"The port of {who} is closed",
        };
    }

    /// <summary>One line for each thing there is to say about <paramref name="building"/>, which may be a rival's or only be remembered.</summary>
    public static string Of(BuildingView building, MatchController match) =>
        string.Join("\n", new[] { PortAt(building, match), LawAt(building, match), EarsAt(building, match) }.Where(line => line.Length > 0));

    private static string LawAt(BuildingView building, MatchController match)
    {
        if (match.LastView?.Assembly is not AssemblyView assembly || match.Definitions?.GetBuilding(building.Definition).KnowHow?.HoldsAssembly != true)
        {
            return string.Empty;
        }

        return assembly.Open is MotionView open ? $"All vote: {LawText.NameOf(open, match.Config)}"
            : assembly.Law is MotionView law ? $"The law: {LawText.NameOf(law, match.Config)}" : "No law is in force";
    }

    private static string PortAt(BuildingView building, MatchController match) => match.LastView?.Ports.Any(port => port.Building == building.Id) == true
        ? $"A free port: any two Sides trade here, {match.Config.TechnologyEffect<OpenPortsDefinition>()?.KeepsPercent ?? 0}% of it stays, and nobody does harm in the circle" : string.Empty;

    /// <summary>What an ear of the player's in <paramref name="building"/> says, and which ears they have found there; a line for each. Empty without any. A Spectator reads both, with the Sides named.</summary>
    private static string EarsAt(BuildingView building, MatchController match)
    {
        List<string> lines = [];
        foreach (EarView ear in match.LastView?.Ears ?? [])
        {
            if (ear.Building != building.Id)
            {
                continue;
            }

            if (ear.News is EarReportView news)
            {
                lines.Add(Report(ear.Owner, news, match));
            }

            if (ear.Story is EarStory story)
            {
                lines.Add($"{SideNames.Of(ear.Owner)} has an ear here. It hears {Of(ear.Of, story, match)}");
            }
        }

        return string.Join("\n", lines);
    }

    private static string Report(SideId owner, EarReportView news, MatchController match)
    {
        List<string> parts = [$"{(owner == match.ControlledSide ? "Your ear" : $"The ear of {SideNames.Of(owner)}")}: {(news.Stores.IsEmpty ? "nothing lies there" : string.Join(", ", news.Stores.Select(amount => $"{amount.Amount} {match.Config.Goods.GetDisplayName(amount.Good)}")))}"];
        if (news.Makes is DefinitionId made)
        {
            parts.Add($"It makes {NameOf(made, match)}");
        }

        if (news.Queue.Count > 0)
        {
            parts.Add($"Then {string.Join(", ", news.Queue.Select(unit => NameOf(unit, match)))}");
        }

        if (news.Studies.Count > 0)
        {
            parts.Add($"They study {string.Join(" and ", news.Studies.Select(match.Config.TechnologyNameOf))}");
        }

        return string.Join("\n", parts);
    }

    private static string Of(SideId owner, EarStory story, MatchController match) => story switch
    {
        { Kind: EarStoryKind.Good, What: DefinitionId good } => $"of {story.Amount} {match.Config.Goods.GetDisplayName(good)}",
        { Kind: EarStoryKind.Study, What: DefinitionId technology } => $"that {(owner == match.ControlledSide ? "you study" : $"{SideNames.Of(owner)} studies")} {match.Config.TechnologyNameOf(technology)}",
        { Kind: EarStoryKind.Nothing } => "nothing",
        _ => "the truth",
    };

    /// <summary>The name of a recipe's product, or of a Unit.</summary>
    private static string NameOf(DefinitionId made, MatchController match) =>
        match.Definitions?.TryGetRecipe(made, out FactoryRecipeRecord? recipe) == true ? match.Config.Goods.GetDisplayName(recipe.MainGood) : MatchConfig.DisplayNameOf(made, match.Config);
}

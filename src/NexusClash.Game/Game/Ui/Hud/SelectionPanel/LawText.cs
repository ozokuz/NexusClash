using System.Linq;
using NexusClash.Cards.Effects;
using NexusClash.Data;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Views;

namespace NexusClash.Ui.Hud.SelectionPanel;

/// <summary>The words for laws of the Assembly, whose names and rules are authored with the technology.</summary>
public static class LawText
{
    public static LawDefinition? Find(DefinitionId law, MatchConfig config) => config.TechnologyEffect<CallAssemblyDefinition>()?.Laws.FirstOrDefault(each => each.Id == law.Value);

    public static string NameOf(LawDefinition law, SideId? named) => WithSide(DataText.Fill(law.DisplayName, law), named);

    public static string Of(LawDefinition law, SideId? named) => WithSide(DataText.Fill(law.Description, law), named);

    public static string NameOf(MotionView motion, MatchConfig config) => Find(motion.Law, config) is LawDefinition law ? NameOf(law, motion.Named) : motion.Law.Value;

    public static string Of(MotionView motion, MatchConfig config) => Find(motion.Law, config) is LawDefinition law ? Of(law, motion.Named) : string.Empty;

    /// <summary>"Yes: Cyan, Lime. No: Orange."</summary>
    public static string Votes(AssemblyView assembly)
    {
        string For(bool isYes) => string.Join(", ", assembly.Votes.Where(vote => vote.IsYes == isYes).Select(vote => SideNames.Of(vote.Side)));
        string[] peoples = [.. assembly.Peoples.Select(people => $"{MatchConfig.GetPeopleDisplayName(people.People)} with {SideNames.Of(people.With)}")];
        return string.Join(". ", new[] { ("Yes", For(true)), ("No", For(false)), ("Peoples vote", string.Join(", ", peoples)) }.Where(part => part.Item2.Length > 0).Select(part => $"{part.Item1}: {part.Item2}"));
    }

    /// <summary>"Broken by Orange, 2 times by Lime"; empty while nobody has.</summary>
    public static string Breaches(AssemblyView assembly) => assembly.Breaches.Count == 0 ? string.Empty
        : "Broken " + string.Join(", ", assembly.Breaches.Select(breach => breach.Times == 1 ? $"by {SideNames.Of(breach.Side)}" : $"{breach.Times} times by {SideNames.Of(breach.Side)}"));

    private static string WithSide(string text, SideId? named) => named is SideId side ? text.Replace("{Side}", SideNames.Of(side)) : text;
}

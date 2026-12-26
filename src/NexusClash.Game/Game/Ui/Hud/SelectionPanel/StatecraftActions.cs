using System;
using System.Collections.Generic;
using System.Linq;
using NexusClash.Cards.Effects;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Statecraft;
using NexusClash.Simulation.Views;
using NexusClash.Simulation.Weather;
using NexusClash.Ui.Hud.Research;

namespace NexusClash.Ui.Hud.SelectionPanel;

/// <summary>What the player can do about other Sides at a building, their own or a rival's, each with its words.</summary>
public static class StatecraftActions
{
    /// <summary>How many of a Good an ear can be made to hear of, one after the other.</summary>
    private static readonly int[] _amounts = [10, 40, 120];

    public static IReadOnlyList<BarAction> Of(BuildingView building, MatchController match, bool controls)
    {
        List<BarAction> actions = [];
        if (match.ControlledSide is SideId side && match.Config.TechnologyEffect<BuyEarsDefinition>()?.ToRecord() is BuyEars ears)
        {
            if (controls)
            {
                AddSearch(actions, building, match, ears);
                AddStories(actions, building, match);
            }
            else if (match.TeamOf(building.Side) != match.TeamOf(side))
            {
                AddEar(actions, building, match, side, ears);
            }
        }

        if (controls && match.EffectOf<OpenPorts>(building.Side) is OpenPorts port && building.IsUnderConstruction != true && match.Definitions!.GetBuilding(building.Definition).IsMarketPost)
        {
            bool isOpen = match.LastView?.Ports.Any(each => each.Building == building.Id) == true;
            actions.Add(isOpen
                ? new BarAction("Close the port", "Fights are possible here again, and deals that others have here are off. Not while their fighters are in the circle.", MatchOrder.SetPort(building.Side, building.Id, opens: false))
                : new BarAction("Open the port", $"Any two other Sides can trade here with each other, and {port.KeepsPercent}% of it stays with you. Nobody can hurt or rob anybody in the circle, and neither can you.", MatchOrder.SetPort(building.Side, building.Id, opens: true)));
        }

        if (controls && match.EffectOf<CallAssembly>(building.Side) != null && building.IsUnderConstruction != true && match.Definitions!.GetBuilding(building.Definition).KnowHow?.HoldsAssembly == true)
        {
            AddLaws(actions, building, match);
        }

        if (controls && building.Tier != null && building.IsUnderConstruction != true && match.EffectOf<FoundColony>(building.Side) != null)
        {
            AddColonies(actions, building, match);
        }

        return actions;
    }

    /// <summary>A second HQ can become a colony: as it is, or with one of the ways that the forks have closed.</summary>
    private static void AddColonies(List<BarAction> actions, BuildingView building, MatchController match)
    {
        SideView? own = match.LastView?.SideOf(building.Side);
        if (own?.Tier is not { Colony: null, Upgrade: TierUpgradeView main } || main.Hq == building.Id || own.Research?.Notes is not ResearchNotesView notes || match.TreeOf(building.Side) is not ResearchTree tree)
        {
            return;
        }

        const string Body = "It starts at the first Tier with needs of its own, and what stands nearer to it than to your main HQ goes by its Tier. Everybody hears of it, and there is no way back.";
        TechnologySet ways = tree.WaysForColony(notes.Known, notes.Shown);
        for (int number = 0; number < tree.Technologies.Count; number++)
        {
            if (ways.Contains(number))
            {
                string name = match.Config.TechnologyNameOf(tree[number].Id);
                actions.Add(new BarAction($"Colony with {name}", $"{name} is open there, and only there. {Body}", MatchOrder.FoundColony(building.Side, building.Id, tree[number].Id)));
            }
        }

        actions.Add(new BarAction("Found a colony", Body, MatchOrder.FoundColony(building.Side, building.Id)));
    }

    private static void AddLaws(List<BarAction> actions, BuildingView building, MatchController match)
    {
        if (match.LastView?.Assembly is not AssemblyView assembly)
        {
            return;
        }

        string? warning = assembly.Open != null ? "One vote at a time" : match.LastView.Weather is { Phase: WeatherPhase.Storm } ? "Not in a Storm"
            : assembly.Called.Contains(building.Side) ? "You have called one vote already: again after the next Storm" : null;
        foreach (LawDefinition law in match.Config.TechnologyEffect<CallAssemblyDefinition>()?.Laws ?? [])
        {
            DefinitionId id = new(law.Id);
            if (!assembly.Laws.Contains(id))
            {
                continue;
            }

            SideId?[] against = law.NamesSide
                ? [.. match.LastView.Sides.Select(each => each.Side).Where(side => match.TeamOf(side) != match.TeamOf(building.Side) && !match.LastView.Outcome.IsDefeated(side)).Select(side => (SideId?)side)]
                : [null];
            foreach (SideId? named in against)
            {
                actions.Add(new BarAction(LawText.NameOf(law, named), $"{LawText.Of(law, named)} All Sides vote, and it holds until the next Storm, for you too.", MatchOrder.CallAssembly(building.Side, building.Id, id, named)) { Warning = warning });
            }
        }
    }

    private static void AddEar(List<BarAction> actions, BuildingView building, MatchController match, SideId side, BuyEars rule)
    {
        if (match.LastView?.Ears.Any(ear => ear.Building == building.Id && ear.Owner == side) == true)
        {
            actions.Add(new BarAction("Stop paying", "Your ear leaves this building at once, and you hear nothing more from it.", MatchOrder.EndEar(side, building.Id)));
            return;
        }

        if (match.EffectOf<BuyEars>(side) == null || building.IsRemembered || building.Stores.Count == 0)
        {
            return;
        }

        int have = match.LastView?.Ears.Count(ear => ear.Owner == side) ?? 0;
        actions.Add(new BarAction("Buy an ear",
            $"Costs {SettlementActions.Goods(rule.Price, match)} every {KnowHowText.Clock(rule.EverySeconds)}. You hear what lies here and what is made or studied, for as long as you pay. If its owner finds the ear, they decide what you hear, and nobody tells you.",
            MatchOrder.BuyEar(side, building.Id))
        { Warning = have >= rule.Most ? $"You pay for {have} ears already" : null });
    }

    private static void AddSearch(List<BarAction> actions, BuildingView building, MatchController match, BuyEars rule)
    {
        if (building.IsUnderConstruction == true || building.Stores.Count == 0)
        {
            return;
        }

        actions.Add(new BarAction("Search it", $"Costs {SettlementActions.Goods(rule.SearchCost, match)}, whether there is anything to find or not. Your people look for rivals' ears here. From then on you decide what a found ear hears, and its owner isn't told.", MatchOrder.SearchForEars(building.Side, building.Id)));
    }

    /// <summary>For every ear found here, what it is to hear: the truth, nothing, a Good and how many, or a technology. Each press of the last ones names the next.</summary>
    private static void AddStories(List<BarAction> actions, BuildingView building, MatchController match)
    {
        foreach (EarView ear in match.LastView?.Ears ?? [])
        {
            if (ear.Building != building.Id || ear.Story is not EarStory now)
            {
                continue;
            }

            DefinitionId[] goods = [.. match.Definitions!.Goods.Where(good => !good.IsPaper).Select(good => good.Id)];
            DefinitionId[] studies = [.. match.TreeOf(building.Side)?.Technologies.Select(technology => technology.Id) ?? []];
            DefinitionId good = now.Kind == EarStoryKind.Good ? NextOf(goods, now.What) : goods[0];
            int amount = now.Kind == EarStoryKind.Good ? now.Amount : _amounts[1];
            string whose = SideNames.Of(ear.Owner);
            Add("The truth", $"The ear of {whose} hears what is true.", EarStory.Truth);
            Add("Nothing", $"The ear of {whose} hears that nothing lies here and nobody works.", new EarStory(EarStoryKind.Nothing));
            Add(now.Kind == EarStoryKind.Good ? "Other Goods" : "False Goods", $"The ear of {whose} hears of {amount} {match.Config.Goods.GetDisplayName(good)} here. Press again for the next Good.", new EarStory(EarStoryKind.Good, good, amount));
            if (now is { Kind: EarStoryKind.Good, What: DefinitionId told })
            {
                int next = _amounts[(Array.IndexOf(_amounts, now.Amount) + 1) % _amounts.Length];
                Add($"Say {next}", $"The ear of {whose} hears of {next} {match.Config.Goods.GetDisplayName(told)}.", now with { Amount = next });
            }

            if (building.Learning != null && studies.Length > 0)
            {
                DefinitionId study = now.Kind == EarStoryKind.Study ? NextOf(studies, now.What) : studies[0];
                Add("False study", $"The ear of {whose} hears that you study {match.Config.TechnologyNameOf(study)}. Press again for the next technology.", new EarStory(EarStoryKind.Study, study));
            }

            void Add(string text, string body, EarStory story) =>
                actions.Add(new BarAction(text, body, MatchOrder.TellEar(building.Side, building.Id, ear.Owner, story)) { IsOn = story == now });
        }
    }

    private static DefinitionId NextOf(DefinitionId[] of, DefinitionId? now) => of[(Array.FindIndex(of, each => each == now) + 1) % of.Length];
}

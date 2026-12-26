using System.Collections.Generic;
using System.Linq;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Statecraft;

namespace NexusClash.Simulation.Views;

/// <summary>What a viewer hears from ears, and of ears.</summary>
public static partial class Observer
{
    private static ValueList<EarView> EarsFor(Match match, System.Func<SideId, bool> isMine)
    {
        if (match.Ears.Count == 0)
        {
            return [];
        }

        List<EarView> ears = [];
        foreach (EarState ear in match.Ears)
        {
            if (!match.TryGetBuilding(ear.Building, out BuildingState building))
            {
                continue;
            }

            bool pays = isMine(ear.Owner);
            bool found = ear.IsFound && isMine(building.Side);
            if (pays || found)
            {
                ears.Add(new EarView(ear.Building, ear.Owner, building.Side) { News = pays ? ReportOf(match, building, ear.Story) : null, Story = found ? ear.Story : null });
            }
        }

        return [.. ears];
    }

    /// <summary>What an ear in <paramref name="building"/> says. A story that isn't true is made of the story and of what buildings of that kind can do, never of what this one does.</summary>
    private static EarReportView ReportOf(Match match, BuildingState building, EarStory story)
    {
        switch (story)
        {
            case { Kind: EarStoryKind.Good, What: DefinitionId good }:
                FactoryRecipeRecord? recipe = match.Definitions.RecipesOf(building.Definition)
                    .FirstOrDefault(each => each.Outputs.Any(amount => amount.Good == good) || each.Inputs.Any(amount => amount.Good == good));
                return new EarReportView([new GoodAmount(good, story.Amount)], recipe?.Id, [], []);
            case { Kind: EarStoryKind.Study, What: DefinitionId technology }:
                return new EarReportView([], null, [], [technology]);
            case { Kind: EarStoryKind.Nothing }:
                return new EarReportView([], null, [], []);
        }

        ProductionQueue queue = building.ProductionBuilding is { } line ? new(line.HasActiveBuild ? line.ActiveUnit : null, [.. line.Waiting]) : new(building.AutomaticFactory?.Recipe, []);
        return new EarReportView(HeldAt(match, building.Id), queue.Active, queue.Waiting, [.. match.StudiesAt(building).Select(study => match.ResearchOf(building.Side)!.Tree[study.Technology].Id)]);
    }

    private readonly record struct ProductionQueue(DefinitionId? Active, ValueList<DefinitionId> Waiting);

    /// <summary>All that lies at a building, whatever for.</summary>
    private static GoodAmounts HeldAt(Match match, EntityId building)
    {
        SortedDictionary<int, GoodAmount> held = [];
        foreach (GoodsStore store in match.Stores?.At(building)?.All ?? [])
        {
            foreach (GoodAmount amount in match.Stores!.HeldIn(store))
            {
                int index = match.Stores.IndexOf(amount.Good);
                held[index] = amount with { Amount = amount.Amount + (held.TryGetValue(index, out GoodAmount before) ? before.Amount : 0) };
            }
        }

        return [.. held.Values];
    }
}

using System.Collections.Immutable;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Units;

namespace NexusClash.Simulation.Reasons;

/// <summary>Waste that nobody takes, crews that rest after a long shift, and factories that wait for Tools.</summary>
internal static class WorkshopReasons
{
    /// <summary>Before anybody asks for a crew: the people are there, but tired.</summary>
    public static ImmutableArray<ReasonRule> Rules { get; } = [new(QuestionKind.StandsStill, CrewRests)];

    /// <summary>Before a Depot counts as full: it may have room, but not for more waste.</summary>
    public static ImmutableArray<ReasonRule> WasteRules { get; } = [new(QuestionKind.NotCarried, WasteUnwanted)];

    /// <summary>After all others, as such a building does work.</summary>
    public static ImmutableArray<ReasonRule> LastRules { get; } =
    [
        new(QuestionKind.StandsStill, NoTools),
        new(QuestionKind.StandsStill, DepotRefusesWaste),
    ];

    private static Answer? CrewRests(ReasonSearch search, Question question)
    {
        if (search.BuildingAt(question.At) is not { IsOperational: true } building || !search.Match.IsCrewResting(building) || !WorkReasons.HasWork(search, building))
        {
            return null;
        }

        int least = int.MaxValue;
        foreach (UnitState unit in search.Match.UnitsInsideOf(building.Id))
        {
            least = SimMath.Min(least, unit.TicksToRest);
        }

        return new Answer(new ReasonStep(ReasonKind.CrewRests, building.Id) { Amount = (int)SimMath.Ceiling(TickRate.SecondsOf(least)) }, Weight: StandstillWeight.Mild);
    }

    /// <summary>The Depot takes no more waste, which is what somebody would bring there.</summary>
    internal static Answer? WasteUnwanted(ReasonSearch search, Question question) =>
        search.Stores.At(question.At) is { Depot: GoodsStore store } depot && question.Good is DefinitionId good && search.Match.Definitions.GetGood(good).IsWaste
            ? Refuses(search, depot, store, search.Stores.IndexOf(good), StandstillWeight.Stuck)
            : null;

    /// <summary>The factories still run, but the next heap of waste has nowhere to go.</summary>
    private static Answer? DepotRefusesWaste(ReasonSearch search, Question question)
    {
        if (!search.IsFirst || search.BuildingAt(question.At) is not { IsOperational: true } || search.Stores.At(question.At) is not { Depot: GoodsStore store } depot)
        {
            return null;
        }

        int most = -1;
        for (int good = 0; good < search.Stores.Goods.Count; good++)
        {
            bool isMore = store.LimitOf(good) > 0 && store.Held(good) > (most < 0 ? 0 : store.Held(most));
            most = isMore ? good : most;
        }

        return most < 0 ? null : Refuses(search, depot, store, most, StandstillWeight.Mild);
    }

    private static Answer? Refuses(ReasonSearch search, BuildingStores depot, GoodsStore store, int good, StandstillWeight weight) =>
        store.TotalLimited() >= store.LimitOf(good) && !search.Stores.HasHeapFor(depot.Building, good)
            ? new Answer(
                new ReasonStep(ReasonKind.WasteUnwanted, depot.Building) { Good = search.Stores.Goods[good], Amount = store.TotalLimited(), OutOf = store.LimitOf(good) },
                Weight: weight)
            : null;

    /// <summary>Its player wants it to work with Tools, and it does without. Behind another building that is no reason to name.</summary>
    private static Answer? NoTools(ReasonSearch search, Question question) =>
        search.IsFirst && search.BuildingAt(question.At) is { IsOperational: true, Works: { UsesTools: true, ToolBatches: 0, HasToolsNow: false } } building
            && search.Match.Mode.Workshops?.Tools is DefinitionId tools && search.Stores.At(building.Id)?.InTray is GoodsStore tray
            && search.Stores.IndexOf(tools) is int good && tray.Held(good) + tray.Coming(good) == 0
            ? new Answer(new ReasonStep(ReasonKind.NoTools, building.Id) { Good = tools }, Weight: StandstillWeight.Mild)
            : null;
}

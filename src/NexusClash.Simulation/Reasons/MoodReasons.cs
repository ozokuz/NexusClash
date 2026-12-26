using System.Collections.Generic;
using System.Collections.Immutable;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.People;
using NexusClash.Simulation.Units;

namespace NexusClash.Simulation.Reasons;

/// <summary>What a low mood stops, and what a shelf lacks that keeps a mood up.</summary>
internal static class MoodReasons
{
    /// <summary>Before anybody asks for a crew: the people are there, but in no hurry.</summary>
    public static ImmutableArray<ReasonRule> Rules { get; } = [new(QuestionKind.StandsStill, CrewStartsLate), new(QuestionKind.StandsStill, RowIsEmpty)];

    private static Answer? CrewStartsLate(ReasonSearch search, Question question)
    {
        if (search.BuildingAt(question.At) is not { IsOperational: true } building || search.Match.MoodOf(building.Side) is not { TicksLate: > 0 } mood || !WorkReasons.HasWork(search, building))
        {
            return null;
        }

        bool isAnybodyLate = false;
        foreach (UnitState unit in search.Match.UnitsInsideOf(building.Id))
        {
            isAnybodyLate |= search.Match.CrewMemberOf(building, unit.Definition) != null && search.Match.StartsLate(unit);
        }

        return isAnybodyLate
            ? new Answer(new ReasonStep(ReasonKind.CrewStartsLate, building.Id) { Amount = (int)SimMath.Ceiling(TickRate.SecondsOf(mood.TicksLate)) }, Weight: StandstillWeight.Passing)
            : null;
    }

    /// <summary>A row of a Commons with nothing on it. It does no harm before people had something from it, but its player wants it filled.</summary>
    private static Answer? RowIsEmpty(ReasonSearch search, Question question)
    {
        if (search.BuildingAt(question.At) is not { IsOperational: true } building || search.Match.CommonsOf(building) is not CommonsState commons
            || search.Match.FactionOf(building.Side).Mood is not MoodRecord rules)
        {
            return null;
        }

        List<GoodAmount> missing = [];
        foreach (ShelfRow row in commons.Rows)
        {
            DefinitionId good = rules.Comforts[row.Comfort].Good;
            if (row.TicksLeft == 0 && search.Stores.At(building.Id)?.InTray is GoodsStore tray && tray.Held(search.Stores.IndexOf(good)) == 0)
            {
                missing.Add(new GoodAmount(good, 1));
            }
        }

        return WorkReasons.Lacking(search, building, [.. missing]);
    }
}

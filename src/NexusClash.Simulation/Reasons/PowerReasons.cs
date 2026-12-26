using System.Collections.Immutable;
using System.Linq;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Power;
using NexusClash.Simulation.Production;

namespace NexusClash.Simulation.Reasons;

/// <summary>Why a building has no power, or too little, and what is wrong with the Generator that should make it. That one lacks fuel is no matter of its own: it lacks a Good like any other factory.</summary>
internal static class PowerReasons
{
    /// <summary>Before anybody asks for its crew: a building of a Faction that needs power has none.</summary>
    public static ImmutableArray<ReasonRule> Rules { get; } =
    [
        new(QuestionKind.StandsStill, NoPower),
        new(QuestionKind.StandsStill, NeedsColdStart),
        new(QuestionKind.Unpowered, SwitchedOff),
        new(QuestionKind.Unpowered, NoPylonNear),
        new(QuestionKind.Unpowered, CircuitIsOff),
        new(QuestionKind.Unpowered, GeneratorStopped),
        new(QuestionKind.Unpowered, CutFromGenerator),
        new(QuestionKind.Unpowered, NoGenerator),
    ];

    /// <summary>After all others, as such a building does work.</summary>
    public static ImmutableArray<ReasonRule> LastRules { get; } =
    [
        new(QuestionKind.StandsStill, Brownout),
        new(QuestionKind.StandsStill, FeedsNothing),
    ];

    private static Answer? NoPower(ReasonSearch search, Question question) =>
        search.BuildingAt(question.At) is { IsOperational: true } building && search.Match.StandsWithoutPower(building) && WorkReasons.HasWork(search, building)
            ? new Answer(new ReasonStep(ReasonKind.NoPower, building.Id), new Question(QuestionKind.Unpowered, building.Id))
            : null;

    private static PowerIsland? IslandOf(ReasonSearch search, EntityId building) => search.Match.PowerNetworkOf(search.Side).IslandOf(building);

    /// <summary>All of it is off by the player's own hand. While a Storm would burn out what runs, that passes.</summary>
    private static Answer? SwitchedOff(ReasonSearch search, Question question) =>
        !search.Match.IsSwitchedOff(search.Side) ? null
            : search.Match.IsOverloading ? new Answer(new ReasonStep(ReasonKind.SwitchedOff, question.At), Weight: StandstillWeight.Passing)
            : new Answer(new ReasonStep(ReasonKind.SwitchedOff, question.At)) { Helps = [MatchOrder.SwitchPower(search.Side, on: true)] };

    private static Answer? NoPylonNear(ReasonSearch search, Question question) =>
        IslandOf(search, question.At) == null ? new Answer(new ReasonStep(ReasonKind.NoPylonNear, question.At)) : null;

    /// <summary>There is power, but the circuits before its own take all of it.</summary>
    private static Answer? CircuitIsOff(ReasonSearch search, Question question)
    {
        if (search.BuildingAt(question.At) is not BuildingState building || IslandOf(search, question.At) is not PowerIsland island)
        {
            return null;
        }

        PowerBalance balance = search.Match.BalanceOf(island);
        if (balance.Made + balance.Stored <= 0)
        {
            return null;
        }

        return new Answer(new ReasonStep(ReasonKind.CircuitIsOff, building.Id) { Amount = (int)building.Power.Circuit })
        {
            Helps = [building.Power.Circuit == PowerCircuit.Vital ? null : MatchOrder.SetCircuit(search.Side, building.Id, PowerCircuit.Vital)],
        };
    }

    private static Answer? GeneratorStopped(ReasonSearch search, Question question)
    {
        BuildingState? stopped = IslandOf(search, question.At)?.Makers.Select(maker => maker.Building).FirstOrDefault(maker => !maker.IsUnderConstruction);
        return stopped == null
            ? null
            : new Answer(new ReasonStep(ReasonKind.GeneratorStopped, stopped.Id), new Question(QuestionKind.StandsStill, stopped.Id));
    }

    private static Answer? CutFromGenerator(ReasonSearch search, Question question)
    {
        BuildingState? running = search.Match.PowerNetworkOf(search.Side).Islands.SelectMany(island => island.Makers).Select(maker => maker.Building).FirstOrDefault(search.Match.MakesPower);
        return running == null ? null : new Answer(new ReasonStep(ReasonKind.CutFromGenerator, question.At) { Other = running.Id });
    }

    private static Answer? NoGenerator(ReasonSearch search, Question question) => new Answer(new ReasonStep(ReasonKind.NoGenerator, question.At));

    private static Answer? NeedsColdStart(ReasonSearch search, Question question)
    {
        if (search.BuildingAt(question.At) is not { IsOperational: true, Power.IsCold: true, AutomaticFactory: { IsPaused: false, Block: ProductionBlock.FireOut } } generator
            || search.Match.Mode.Power is not PowerRecord rules)
        {
            return null;
        }

        int wanted = rules.WheelWorkers;
        int coming = search.Match.CountAtWheel(generator, withComing: true);
        ReasonStep step = new(ReasonKind.NeedsColdStart, generator.Id) { Amount = coming, OutOf = wanted };
        if (coming >= wanted)
        {
            return new Answer(step, Weight: StandstillWeight.Passing);
        }

        System.Collections.Generic.List<EntityId> workers = [];
        while (workers.Count < wanted - coming)
        {
            EntityId next = search.NearestIdle(generator.Position, unit => unit.Builder != null && ReasonSearch.IsWorker(unit) && !workers.Contains(unit.Id));
            if (next.IsNone)
            {
                return new Answer(step, new Question(QuestionKind.NobodyComes, generator.Id));
            }

            workers.Add(next);
        }

        return new Answer(step) { Helps = [MatchOrder.ForUnits(MatchOrderKind.StartGenerator, search.Side, workers, generator.Id)] };
    }

    /// <summary>It works, but slowly. Behind another building that is no reason to name.</summary>
    private static Answer? Brownout(ReasonSearch search, Question question) =>
        search.IsFirst && search.BuildingAt(question.At) is { IsOperational: true, Power.Share: > 0 and < PowerState.Full } building
            && search.Match.NeedsPower(building) && search.Match.PowerWantedBy(building) > 0
            ? new Answer(
                new ReasonStep(ReasonKind.Brownout, building.Id) { Amount = SimMath.Max(1, building.Power.Share * 100 / PowerState.Full), OutOf = (int)building.Power.Circuit },
                Weight: StandstillWeight.Mild)
            : null;

    private static Answer? FeedsNothing(ReasonSearch search, Question question) =>
        search.IsFirst && search.BuildingAt(question.At) is { Power.IsLit: true } generator && IslandOf(search, generator.Id) == null
            ? new Answer(new ReasonStep(ReasonKind.NoPylonNear, generator.Id), Weight: StandstillWeight.Mild)
            : null;
}

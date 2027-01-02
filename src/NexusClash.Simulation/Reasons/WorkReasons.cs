using System.Collections.Generic;
using System.Collections.Immutable;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Combat;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Production;
using NexusClash.Simulation.Units;

namespace NexusClash.Simulation.Reasons;

/// <summary>Why a building does no work now: what it lacks itself, before anybody asks where that is.</summary>
internal static class WorkReasons
{
    public static ImmutableArray<ReasonRule> Rules { get; } =
    [
        new(QuestionKind.StandsStill, SiteLacksGood),
        new(QuestionKind.StandsStill, NobodyBuilds),
        new(QuestionKind.StandsStill, Broken),
        new(QuestionKind.StandsStill, UnderPiece),
        new(QuestionKind.StandsStill, UnderClosedGround),
        new(QuestionKind.StandsStill, NotReady),
        new(QuestionKind.StandsStill, Paused),
        .. KnowHowReasons.Rules,
        .. PowerReasons.Rules,
        .. WorkshopReasons.Rules,
        .. MoodReasons.Rules,
        new(QuestionKind.StandsStill, NoCrew),
        .. StudyReasons.Rules,
        new(QuestionKind.StandsStill, OutTrayFull),
        new(QuestionKind.StandsStill, UnitCapReached),
        new(QuestionKind.StandsStill, LacksGood),
        new(QuestionKind.StandsStill, NobodyGathers),
        .. BatteryReasons.Rules,
        new(QuestionKind.NobodyComes, NobodyIdle),
    ];

    private static Answer? SiteLacksGood(ReasonSearch search, Question question)
    {
        if (search.BuildingAt(question.At) is not { IsUnderConstruction: true, IsDeconstructing: false } site || search.Match.HasGoodsToBuild(site)
            || search.Stores.At(site.Id)?.Site is not GoodsStore brought)
        {
            return null;
        }

        List<GoodAmount> missing = [];
        foreach (GoodAmount amount in search.Match.BillOf(site))
        {
            missing.Add(new GoodAmount(amount.Good, amount.Amount - brought.Held(search.Stores.IndexOf(amount.Good))));
        }

        return Lacking(search, site, [.. missing]);
    }

    private static Answer? NobodyBuilds(ReasonSearch search, Question question)
    {
        if (search.BuildingAt(question.At) is not { IsUnderConstruction: true, IsDeconstructing: false, Builders.Count: 0 } site)
        {
            return null;
        }

        EntityId worker = search.NearestIdle(site.Position, unit => unit.Builder != null && ReasonSearch.IsWorker(unit));
        ReasonStep step = new(ReasonKind.NobodyBuilds, site.Id);
        return worker.IsNone
            ? new Answer(step, new Question(QuestionKind.NobodyComes, site.Id))
            : new Answer(step) { Helps = [MatchOrder.ForUnits(MatchOrderKind.Build, search.Side, [worker], site.Id)] };
    }

    private static Answer? Broken(ReasonSearch search, Question question) =>
        search.BuildingAt(question.At) is { Conditions.IsBroken: true, IsUnderConstruction: false }
            ? new Answer(new ReasonStep(ReasonKind.Broken, question.At), Weight: StandstillWeight.Mild)
            : null;

    private static Answer? UnderClosedGround(ReasonSearch search, Question question) =>
        search.BuildingAt(question.At) is { IsOnClosedGround: true } building ? new Answer(OfGround(search, building.Id, building.Position), Weight: StandstillWeight.Passing) : null;

    private static Answer? UnderPiece(ReasonSearch search, Question question)
    {
        if (search.BuildingAt(question.At) is not BuildingState building || search.Match.PieceOver(building) is not DepositState piece)
        {
            return null;
        }

        EntityId worker = search.NearestIdle(building.Position, ReasonSearch.IsWorker);
        return new Answer(new ReasonStep(ReasonKind.Buried, building.Id), Weight: StandstillWeight.Passing) { Helps = worker.IsNone ? [] : [MatchOrder.ForUnits(MatchOrderKind.Clear, search.Side, [worker], piece.Id)] };
    }

    /// <summary>The ground at <paramref name="place"/> is closed, and for how long.</summary>
    internal static ReasonStep OfGround(ReasonSearch search, EntityId id, Vector3 place) =>
        new(ReasonKind.GroundClosed, id) { Place = place, Amount = (int)SimMath.Ceiling(search.Match.SecondsUntilGroundOpens(place)) };

    /// <summary>It gets ready for another recipe or is being upgraded, which other icons over it say already.</summary>
    private static Answer? NotReady(ReasonSearch search, Question question)
    {
        if (search.BuildingAt(question.At) is not { IsOperational: true } building)
        {
            return null;
        }

        return building.AutomaticFactory is { IsSwitching: true } cycle
            ? new Answer(new ReasonStep(ReasonKind.SwitchesRecipe, building.Id) { Amount = (int)SimMath.Ceiling(cycle.SwitchSecondsLeft) }, Weight: StandstillWeight.Passing)
            : building.Works.IsClosed ? new Answer(new ReasonStep(ReasonKind.Closed, building.Id), Weight: StandstillWeight.Passing)
            : null;
    }

    private static Answer? Paused(ReasonSearch search, Question question)
    {
        BuildingState? building = search.BuildingAt(question.At);
        MatchOrderKind? resume = building switch
        {
            { IsOperational: true, AutomaticFactory.IsPaused: true } => MatchOrderKind.PauseAutomaticFactory,
            { IsOperational: true, ProductionBuilding: { IsPaused: true } queue } when queue.HasActiveBuild || queue.Waiting.Count > 0 => MatchOrderKind.PauseProductionBuilding,
            _ => null,
        };
        return resume is MatchOrderKind kind
            ? new Answer(new ReasonStep(ReasonKind.Paused, question.At), Weight: StandstillWeight.Mild) { Helps = [MatchOrder.ForBuilding(kind, search.Side, question.At)] }
            : null;
    }

    private static Answer? NoCrew(ReasonSearch search, Question question)
    {
        if (search.BuildingAt(question.At) is not { IsOperational: true } building || search.Match.WorkSpeedOf(building) > 0f || !HasWork(search, building))
        {
            return null;
        }

        if (building.Conditions.WorkFactor <= 0f)
        {
            return new Answer(new ReasonStep(ReasonKind.Rests, building.Id), Weight: StandstillWeight.Mild);
        }

        int coming = search.Match.CountGoingToCrew(building.Id);
        ReasonStep step = new(ReasonKind.NoCrew, building.Id) { Amount = coming };
        if (coming > 0)
        {
            return new Answer(step, Weight: StandstillWeight.Passing);
        }

        EntityId member = search.NearestIdle(building.Position, unit => search.Match.CrewMemberOf(building, unit.Definition) != null);
        return member.IsNone
            ? new Answer(step, new Question(QuestionKind.NobodyComes, building.Id))
            : new Answer(step) { Helps = [MatchOrder.ForUnits(MatchOrderKind.Crew, search.Side, [member], building.Id)] };
    }

    /// <summary>A crew has something to do in a factory with a recipe, in a Turret, where a technology is studied and in a Production building with something in its queue; a Charging Station is to be ready at any time.</summary>
    internal static bool HasWork(ReasonSearch search, BuildingState building) =>
        building.AutomaticFactory != null ? search.Match.ActiveRecipeOf(building) != null
            : building.ProductionBuilding is ProductionBuildingState queue ? queue.HasActiveBuild || queue.Waiting.Count > 0
            : building.Turret != null || search.Match.IsCharger(building) || search.Match.IsLearningAt(building);

    private static Answer? OutTrayFull(ReasonSearch search, Question question)
    {
        if (search.BuildingAt(question.At) is not { IsOperational: true } building || search.Stores.At(building.Id)?.OutTray is not GoodsStore tray)
        {
            return null;
        }

        GoodAmounts batch = search.Match.Definitions.GetBuilding(building.Definition).StationGood is DefinitionId gathered ? [new GoodAmount(gathered, 1)]
            : building.AutomaticFactory is { IsProducing: false } && search.Match.ActiveRecipeOf(building) is FactoryRecipeRecord recipe ? search.Match.OutputsOf(building, recipe)
            : [];
        foreach (GoodAmount output in batch)
        {
            int good = search.Stores.IndexOf(output.Good);
            if (tray.RoomFor(good) < output.Amount && tray.Held(good) > 0)
            {
                EntityId depot = search.Stores.CircleOf(building.Id)?.Depot.Building ?? EntityId.None;
                return new Answer(
                    new ReasonStep(ReasonKind.OutTrayFull, building.Id) { Good = output.Good, Amount = tray.Held(good) },
                    new Question(QuestionKind.NotCarried, depot, output.Good, building.Id));
            }
        }

        return null;
    }

    private static Answer? UnitCapReached(ReasonSearch search, Question question) =>
        search.BuildingAt(question.At) is { IsOperational: true, ProductionBuilding: { HasActiveBuild: false, Block: ProductionBlock.UnitCap, Waiting.Count: > 0 } }
            ? new Answer(new ReasonStep(ReasonKind.UnitCapReached, question.At), Weight: StandstillWeight.Mild)
            : null;

    private static Answer? LacksGood(ReasonSearch search, Question question)
    {
        if (search.BuildingAt(question.At) is not { IsOperational: true } building)
        {
            return null;
        }

        GoodAmounts missing = building switch
        {
            { AutomaticFactory: { IsProducing: false, Block: ProductionBlock.MissingGoods } cycle } => cycle.Missing,
            { ProductionBuilding: { HasActiveBuild: false, Block: ProductionBlock.MissingGoods, Waiting.Count: > 0 } queue } => queue.Missing,
            _ when search.Match.IsOutOfAir(building) => [new GoodAmount(search.Match.Definitions.GetBuilding(building.Definition).AirSupply!.Good, 1)],
            _ when search.Match.IsStudyBuilding(building) => search.Match.GoodsStudyWaitsFor(building),
            _ when search.Match.Fleet?.YardOf(building.Id) is { IsBuilding: false, Wanted: > 0 } => LackingForCart(search, building),
            { Turret: TurretState } when EmptyTurretsGood(search, building) is DefinitionId shot => [new GoodAmount(shot, 1)],
            _ => [],
        };
        return Lacking(search, building, missing);
    }

    /// <summary>What the In-tray of a Cart Yard still lacks for the next Cart.</summary>
    private static GoodAmounts LackingForCart(ReasonSearch search, BuildingState yard)
    {
        List<GoodAmount> missing = [];
        foreach (GoodAmount price in search.Match.Mode.Carts!.Price)
        {
            int held = search.Stores.At(yard.Id)?.InTray?.Held(search.Stores.IndexOf(price.Good)) ?? 0;
            if (held < price.Amount)
            {
                missing.Add(price with { Amount = price.Amount - held });
            }
        }

        return [.. missing];
    }

    /// <summary>What a Turret with nothing left to fire fires; null for one that can still shoot or loads another way.</summary>
    private static DefinitionId? EmptyTurretsGood(ReasonSearch search, BuildingState turret) =>
        search.Match.Definitions.GetBuilding(turret.Definition) is { WeaponGood: DefinitionId good, Magazine: <= 0 }
            && search.Stores.At(turret.Id)?.InTray is GoodsStore tray && tray.Held(search.Stores.IndexOf(good)) == 0 ? good : null;

    /// <summary>Names one of the <paramref name="missing"/> Goods: the first that nobody brings, else the first.</summary>
    internal static Answer? Lacking(ReasonSearch search, BuildingState building, GoodAmounts missing, ReasonKind kind = ReasonKind.LacksGood)
    {
        GoodAmount? worst = null;
        BuildingStores? at = search.Stores.At(building.Id);
        foreach (GoodAmount amount in missing)
        {
            if (amount.Amount > 0 && at?.Taker?.Coming(search.Stores.IndexOf(amount.Good)) is null or 0)
            {
                worst = amount;
                break;
            }

            worst ??= amount.Amount > 0 ? amount : null;
        }

        return worst is GoodAmount lacks
            ? new Answer(
                new ReasonStep(kind, building.Id) { Good = lacks.Good, Amount = lacks.Amount },
                new Question(QuestionKind.Lacks, building.Id, lacks.Good))
            : null;
    }

    private static Answer? NobodyGathers(ReasonSearch search, Question question)
    {
        if (search.BuildingAt(question.At) is not { IsOperational: true } station
            || search.Match.Definitions.GetBuilding(station.Definition) is not { StationGood: DefinitionId good } record || HasGatherers(search, station.Id))
        {
            return null;
        }

        // A Station that has done its work may stand there; behind a building that needs its Good it matters.
        StandstillWeight weight = search.IsFirst ? StandstillWeight.Mild : StandstillWeight.Stuck;
        if (!record.GathersAroundDeposits && SupplyReasons.NearestKnownDeposit(search, station.Position, good).IsNone)
        {
            return new Answer(new ReasonStep(ReasonKind.NoDepositLeft, station.Id) { Good = good }, Weight: weight);
        }

        EntityId worker = search.NearestIdle(station.Position, ReasonSearch.IsWorker);
        ReasonStep step = new(ReasonKind.NobodyGathers, station.Id) { Good = good };
        return worker.IsNone
            ? new Answer(step, search.IsFirst ? null : new Question(QuestionKind.NobodyComes, station.Id), weight)
            : new Answer(step, Weight: weight) { Helps = [MatchOrder.ForUnits(MatchOrderKind.AssignWorker, search.Side, [worker], station.Id)] };
    }

    private static bool HasGatherers(ReasonSearch search, EntityId station)
    {
        foreach (UnitState unit in search.Match.Units)
        {
            if (unit.Gathering is { IsOnLoopingOrder: true } job && (job.Station == station || job.StationAfterUnload == station))
            {
                return true;
            }
        }

        return false;
    }

    private static Answer? NobodyIdle(ReasonSearch search, Question question) => new Answer(new ReasonStep(ReasonKind.NobodyIdle, question.At));
}

using System.Collections.Generic;
using System.Linq;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Research;

namespace NexusClash.Simulation.Matches;

/// <summary>
/// Research, in a Match mode that has it (<see cref="ResearchRecord"/>). The crew of a building with a <see cref="StudyRecord"/> turns its time into Knowledge of one technology, whose
/// Goods are used up when it is finished. A Side has one queue for all its buildings. What a technology does is asked for wherever a Patent's effects are
/// (Match.SideCards.cs), and what it opens in <see cref="BuildRights"/>. In any other mode none of this does anything.
/// </summary>
public sealed partial class Match
{
    /// <summary>One for each Seat; null in a mode without research.</summary>
    private readonly SideResearch[]? _research;

    private SideResearch[]? CreateResearch() => Mode.Research == null ? null : [.. _sides.Select(side => new SideResearch(RightsOf(side).Research!))];

    internal SideResearch? ResearchOf(SideId side) => side == SideId.Neutral ? null : _research?[(int)side];

    /// <summary>What the technologies <paramref name="side"/> knows do.</summary>
    private CardEffect[] LearnedBy(SideId side) => ResearchOf(side)?.Effects ?? [];

    /// <summary>The technologies <paramref name="side"/> has to do with in this match: those that could do something for its Faction, in this world, on this Map.</summary>
    internal TechnologySet ShownTo(SideId side)
    {
        if (ResearchOf(side) is not SideResearch research)
        {
            return default;
        }

        MatchFacts facts = FactsFor([FactionOf(side)]);
        int key = (facts.HasDepositsThatRunOut ? 1 : 0) | (facts.HasLandings ? 2 : 0) | (facts.HasShocks ? 4 : 0);
        if (research.Shown is not { } shown || shown.Facts != key)
        {
            research.Shown = shown = (key, research.Tree.UsefulIn(facts));
        }

        return shown.Shown;
    }

    /// <summary>The Knowledge <paramref name="side"/> needs of <paramref name="technology"/>. Whatever makes one cheaper for a Side is in its <see cref="SideResearch"/>.</summary>
    internal float KnowledgeFor(SideId side, int technology) => ResearchOf(side)!.PriceOf(technology);

    /// <summary>Lets <paramref name="side"/> know <paramref name="technologies"/> at once, without anybody hearing of it: how a test, a Scenario or a screenshot stages a colony.</summary>
    public void StageTechnologies(SideId side, params IReadOnlyList<DefinitionId> technologies)
    {
        SideResearch research = ResearchOf(side) ?? throw new System.InvalidOperationException("The Match mode has no research.");
        foreach (DefinitionId technology in technologies)
        {
            Learn(side, research, research.Tree.NumberOf(technology) ?? throw new System.ArgumentException($"{side} has no technology \"{technology}\".", nameof(technologies)));
        }
    }

    /// <summary>Gives the crew of <paramref name="building"/> <paramref name="knowledge"/> of what it studies at once: how a test or a screenshot stages a colony.</summary>
    public void StageKnowledge(EntityId building, float knowledge)
    {
        Study study = ResearchOf(_buildingsById[building].Side)?.OpenAt(building) ?? throw new System.InvalidOperationException($"Nobody studies anything in {building}.");
        study.Knowledge = knowledge;
    }

    /// <summary>What the crew of <paramref name="building"/> studies; null for nothing, and for a building nobody studies in.</summary>
    internal Study? StudyAt(BuildingState building) => ResearchOf(building.Side)?.OpenAt(building.Id);

    internal bool IsStudyBuilding(BuildingState building) => _research != null && Definitions.GetBuilding(building.Definition).Study != null;

    /// <summary>The Goods that what is studied in <paramref name="building"/> will use up.</summary>
    private GoodAmounts GoodsStudiedAt(BuildingState building) => StudyAt(building) is Study study ? ResearchOf(building.Side)!.Tree[study.Technology].Goods : [];

    /// <summary>What <paramref name="building"/> still needs brought to finish what is studied there; empty before all the Knowledge is there.</summary>
    internal GoodAmounts GoodsStudyWaitsFor(BuildingState building)
    {
        if (StudyAt(building) is not Study study || study.Knowledge < KnowledgeFor(building.Side, study.Technology) || _stores?.At(building.Id)?.InTray is not GoodsStore tray)
        {
            return [];
        }

        return [.. GoodsStudiedAt(building).Select(due => due with { Amount = due.Amount - tray.Usable(_stores.IndexOf(due.Good)) }).Where(due => due.Amount > 0)];
    }

    /// <summary>Once a second, everybody who studies gets a second further, and whoever has nothing to study takes the next of the queue.</summary>
    private void TickStudies()
    {
        if (_research == null || _tick % TickRate.TicksPerSecond != 0)
        {
            return;
        }

        LookForDeeds();
        TickPapers();
        foreach (BuildingState building in _buildings)
        {
            if (Definitions.GetBuilding(building.Definition).Study is not StudyRecord place || !building.IsStanding || ResearchOf(building.Side) is not SideResearch research
                || (research.OpenAt(building.Id) ?? OpenNext(research, building)) is not Study study)
            {
                continue;
            }

            float speed = StudySpeedOf(building, research, study.Technology);
            if (speed <= 0f || research.CopyAt(building.Id) != null)
            {
                continue;
            }

            float due = KnowledgeFor(building.Side, study.Technology);
            study.Knowledge = SimMath.Min(due, study.Knowledge + (place.KnowledgePerMinute * speed / 60f));
            if (study.Knowledge >= due && UseGoodsStudied(building))
            {
                Finish(building, research, study.Technology);
            }
        }
    }

    /// <summary>How fast the crew of <paramref name="building"/> gets on with <paramref name="technology"/>, as a share of the usual: faster with what is old to its Side.</summary>
    internal float StudySpeedOf(BuildingState building, SideResearch research, int technology) =>
        WorkSpeedOf(building) * (IsOldTo(building.Side, research, technology) ? Mode.Research!.OldSpeedPerMille / 1000f : 1f);

    /// <summary>True for a technology so many Tiers below <paramref name="side"/> that everybody has heard of it by now.</summary>
    private bool IsOldTo(SideId side, SideResearch research, int technology) =>
        Mode.Research!.OldAfterTiers is > 0 and int tiers && ProgressOf(side).Tier - research.Tree[technology].Tier >= tiers;

    private bool UseGoodsStudied(BuildingState building) =>
        GoodsStudiedAt(building) is not { IsEmpty: false } due || Goods.TryCharge(building.Side, new GoodsContext(building.Id, building.Position) { Reach = GoodsReach.InTray }, due);

    private void Finish(BuildingState building, SideResearch research, int technology)
    {
        Learn(building.Side, research, technology);
        _tickEvents.Add(new TechnologyFinished(_tick, building.Side, building.Position, research.Tree[technology].Id, research.Tree[technology].Branch, research.Tree[technology].Tier, research.Tree.Announced.Contains(technology)));
        OpenNext(research, building);
        SizeTrays(building);
    }

    /// <summary>The one place where a Side comes to know a technology. An effect that has to do something at that moment does it here.</summary>
    private void Learn(SideId side, SideResearch research, int technology)
    {
        research.Learn(technology);
        CloseOtherWay(side, research, technology);
        if (research.Tree.Announced.Contains(technology))
        {
            research.Heard = research.Heard.With(technology);
        }

        SendIdleWorkersBack(side);
        SizeStudies(side);
    }

    /// <summary>The crew of <paramref name="building"/>, which studies nothing, begins with the first of the queue that it may; null when there is none.</summary>
    private Study? OpenNext(SideResearch research, BuildingState building)
    {
        foreach (int technology in research.Queue)
        {
            if (CheckStudy(building.Side, research, technology) == Orders.OrderRejection.None)
            {
                return Open(research, building, technology);
            }
        }

        return null;
    }

    /// <summary>The crew of <paramref name="building"/> studies <paramref name="technology"/> from now on, going on from what its Side has of it, wherever that lay.</summary>
    private Study Open(SideResearch research, BuildingState building, int technology)
    {
        research.Queue.Remove(technology);
        if (research.StudyOf(technology) is not Study study)
        {
            study = new Study { Technology = technology };
            research.Studies.Add(study);
            CloseOtherWay(building.Side, research, technology);
        }

        BuildingState? before = study.IsOpen && study.Building != building.Id ? _buildingsById.GetValueOrDefault(study.Building) : null;
        study.Building = building.Id;
        study.IsOpen = true;
        SizeTrays(building);
        if (before != null)
        {
            SizeTrays(before);
        }

        if (research.Tree.Announced.Contains(technology) && !research.Heard.Contains(technology))
        {
            research.Heard = research.Heard.With(technology);
            _tickEvents.Add(new StudyBegan(_tick, building.Side, building.Position, research.Tree[technology].Id));
        }

        return study;
    }

    /// <summary>The first step on one way of a fork closes the other for good, and with it all that needs that one, also when what was begun is lost again.</summary>
    private void CloseOtherWay(SideId side, SideResearch research, int technology)
    {
        if (research.Tree.OtherWayOf(technology) is int other && !research.Closed.Contains(other) && ShownTo(side).Contains(other))
        {
            research.Close(other);
            SizeStudies(side);
        }
    }

    /// <summary>What <paramref name="side"/> can never learn any more.</summary>
    internal TechnologySet OutOfReachOf(SideId side) =>
        ResearchOf(side) is SideResearch { Closed.IsEmpty: false } research ? research.Tree.OutOfReach(research.Closed, ShownTo(side)) : default;

    /// <summary>The crew of <paramref name="building"/> stops, and what it has learned stays there. With <paramref name="queued"/> its Side comes back to it first of all.</summary>
    private void CloseStudy(SideResearch research, BuildingState building, bool queued)
    {
        if (research.OpenAt(building.Id) is Study study)
        {
            study.IsOpen = false;
            if (queued)
            {
                research.Queue.Insert(0, study.Technology);
            }

            SizeTrays(building);
        }
    }

    /// <summary>
    /// <paramref name="building"/> leaves its Side. What was begun there is lost when it was destroyed or <paramref name="isTaken"/>, and else its Side keeps it until somebody goes on with it elsewhere. What a
    /// Side knows is never lost. Whatever was being studied goes to the front of the queue.
    /// </summary>
    private void LeaveStudies(BuildingState building, bool isTaken)
    {
        ResearchOf(building.Side)?.Copies.RemoveAll(copy => copy.Building == building.Id);
        if (ResearchOf(building.Side) is not SideResearch research || !research.Studies.Exists(study => study.Building == building.Id))
        {
            return;
        }

        CloseStudy(research, building, queued: true);
        if (!building.IsDestroyed && !isTaken)
        {
            foreach (Study study in research.Studies)
            {
                study.Building = study.Building == building.Id ? EntityId.None : study.Building;
            }

            return;
        }

        List<Study> gone = research.Studies.FindAll(study => study.Building == building.Id);
        int lost = research.Studies.RemoveAll(study => study.Building == building.Id);
        foreach (Study study in gone)
        {
            research.PriceAnew(study.Technology, Mode.Research!);
        }

        if (!IsDefeated(building.Side))
        {
            _tickEvents.Add(new StudiesLost(_tick, building.Side, building.Position, lost));
        }
    }

    private void WalkResearch(IStateWalker walker)
    {
        foreach (SideResearch research in _research ?? [])
        {
            research.Walk(walker);
        }

        WalkLoads(walker);
    }
}

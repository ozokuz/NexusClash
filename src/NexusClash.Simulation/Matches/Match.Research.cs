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

        int key = (HasDepositsThatRunOut ? 1 : 0) | (_landings.Count > 0 ? 2 : 0) | (HasShocks ? 4 : 0) | (HasSettlements ? 8 : 0);
        if (research.Shown is not { } shown || shown.Facts != key)
        {
            research.Shown = shown = (key, research.Tree.UsefulIn(FactsFor([FactionOf(side)])));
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
        Study study = StudiesAt(_buildingsById[building]).FirstOrDefault() ?? throw new System.InvalidOperationException($"Nobody studies anything in {building}.");
        study.Knowledge = knowledge;
    }

    /// <summary>What the crew of <paramref name="building"/> studies; empty for nothing, and for a building nobody studies in.</summary>
    internal IReadOnlyList<Study> StudiesAt(BuildingState building) => ResearchOf(building.Side)?.OpenAt(building.Id) ?? [];

    internal bool IsStudyBuilding(BuildingState building) => _research != null && Definitions.GetBuilding(building.Definition).Study != null;

    /// <summary>The Goods that what is studied in <paramref name="building"/> will use up.</summary>
    private IEnumerable<GoodAmount> GoodsStudiedAt(BuildingState building) => StudiesAt(building).SelectMany(study => ResearchOf(building.Side)!.Tree[study.Technology].Goods);

    /// <summary>What <paramref name="building"/> still needs brought to finish what is studied there, or to go on with its tests; empty before all the Knowledge is there.</summary>
    internal GoodAmounts GoodsStudyWaitsFor(BuildingState building)
    {
        if (_stores?.At(building.Id)?.InTray is not GoodsStore tray)
        {
            return [];
        }

        GoodAmounts due = [.. StudiesAt(building).Where(study => !NeedsKnowledge(building.Side, study)).SelectMany(study => ResearchOf(building.Side)!.Tree[study.Technology].Goods), .. GoodsTestWaitsFor(building)];
        return [.. due.Select(each => each with { Amount = each.Amount - tray.Usable(_stores.IndexOf(each.Good)) }).Where(each => each.Amount > 0)];
    }

    /// <summary>Once a second, everybody who studies gets a second further, and whoever has nothing to study takes the next of the queue.</summary>
    private void TickStudies()
    {
        if (_research == null)
        {
            return;
        }

        TickEars();
        LookForDeeds();
        if (_tick % TickRate.TicksPerSecond != 0)
        {
            return;
        }

        TickStrangePlaces();
        TickAssembly();
        TickPapers();
        foreach (BuildingState building in _buildings)
        {
            if (Definitions.GetBuilding(building.Definition) is { IsForLearning: true } record && building.IsStanding && ResearchOf(building.Side) is SideResearch research)
            {
                TickLearning(building, record, research);
            }
        }
    }

    private bool TryUseGoodsStudied(BuildingState building, SideResearch research, Study study) =>
        research.Tree[study.Technology].Goods is not { IsEmpty: false } due || Goods.TryCharge(building.Side, new GoodsContext(building.Id, building.Position) { Reach = GoodsReach.InTray }, due);

    private void Finish(BuildingState building, SideResearch research, int technology)
    {
        Learn(building.Side, research, technology);
        _tickEvents.Add(new TechnologyFinished(_tick, building.Side, building.Position, research.Tree[technology].Id, research.Tree[technology].Branch, research.Tree[technology].Tier, research.Tree.Announced.Contains(technology)));
        FillDesks(research, building);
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
        if (research.Tree[technology].Effects.Any(effect => effect is RescueWounded))
        {
            OpenRemedies(side);
        }
    }

    /// <summary>Whoever studies nothing in <paramref name="building"/> begins with the first of the queue that they may.</summary>
    private void FillDesks(SideResearch research, BuildingState building)
    {
        for (int free = DesksIn(building) - research.OpenAt(building.Id).Count; free > 0; free--)
        {
            int next = research.Queue.FindIndex(technology => CheckStudy(building.Side, research, technology) == Orders.OrderRejection.None);
            if (next < 0)
            {
                return;
            }

            Open(research, building, research.Queue[next]);
        }
    }

    /// <summary>The crew of <paramref name="building"/> studies <paramref name="technology"/> from now on, going on from what its Side has of it, wherever that lay.</summary>
    private void Open(SideResearch research, BuildingState building, int technology)
    {
        research.Queue.Remove(technology);
        if (research.StudyOf(technology) is not Study study)
        {
            study = new Study { Technology = technology };
            research.Studies.Add(study);
        }

        // A Side may have been told of a technology before it began with it.
        CloseOtherWay(building.Side, research, technology);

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
    }

    /// <summary>The first step on one way of a fork closes the other for good, and with it all that needs that one, also when what was begun is lost again.</summary>
    private void CloseOtherWay(SideId side, SideResearch research, int technology)
    {
        if (research.Tree.OtherWayOf(technology) is int other && !research.Closed.Contains(other) && ShownTo(side).Contains(other))
        {
            research.Close(other);
            TechnologySet never = OutOfReachOf(side);
            research.Studies.RemoveAll(study => never.Contains(study.Technology));
            SizeStudies(side);
        }
    }

    /// <summary>What <paramref name="side"/> can never learn any more.</summary>
    internal TechnologySet OutOfReachOf(SideId side) =>
        ResearchOf(side) is SideResearch { Closed.IsEmpty: false } research ? research.Tree.OutOfReach(research.Closed, ShownTo(side)) : default;

    /// <summary>The crew of <paramref name="building"/> stops with <paramref name="study"/>, and what it has learned stays there. With <paramref name="queued"/> its Side comes back to it first of all.</summary>
    private void CloseStudy(SideResearch research, BuildingState building, Study study, bool queued)
    {
        study.IsOpen = false;
        if (queued)
        {
            research.Queue.Insert(0, study.Technology);
        }

        SizeTrays(building);
    }

    /// <summary>
    /// <paramref name="building"/> leaves its Side. What was begun there is lost when it was destroyed or <paramref name="isTaken"/>, unless an Archive Vault has a copy, and else its Side keeps it until
    /// somebody goes on with it elsewhere. What a Side knows is never lost. Whatever was being studied goes to the front of the queue.
    /// </summary>
    private void LeaveStudies(BuildingState building, bool isTaken)
    {
        if (ResearchOf(building.Side) is not SideResearch research)
        {
            return;
        }

        research.Copies.RemoveAll(copy => copy.Building == building.Id);
        if (ArchiveOf(building.Side) == building)
        {
            research.LoseArchive();
        }

        List<Study> open = research.OpenAt(building.Id);
        for (int i = open.Count - 1; i >= 0; i--)
        {
            CloseStudy(research, building, open[i], queued: true);
        }

        bool isLost = building.IsDestroyed || isTaken;
        int lost = 0;
        int saved = 0;
        foreach (Study study in research.Studies.FindAll(study => study.Building == building.Id))
        {
            study.Building = EntityId.None;
            if (!isLost)
            {
                continue;
            }

            if (research.KeptOf(study.Technology) is > 0f and float kept)
            {
                study.Knowledge = SimMath.Min(study.Knowledge, kept);
                saved++;
                continue;
            }

            research.Studies.Remove(study);
            research.PriceAnew(study.Technology, Mode.Research!);
            lost++;
        }

        if (IsDefeated(building.Side))
        {
            return;
        }

        if (lost > 0)
        {
            _tickEvents.Add(new StudiesLost(_tick, building.Side, building.Position, lost));
        }

        if (saved > 0)
        {
            _tickEvents.Add(new KnowledgeGained(_tick, building.Side, building.Position, KnowledgeSource.SavedByCopy, null, saved));
        }
    }

    private void WalkResearch(IStateWalker walker)
    {
        foreach (SideResearch research in _research ?? [])
        {
            research.Walk(walker);
        }

        foreach (BuildingState building in _research == null ? [] : _buildings)
        {
            if (Definitions.GetBuilding(building.Definition).IsForLearning)
            {
                building.Learning.Walk(walker);
            }
        }

        WalkLoads(walker);

        WalkStrangePlaces(walker);
    }
}

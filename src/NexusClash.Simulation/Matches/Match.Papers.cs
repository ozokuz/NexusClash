using System.Collections.Generic;
using System.Linq;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Research;

namespace NexusClash.Simulation.Matches;

/// <summary>
/// Papers, which are Goods like any other once they are written (<see cref="MatchDefinitions.PaperOn"/>): those who study copy what their Side knows, or their notes on what it doesn't know yet.
/// Whoever has one brought to where it studies pays as much less for the technology as for Hearsay from one more Side.
/// </summary>
public sealed partial class Match
{
    private bool HasPapers => Mode.Research is { CopySeconds: > 0, Hearsay: not null };

    /// <summary>All that <paramref name="building"/> wants in its In-tray to learn from: what its technologies use up, papers, samples, what it tests and what keeps its crew awake; and all that an Archive Vault keeps a copy of.</summary>
    private List<GoodAmount> GoodsToLearnFrom(BuildingState building)
    {
        List<GoodAmount> wanted = [];
        if (IsStudyBuilding(building))
        {
            wanted.AddRange(GoodsStudiedAt(building));
            wanted.AddRange(PapersToRead(building.Side));
            wanted.AddRange(GoodsToTest(building));
            if (SamplesWantedAt(building) is > 0 and int samples)
            {
                wanted.Add(new GoodAmount(Mode.Research!.Samples!.Good, samples));
            }

            if (GreatNow(building) != null && StudiesAt(building).Count > 0)
            {
                wanted.AddRange(ComfortsLikedAt(building).Select(comfort => new GoodAmount(comfort.Good, 1)));
            }
        }
        else if (HasPapers && Definitions.GetBuilding(building.Definition).Archive != null)
        {
            wanted.AddRange(CopiesWantedAt(building));
        }

        return wanted;
    }

    /// <summary>One of each paper that <paramref name="side"/> would learn from.</summary>
    private IEnumerable<GoodAmount> PapersToRead(SideId side)
    {
        SideResearch research = ResearchOf(side)!;
        TechnologySet open = ReadableBy(side, research);
        for (int number = 0; number < research.Tree.Technologies.Count; number++)
        {
            if (open.Contains(number))
            {
                yield return new GoodAmount(MatchDefinitions.PaperOn(research.Tree[number].Id), 1);
            }
        }
    }

    /// <summary>The technologies <paramref name="side"/> would learn something of from a paper: those it could have Hearsay of. It learns from one paper on each, and from none it may have written itself.</summary>
    internal TechnologySet ReadableBy(SideId side, SideResearch research)
    {
        if (!HasPapers)
        {
            return default;
        }

        TechnologySet open = OpenToHearsay(side, research, Mode.Research!.Hearsay!).Except(research.Written);
        for (int number = 0; number < research.Tree.Technologies.Count; number++)
        {
            open = research.HasHeardFrom(number, side) ? open.Without(number) : open;
        }

        return open;
    }

    /// <summary>What every building of <paramref name="side"/> where it learns wants brought, worked out anew.</summary>
    private void SizeStudies(SideId side)
    {
        foreach (BuildingState building in _buildings)
        {
            if (building.Side == side && building.IsStanding && Definitions.GetBuilding(building.Definition).IsForLearning)
            {
                SizeTrays(building);
            }
        }
    }

    private OrderRejection SubmitLearningOrder(SideId issuer, MatchOrder order)
    {
        if (ResearchOf(issuer) is not SideResearch research)
        {
            return OrderRejection.InvalidOrder;
        }

        if (order.Kind == MatchOrderKind.CopyPaper)
        {
            OrderRejection rejection = CheckStudyBuilding(issuer, order, out BuildingState? hall);
            return rejection != OrderRejection.None ? rejection : CopyPaper(research, hall!, order);
        }

        OrderRejection owned = ValidateOwnBuilding(issuer, order.Target, out BuildingState? building);
        return owned != OrderRejection.None ? owned
            : !building!.IsStanding ? OrderRejection.NotOperational
            : order.Kind switch
            {
                MatchOrderKind.SetDome => SetDome(building, order.Value != 0),
                MatchOrderKind.SetTest => SetTest(building, order),
                _ => MoveLaboratory(building, order),
            };
    }

    private OrderRejection CopyPaper(SideResearch research, BuildingState building, MatchOrder order)
    {
        PaperCopy? now = research.CopyAt(building.Id);
        if (order.Definition == null)
        {
            return research.Copies.Remove(now!) ? OrderRejection.None : OrderRejection.AlreadySet;
        }

        if (NumberIn(research, building.Side, order) is not int technology)
        {
            return OrderRejection.UnknownTechnology;
        }

        if (!HasPapers || !CanCopy(research, building, technology))
        {
            return OrderRejection.NothingToCopy;
        }

        if (now?.Technology == technology)
        {
            return OrderRejection.AlreadySet;
        }

        research.Copies.Remove(now!);
        research.Copies.Add(new PaperCopy { Building = building.Id, Technology = technology });
        return OrderRejection.None;
    }

    /// <summary>What a Side knows its people can write down anywhere, and what it doesn't only from the notes that lie there.</summary>
    private static bool CanCopy(SideResearch research, BuildingState building, int technology) =>
        research.Known.Contains(technology) || (research.StudyOf(technology) is { Knowledge: > 0f } study && study.Building == building.Id);

    /// <summary>Once a second: papers are read where they were brought, and copied.</summary>
    private void TickPapers()
    {
        if (!HasPapers)
        {
            return;
        }

        foreach (BuildingState building in _buildings)
        {
            if (!building.IsStanding || !IsStudyBuilding(building) || ResearchOf(building.Side) is not SideResearch research)
            {
                continue;
            }

            float speed = WorkSpeedOf(building);
            if (speed <= 0f)
            {
                continue;
            }

            ReadPapers(building, research);
            if (research.CopyAt(building.Id) is PaperCopy copy)
            {
                copy.Seconds += speed;
                if (copy.Seconds >= Mode.Research!.CopySeconds)
                {
                    FinishCopy(building, research, copy);
                }
            }
        }
    }

    private void ReadPapers(BuildingState building, SideResearch research)
    {
        if (_stores?.At(building.Id)?.InTray is not GoodsStore tray)
        {
            return;
        }

        foreach (GoodAmount held in _stores.HeldIn(tray))
        {
            if (Definitions.GetGood(held.Good).PaperOn is DefinitionId about && research.Tree.NumberOf(about) is int technology && ReadableBy(building.Side, research).Contains(technology)
                && _stores.TryUse(building.Id, held.Good, GoodsFlow.Read))
            {
                // Its own Seat stands for the paper among those it has heard from, as nobody hears from itself.
                research.Hear(technology, building.Side, Mode.Research!.Hearsay!.PerMille);
                _tickEvents.Add(new KnowledgeGained(_tick, building.Side, building.Position, KnowledgeSource.PaperRead, about, 1));
                SizeStudies(building.Side);
                return;
            }
        }
    }

    private void FinishCopy(BuildingState building, SideResearch research, PaperCopy copy)
    {
        research.Copies.Remove(copy);
        DefinitionId about = research.Tree[copy.Technology].Id;
        research.NoteCopied(copy.Technology);
        _stores!.Bring(building.Side, new GoodsContext(building.Id, building.Position) { Reach = GoodsReach.Building }, MatchDefinitions.PaperOn(about), 1, GoodsFlow.Written);
        _tickEvents.Add(new KnowledgeGained(_tick, building.Side, building.Position, KnowledgeSource.PaperCopied, about, 1));
        SizeStudies(building.Side);
    }
}

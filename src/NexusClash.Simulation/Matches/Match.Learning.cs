using System.Collections.Generic;
using System.Linq;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Research;

namespace NexusClash.Simulation.Matches;

/// <summary>
/// How Knowledge is made, each second, in every building for it: a crew at its desks (<see cref="StudyRecord"/>), more of them in a great one, samples that were brought home, and tests. What an
/// Observatory learns is in Match.Sky.cs, papers are in Match.Papers.cs and the Archive Vault in Match.Archive.cs.
/// </summary>
public sealed partial class Match
{
    /// <summary>What <paramref name="building"/> can be made in place, or was; null when it isn't such a building.</summary>
    private GreatStudyRecord? GreaterOf(BuildingState building) => _research == null ? null : Definitions.GetBuilding(building.Definition).Study?.Greater;

    /// <summary>What <paramref name="building"/> is as a great one; null before it is that.</summary>
    internal GreatStudyRecord? GreatNow(BuildingState building) => building.Works.IsBigger ? GreaterOf(building) : null;

    /// <summary>How many technologies are studied in <paramref name="building"/> at once.</summary>
    internal int DesksIn(BuildingState building) => GreatNow(building)?.Desks ?? 1;

    /// <summary>True for a building where anybody learns something, whatever from, or looks for that.</summary>
    internal bool IsLearningBuilding(BuildingState building) => _research != null && Definitions.GetBuilding(building.Definition) is { IsForLearning: true, Archive: null };

    /// <summary>True while those in <paramref name="building"/> have something to do.</summary>
    internal bool IsLearningAt(BuildingState building) => ResearchOf(building.Side) is SideResearch research
        && (research.CopyAt(building.Id) != null || StudiesAt(building).Count > 0 || WatchesSky(building) || LooksAtPlace(building));

    private bool NeedsKnowledge(SideId side, Study study) => study.Knowledge < KnowledgeFor(side, study.Technology);

    private void TickLearning(BuildingState building, BuildingRecord record, SideResearch research)
    {
        if (record.Sky is SkyRecord sky)
        {
            TickSky(building, sky, research);
        }

        if (record.Expedition is ExpeditionRecord expedition)
        {
            TickExpedition(building, expedition);
        }

        if (record.Archive != null)
        {
            TickArchive(building, research);
        }

        if (record.Study == null)
        {
            return;
        }

        FillDesks(research, building);
        if (research.CopyAt(building.Id) != null || WorkSpeedOf(building) is var speed && speed <= 0f)
        {
            return;
        }

        List<Study> open = research.OpenAt(building.Id);
        bool wantsKnowledge = false;
        foreach (Study study in open)
        {
            wantsKnowledge |= NeedsKnowledge(building.Side, study);
        }

        if (wantsKnowledge)
        {
            UseSample(building, research, open);
        }

        TakeComfort(building, open.Count > 0);
        float learned = wantsKnowledge || RoomInBank(building.Side, research) > 0f ? LearnsPerMinute(building, StartTest(building)) / 60f : 0f;
        building.Learning.TestSeconds = SimMath.Max(0f, building.Learning.TestSeconds - (learned > 0f ? speed : 0f));
        List<Study> atWork = StudiesAtWork(building, research);
        if (atWork.Count == 0)
        {
            Bank(building.Side, research, learned);
        }

        foreach (Study study in atWork)
        {
            float due = KnowledgeFor(building.Side, study.Technology);
            float saved = SimMath.Min(research.Banked, due - study.Knowledge);
            research.Banked -= saved;
            GiveKnowledge(building.Side, study, saved + (learned / atWork.Count * PaceOf(building.Side, research, study.Technology)));
        }

        foreach (Study study in open)
        {
            if (!NeedsKnowledge(building.Side, study) && TryUseGoodsStudied(building, research, study))
            {
                Finish(building, research, study.Technology);
            }
        }
    }

    /// <summary>What of <paramref name="building"/>'s studies its crew gets on with now: those that still lack Knowledge, and without comforts only the first of them.</summary>
    private List<Study> StudiesAtWork(BuildingState building, SideResearch research)
    {
        List<Study> atWork = research.OpenAt(building.Id).FindAll(study => NeedsKnowledge(building.Side, study));
        if (atWork.Count > 1 && !HasComforts(building))
        {
            atWork.RemoveRange(1, atWork.Count - 1);
        }

        return atWork;
    }

    /// <summary>What the crew of <paramref name="building"/> learns in a minute at its speed now, of all that it studies together.</summary>
    private float LearnsPerMinute(BuildingState building, TestRecord? test)
    {
        StudyRecord place = Definitions.GetBuilding(building.Definition).Study!;
        float speed = WorkSpeedOf(building);
        if (GreatNow(building) is GreatStudyRecord great)
        {
            float full = CrewOf(building) is CrewRecord crew ? FullSpeedOf(building, crew) : 1f;
            return great.KnowledgePerMinute * speed / full * (HasComforts(building) ? 1f : great.DullPerMille / 1000f);
        }

        return speed * (place.KnowledgePerMinute + (test == null ? 0f : 60f * test.Knowledge / test.Seconds));
    }

    /// <summary>The Knowledge <paramref name="study"/> gets in a minute now.</summary>
    internal float PerMinuteOf(BuildingState building, SideResearch research, Study study)
    {
        List<Study> atWork = research.CopyAt(building.Id) == null ? StudiesAtWork(building, research) : [];
        TestRecord? test = building.Learning.TestSeconds > 0f ? TestAt(building) : null;
        return atWork.Contains(study) ? LearnsPerMinute(building, test) / atWork.Count * PaceOf(building.Side, research, study.Technology) : 0f;
    }

    /// <summary>How much faster than usual <paramref name="side"/> gets on with <paramref name="technology"/>: everybody has heard of what is old to it.</summary>
    private float PaceOf(SideId side, SideResearch research, int technology) => IsOldTo(side, research, technology) ? Mode.Research!.OldSpeedPerMille / 1000f : 1f;

    /// <summary>True for a technology so many Tiers below <paramref name="side"/> that everybody has heard of it by now.</summary>
    private bool IsOldTo(SideId side, SideResearch research, int technology) =>
        Mode.Research!.OldAfterTiers is > 0 and int tiers && ProgressOf(side).Tier - research.Tree[technology].Tier >= tiers;

    /// <summary>Adds up to <paramref name="knowledge"/> to <paramref name="study"/>; what is left when it has all it needs.</summary>
    private float GiveKnowledge(SideId side, Study study, float knowledge)
    {
        float due = KnowledgeFor(side, study.Technology);
        float left = SimMath.Max(0f, study.Knowledge + knowledge - due);
        bool needed = study.Knowledge < due;
        study.Knowledge = SimMath.Min(due, study.Knowledge + knowledge);
        if (needed && study.Knowledge >= due && _buildingsById.TryGetValue(study.Building, out BuildingState? building))
        {
            // It wants no more samples.
            SizeTrays(building);
        }

        return left;
    }

    /// <summary>Knowledge that comes at once and from nowhere near a desk: what <paramref name="side"/> studies gets it, the first it began before the others, and the rest goes into its Archive Vault.</summary>
    private void SpreadKnowledge(SideId side, SideResearch research, float knowledge)
    {
        foreach (Study study in research.Studies)
        {
            knowledge = study.IsOpen ? GiveKnowledge(side, study, knowledge) : knowledge;
        }

        Bank(side, research, knowledge);
    }

    /// <summary>How many samples <paramref name="building"/> wants: some while a sample could teach its crew anything.</summary>
    private int SamplesWantedAt(BuildingState building)
    {
        foreach (Study study in Mode.Research?.Samples == null ? [] : StudiesAt(building))
        {
            if (NeedsKnowledge(building.Side, study))
            {
                return Mode.Research!.Samples!.Room;
            }
        }

        return 0;
    }

    /// <summary>One sample a second, which teaches whatever needs Knowledge most of all: the first study that does.</summary>
    private void UseSample(BuildingState building, SideResearch research, List<Study> open)
    {
        if (Mode.Research!.Samples is not SampleRecord samples || !_stores!.TryUse(building.Id, samples.Good, GoodsFlow.Studied))
        {
            return;
        }

        float left = samples.Knowledge;
        foreach (Study study in open)
        {
            left = GiveKnowledge(building.Side, study, left);
        }

        Bank(building.Side, research, left);
    }

    /// <summary>False only for the crew of a great building whose Faction likes comforts and that has none.</summary>
    internal bool HasComforts(BuildingState building) => GreatNow(building) == null || building.Learning.ComfortSeconds > 0f || !ComfortsLikedAt(building).GetEnumerator().MoveNext();

    /// <summary>The comforts that keep the crew of <paramref name="building"/> awake; none where nobody works there, or nobody likes any.</summary>
    private IEnumerable<ComfortRecord> ComfortsLikedAt(BuildingState building) => CrewOf(building) == null ? [] : FactionOf(building.Side).Mood?.Comforts ?? [];

    private void TakeComfort(BuildingState building, bool isStudying)
    {
        if (GreatNow(building) is not GreatStudyRecord great)
        {
            return;
        }

        LearningState state = building.Learning;
        state.ComfortSeconds = SimMath.Max(0f, state.ComfortSeconds - (isStudying ? 1f : 0f));
        foreach (ComfortRecord comfort in isStudying && state.ComfortSeconds <= 0f ? ComfortsLikedAt(building) : [])
        {
            if (_stores!.TryUse(building.Id, comfort.Good, GoodsFlow.Enjoyed))
            {
                state.ComfortSeconds = great.ComfortSeconds;
                return;
            }
        }
    }

    /// <summary>The test that the player of <paramref name="building"/> wants; null where nothing is tested.</summary>
    internal TestRecord? TestAt(BuildingState building) =>
        Definitions.GetBuilding(building.Definition).Study is { Tests: { Count: > 0 } tests } ? tests[SimMath.Clamp(building.Learning.Test, 0, tests.Count - 1)] : null;

    /// <summary>Its player picks another test, and the one that is on is broken off: its Goods are gone.</summary>
    private OrderRejection SetTest(BuildingState building, MatchOrder order)
    {
        int test = (Definitions.GetBuilding(building.Definition).Study?.Tests ?? []).ToList().FindIndex(each => each.Good == order.Definition);
        if (test < 0)
        {
            return OrderRejection.NotTestedThere;
        }

        if (building.Learning.Test == test)
        {
            return OrderRejection.AlreadySet;
        }

        (building.Learning.Test, building.Learning.TestSeconds) = (test, 0f);
        SizeTrays(building);
        return OrderRejection.None;
    }

    /// <summary>The Goods <paramref name="building"/> keeps for the next tests while something is studied there.</summary>
    private GoodAmounts GoodsToTest(BuildingState building) => StudiesAt(building).Count > 0 && TestAt(building) is TestRecord test ? [new GoodAmount(test.Good, test.Amount * 2)] : [];

    private GoodAmounts GoodsTestWaitsFor(BuildingState building) =>
        building.Learning.TestSeconds <= 0f && StudiesAt(building).Count > 0 && TestAt(building) is TestRecord test ? [new GoodAmount(test.Good, test.Amount)] : [];

    /// <summary>The test that is on in <paramref name="building"/>, a new one when the last is over and there is something to test; null without one. Everybody hears one begin.</summary>
    private TestRecord? StartTest(BuildingState building)
    {
        if (TestAt(building) is not TestRecord test || building.Learning.TestSeconds > 0f)
        {
            return TestAt(building);
        }

        if (!_stores!.TryUse(building.Id, test.Good, GoodsFlow.Tested, test.Amount))
        {
            return null;
        }

        building.Learning.TestSeconds = test.Seconds;
        _tickEvents.Add(new TestHeard(_tick, building.Side, building.Position, building.Id, test.Good));
        return test;
    }
}

using System.Collections.Generic;
using System.Linq;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.People;
using NexusClash.Simulation.Units;
using NexusClash.Simulation.Weather;

namespace NexusClash.Simulation.Matches;

/// <summary>
/// The mood of each Side whose Faction has one (<see cref="MoodRecord"/>). Once a second the match looks at what the Side's people have and miss, and from that
/// follows the step it is at; what a step does is asked of <see cref="MoodStepOf"/> wherever it matters. Every cycle ends with a Storm, or after the same time in a
/// world without any: then habits form and a Walkout may begin (Match.Walkouts.cs). Comforts come from the shelf of a Commons (Match.Commons.cs).
/// </summary>
public sealed partial class Match
{
    private const int HalvesPerComfort = 2;

    /// <summary>One for each Seat, null for one whose Faction has no mood; null in a mode without people.</summary>
    private readonly SideMood?[]? _moods;

    private SideMood?[]? CreateMoods() => Mode.People == null ? null : [.. _sides.Select(side => FactionOf(side).Mood is MoodRecord mood ? new SideMood(mood.Comforts.Count, FactionOf(side).Needs.Count) : null)];

    internal SideMood? MoodOf(SideId side) => side == SideId.Neutral ? null : _moods?[(int)side];

    /// <summary>What the step <paramref name="side"/> is at does; null for a Side without a mood. The one thing a rule asks.</summary>
    internal MoodStepRecord? MoodStepOf(SideId side) => MoodOf(side) is SideMood mood ? FactionOf(side).Mood![mood.Step] : null;

    /// <summary>What moves the mood of <paramref name="side"/> now, the worst first. Views ask this, so it keeps nothing: what is kept is part of the match state.</summary>
    internal IReadOnlyList<MoodCause> MoodCausesOf(SideId side) => MoodOf(side) is not SideMood mood ? [] : mood.Causes ?? Judge(side, mood).Causes;

    /// <summary>Puts <paramref name="step"/> and nothing else on <paramref name="side"/> until the match looks again.</summary>
    internal void StageMood(SideId side, MoodStep step) => MoodOf(side)!.Step = step;

    /// <summary>Says that people of <paramref name="side"/> had <paramref name="comforts"/> for the whole of the last cycle, for whoever stages a colony that wants to grow.</summary>
    public void StageComforts(SideId side, params DefinitionId[] comforts)
    {
        if (MoodOf(side) is SideMood mood)
        {
            foreach (DefinitionId good in comforts)
            {
                mood.Comforts[FactionOf(side).Mood!.ComfortOf(good)].Cycles = 1;
            }

            mood.WholeHalves = comforts.Length * HalvesPerComfort;
        }
    }

    private int CycleTicks => (Mode.Weather!.CalmSeconds + Mode.Weather.OmenSeconds + Mode.Weather.StormSeconds) * TickRate.TicksPerSecond;

    private void TickMood()
    {
        foreach (SideId side in _moods == null ? [] : _sides)
        {
            if (MoodOf(side) is not SideMood mood || IsOutOfPlay(side))
            {
                continue;
            }

            mood.TicksLate = SimMath.Max(0, mood.TicksLate - 1);
            if ((_tick + (int)side) % TickRate.TicksPerSecond == 0)
            {
                UseComforts(side, mood);
                LookAtMood(side, mood);
            }

            TickWalkout(side, mood);
            if (_weather == null && ++mood.CycleTicks >= CycleTicks)
            {
                mood.CycleTicks = 0;
                EndMoodCycle(side, caught: 0);
            }
        }
    }

    private void LookAtMood(SideId side, SideMood mood)
    {
        (int level, IReadOnlyList<MoodCause> causes) = Judge(side, mood);
        mood.Causes = causes;
        mood.Samples++;
        mood.NoteDue(level);
        mood.HungrySamples += IsHungry(side) ? 1 : 0;
        NoteNeeds(side, mood);
        if (mood.HasSeized && level > (int)mood.StopsAt)
        {
            EndSeizing(side, mood);
        }
        else if (mood.HasSeized)
        {
            EaseSeizing(side, mood);
        }

        MoodStep due = AtOnce(FactionOf(side).Mood!, level);
        mood.Step = (mood.IsWalkout || mood.HasSeized) && mood.StopsAt < due ? mood.StopsAt : due;
    }

    /// <summary>The step for <paramref name="level"/> that comes without waiting for the end of a cycle.</summary>
    private static MoodStep AtOnce(MoodRecord rules, int level)
    {
        int step = SimMath.Clamp(level, 0, rules.Steps.Count - 1);
        while (rules.Steps[step].AfterWholeCycle)
        {
            step++;
        }

        return (MoodStep)step;
    }

    /// <summary>What the mood of <paramref name="side"/> would be if it followed at once, and why.</summary>
    private (int Level, IReadOnlyList<MoodCause> Causes) Judge(SideId side, SideMood mood)
    {
        MoodRecord rules = FactionOf(side).Mood!;
        List<MoodCause> causes = [];
        int expected = 0;
        foreach (TierNeedRecord need in TierOf(side)?.Needs ?? [])
        {
            if (!rules.Expects.Contains(need.Kind) || need.Kind == TierNeedKind.Meals)
            {
                continue;
            }

            if (need.Kind == TierNeedKind.Comforts)
            {
                expected = need.Amount * HalvesPerComfort;
            }
            else if (StandingOn(side, need) is { Missing: > 0 } lacking)
            {
                causes.Add(new MoodCause(MoodCauseKind.NeedNotMet, -1, null, lacking.Have, lacking.Want, need.Kind));
            }
        }

        if (FoodOf(side) is { Hungry: > 0 } food)
        {
            causes.Add(new MoodCause(MoodCauseKind.Hungry, IsHungry(side) ? -1 - mood.HungryCycles : 0, null, food.Hungry, food.Eaters));
        }

        bool hasAll = JudgeNeeds(side, mood, causes) && rules.Comforts.Count == 0;
        bool hasMore = JudgeComforts(side, mood, rules, expected, causes);
        int losses = SimMath.Max(mood.LostBefore, mood.Lost + CountCaught(side));
        if (losses > 0 && rules.LossesPerStep > 0)
        {
            causes.Add(new MoodCause(MoodCauseKind.Losses, -(losses / rules.LossesPerStep), null, losses, rules.LossesPerStep));
        }

        if (mood.LeftOutside > 0)
        {
            causes.Add(new MoodCause(MoodCauseKind.LeftOutside, 0, null, mood.LeftOutside));
        }

        foreach (Glades.GladeGuest guest in _gladeGuests)
        {
            if (guest.Side == side)
            {
                causes.Add(new MoodCause(MoodCauseKind.Guest, -guest.Steps, guest.Guest));
            }
        }

        int treat = RationsOf(side).Mood;
        treat = treat > 0 && PhaseFor(side) != WeatherPhase.Calm ? 0 : treat;
        if (treat != 0)
        {
            causes.Add(new MoodCause(MoodCauseKind.Rations, treat));
        }

        int thanks = _gladeThanks.Count == 0 ? 0 : ThanksOf(side);
        if (thanks > 0)
        {
            causes.Add(new MoodCause(MoodCauseKind.Thanks, thanks));
        }

        if (_story?.IsProud(side) == true)
        {
            causes.Add(new MoodCause(MoodCauseKind.Title, 1));
        }

        if (_gladeThanks.Count > 0 && ThanksOf(side, isShame: true) is < 0 and int shame)
        {
            causes.Add(new MoodCause(MoodCauseKind.Shame, shame));
        }

        int missing = -causes.Where(cause => cause.Kind != MoodCauseKind.Losses).Sum(cause => SimMath.Min(0, cause.Steps));
        bool isBest = (hasMore || hasAll) && missing == 0 && mood.LeftOutside == 0;
        if (isBest && !hasMore)
        {
            causes.Add(new MoodCause(MoodCauseKind.AllCaredFor, 1));
        }

        causes.Sort((a, b) => a.Steps != b.Steps ? a.Steps.CompareTo(b.Steps) : a.Kind.CompareTo(b.Kind));
        int lost = rules.LossesPerStep > 0 ? losses / rules.LossesPerStep : 0;
        return (SimMath.Min((int)MoodStep.Best, (int)(isBest ? MoodStep.Best : MoodStep.Normal) - missing - lost + thanks + SimMath.Max(0, treat)), causes);
    }

    /// <summary>Counts comforts against what people expect; true when they have one more than that. A habit or an empty row that is missing isn't counted again as a comfort too few.</summary>
    private bool JudgeComforts(SideId side, SideMood mood, MoodRecord rules, int expected, List<MoodCause> causes)
    {
        if (rules.Comforts.Count == 0)
        {
            return false;
        }

        int had = CountHalves(mood, rules, comfort => comfort.IsHad);
        int only = SoleLuxury(mood, rules, comfort => comfort.IsHad);
        if (only >= 0 && only == mood.SoleLuxury)
        {
            causes.Add(new MoodCause(MoodCauseKind.OldLuxury, 0, rules.Comforts[only].Good));
        }

        foreach (HomeUpgradeRecord upgrade in rules.HomesPercent > 0 ? Mode.People!.HomeUpgrades : [])
        {
            (int homes, int made) = CountHomesMade(side, upgrade.Kind);
            if (homes == 0 || made * 100 < homes * rules.HomesPercent)
            {
                continue;
            }

            had += upgrade.ComfortsGiven * HalvesPerComfort;
            expected += upgrade.ComfortsExpected * HalvesPerComfort;
            if (upgrade.ComfortsGiven > 0)
            {
                causes.Add(new MoodCause(MoodCauseKind.Stoves, 0, null, made, homes));
            }

            if (upgrade.ComfortsExpected > 0)
            {
                causes.Add(new MoodCause(MoodCauseKind.UpperFloors, 0, null, made, homes));
            }
        }

        if (BathsOf(side) is ( > 0 and int places, int bathers) && places * 100 >= bathers * rules.ReachedPercent)
        {
            had += HalvesPerComfort;
            causes.Add(new MoodCause(MoodCauseKind.Baths, 0, null, places, bathers));
        }

        if (_peoples.Count > 0 && JoyOf(side) != null)
        {
            had += HalvesPerComfort;
            causes.Add(new MoodCause(MoodCauseKind.Show, 0));
        }

        if (mood.IsDull)
        {
            had -= rules.DullFoodCost * HalvesPerComfort;
            causes.Add(new MoodCause(MoodCauseKind.DullFood, 0, rules.DullFood));
        }

        int missed = 0;
        for (int i = 0; i < rules.Comforts.Count; i++)
        {
            ComfortState comfort = mood.Comforts[i];
            if (!comfort.IsHad && (comfort.IsHabit || HasEmptyRow(side, i)))
            {
                missed++;
                causes.Add(new MoodCause(comfort.IsHabit ? MoodCauseKind.HabitMissing : MoodCauseKind.EmptyRow, -1, rules.Comforts[i].Good));
            }
        }

        int tooFew = SimMath.Max(0, (expected - had + HalvesPerComfort - 1) / HalvesPerComfort);
        if (tooFew > 0)
        {
            causes.Add(new MoodCause(MoodCauseKind.TooFewComforts, -SimMath.Max(0, tooFew - missed), null, SimMath.Max(0, had) / HalvesPerComfort, expected / HalvesPerComfort));
        }

        bool hasMore = had >= expected + HalvesPerComfort;
        if (hasMore)
        {
            causes.Add(new MoodCause(MoodCauseKind.MoreComforts, 1, null, had / HalvesPerComfort, expected / HalvesPerComfort));
        }

        return hasMore;
    }

    /// <summary>How much the comforts that <paramref name="counts"/> are worth together: two each, and less for a luxury that has been the only one for longer than a cycle.</summary>
    private static int CountHalves(SideMood mood, MoodRecord rules, System.Func<ComfortState, bool> counts)
    {
        int only = SoleLuxury(mood, rules, counts);
        return (mood.Comforts.Count(counts) * HalvesPerComfort) - (only >= 0 && only == mood.SoleLuxury ? HalvesPerComfort - rules.OldLuxuryHalves : 0);
    }

    /// <summary>The luxury among the comforts that <paramref name="counts"/> when it is the only one; -1 for none or several.</summary>
    private static int SoleLuxury(SideMood mood, MoodRecord rules, System.Func<ComfortState, bool> counts)
    {
        int found = -1;
        for (int i = 0; i < rules.Comforts.Count; i++)
        {
            if (rules.Comforts[i].IsLuxury && counts(mood.Comforts[i]))
            {
                if (found >= 0)
                {
                    return -1;
                }

                found = i;
            }
        }

        return found;
    }

    /// <summary>True when so many are hungry that meals count as missing.</summary>
    private bool IsHungry(SideId side) => FoodOf(side) is { Hungry: > 0 } food && food.Hungry * 100 >= food.Eaters * FactionOf(side).Mood!.HungryPercent;

    /// <summary>Those the Storm that is on caught in the open and who live.</summary>
    private int CountCaught(SideId side)
    {
        int count = 0;
        foreach (EntityId id in WeatherOf(side)?.Caught ?? [])
        {
            count += _unitsById.ContainsKey(id) || IsInsideBuilding(id) ? 1 : 0;
        }

        return count;
    }

    /// <summary>For how many people the baths of <paramref name="side"/> have places, and how many people it has.</summary>
    private (int Places, int People) BathsOf(SideId side)
    {
        int places = _buildings.Where(building => building.Side == side && building.IsOperational).Sum(building => Definitions.GetBuilding(building.Definition).BathPlaces);
        return (places, places == 0 ? 0 : EveryUnit().Count(unit => unit.Side == side && unit.IsAlive && unit.Hero == null));
    }

    /// <summary>How many homes <paramref name="side"/> has that can be made something, and how many of them are made <paramref name="kind"/>.</summary>
    private (int Homes, int Made) CountHomesMade(SideId side, UpgradeKind kind)
    {
        (int homes, int made) = (0, 0);
        foreach (BuildingState building in _buildings)
        {
            if (building.Side == side && building is { IsAlive: true, IsUnderConstruction: false } && Definitions.CanUpgradeHome(building.Definition, Mode))
            {
                homes++;
                made += HomeUpgradeOf(building)?.Kind == kind ? 1 : 0;
            }
        }

        return (homes, made);
    }

    /// <summary>
    /// A cycle is over for <paramref name="side"/>, whose people are all out again, and <paramref name="caught"/> of them were left outside: habits form, what goes
    /// flat is poured away, crews of a Side that grumbles start late, and where a step was due all along at which people stop, some do.
    /// </summary>
    private void EndMoodCycle(SideId side, int caught)
    {
        if (MoodOf(side) is not SideMood mood || IsOutOfPlay(side))
        {
            return;
        }

        MoodRecord rules = FactionOf(side).Mood!;
        LookAtMood(side, mood);
        bool IsWhole(int samples) => samples * 100 >= mood.Samples * rules.WholePercent;
        mood.WholeHalves = CountHalves(mood, rules, comfort => IsWhole(comfort.Samples));
        int only = SoleLuxury(mood, rules, comfort => IsWhole(comfort.Samples));
        bool hadLuxury = false;
        for (int i = 0; i < rules.Comforts.Count; i++)
        {
            ComfortState comfort = mood.Comforts[i];
            bool isWhole = IsWhole(comfort.Samples);
            hadLuxury |= isWhole && rules.Comforts[i].IsLuxury;
            comfort.Cycles = isWhole ? comfort.Cycles + 1 : 0;
            comfort.IsHabit |= rules.HabitCycles > 0 && comfort.Cycles >= rules.HabitCycles;
            comfort.Samples = 0;
            if (rules.Comforts[i].GoesFlat)
            {
                _stores!.PourAway(side, rules.Comforts[i].Good);
            }
        }

        mood.SoleLuxury = hadLuxury ? only : mood.SoleLuxury;
        mood.IsDull = mood.DullMeals > 0 && mood.OtherMeals == 0 && !hadLuxury;
        mood.HungryCycles = IsWhole(mood.HungrySamples) ? mood.HungryCycles + 1 : 0;
        mood.EndCycleOfNeeds(IsWhole);
        mood.HasEndedWell = rules[mood.Step].IsContent;
        MoodStep? stopsAt = mood.IsWalkout || mood.HasSeized ? null : WholeCycleAt(mood, rules, IsWhole);
        mood.LostBefore = mood.Lost + CountCaught(side);
        mood.LeftOutside = caught;
        mood.ForgetDue();
        (mood.Samples, mood.HungrySamples, mood.Lost, mood.DullMeals, mood.OtherMeals) = (0, 0, 0, 0, 0);
        mood.TicksLate = rules[mood.Step].LateStartSeconds * TickRate.TicksPerSecond;
        if (stopsAt is MoodStep at && UnitCountOf(side) > 0)
        {
            BeginWalkout(side, mood, rules, at);
            BeginSeizing(side, mood, rules, at);
        }
    }

    /// <summary>The worst step at which people leave their work or stop that was due, or a worse one, for the whole cycle that ends now; null for none.</summary>
    private static MoodStep? WholeCycleAt(SideMood mood, MoodRecord rules, System.Func<int, bool> isWhole)
    {
        for (int step = 0; step < rules.Steps.Count; step++)
        {
            if (rules.Steps[step].StopsPeople && isWhole(mood.DueSamples((MoodStep)step)))
            {
                return (MoodStep)step;
            }
        }

        return null;
    }

    /// <summary>True for somebody in a crew who doesn't begin yet, because the mood is low after a Storm. Fighters at a weapon don't wait.</summary>
    internal bool StartsLate(UnitState unit) => unit.Gathering != null && MoodOf(unit.Side) is { TicksLate: > 0 };

    private void NoteMeal(SideId side, DefinitionId good)
    {
        if (MoodOf(side) is SideMood mood)
        {
            bool isDull = FactionOf(side).Mood!.DullFood == good;
            mood.DullMeals += isDull ? 1 : 0;
            mood.OtherMeals += isDull ? 0 : 1;
            mood.IsDull &= isDull;
        }
    }

    /// <summary>The mood of each Side, the shelf of each Commons and those who walked out, in Seat and entity-id order. Nothing at all in a mode without people.</summary>
    private void WalkMood(IStateWalker walker)
    {
        if (_moods == null)
        {
            return;
        }

        foreach (SideMood? mood in _moods)
        {
            mood?.Walk(walker);
        }

        foreach (BuildingState building in _buildings)
        {
            CommonsOf(building)?.Walk(walker);
        }

        foreach (UnitState unit in EveryUnit())
        {
            bool isOut = unit.Protest != null;
            walker.Walk(ref isOut);
            unit.Protest = isOut ? unit.Protest ?? new ProtestState(new InterruptedWork([])) : null;
            unit.Protest?.Walk(walker);
        }
    }
}

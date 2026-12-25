using System.Collections.Generic;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Oaths;

namespace NexusClash.Simulation.Views;

/// <summary>What a viewer knows of each Side's Rule state. Each rule adds its own; what is private is left out here.</summary>
public static partial class Observer
{
    private static ValueList<RuleStateView> RuleStatesOf(Match match, SideId side, SideId? viewer, bool withPrivate)
    {
        List<RuleStateView> states = [];
        if (match.OathsOf(side) is SideOaths oaths && match.FactionOf(side).Oaths is OathsRecord rule)
        {
            AddOaths(states, match, side, oaths, rule);
        }

        if (match.FactionOf(side).Hoard is HoardRecord hoard && !match.IsOutOfPlay(side))
        {
            states.Add(HoardState(match, side, viewer, hoard, withPrivate));
        }

        if (!withPrivate)
        {
            states.RemoveAll(static state => state.IsPrivate);
        }

        return [.. states];
    }

    private static void AddOaths(List<RuleStateView> states, Match match, SideId side, SideOaths oaths, OathsRecord rule)
    {
        if (match.IsOutOfPlay(side))
        {
            return;
        }

        if (rule.OathOf(oaths.Sworn) is OathRecord sworn)
        {
            states.Add(new RuleStateView(OathsRecord.Rule, OathStatus.Sworn, sworn.Id)
            {
                Measures = MeasuresOf(oaths, sworn),
                SecondsLeft = SecondsOf(oaths.TicksLeft),
            });
        }
        else if (oaths.RestTicks > 0)
        {
            states.Add(new RuleStateView(OathsRecord.Rule, oaths.LastKept ? OathStatus.Kept : OathStatus.Broken, oaths.Last)
            {
                SecondsLeft = SecondsOf(oaths.RestTicks),
            });
        }
        else if (oaths.Offers.Count > 0)
        {
            states.Add(new RuleStateView(OathsRecord.Rule, OathStatus.Offered)
            {
                Choices = [.. oaths.Offers],
                CanChoose = match.CanSwear(side),
                IsPrivate = true,
            });
        }
        else if (!match.CanSwear(side))
        {
            states.Add(new RuleStateView(OathsRecord.Rule, OathStatus.NoPlace) { IsPrivate = true });
        }

        if (oaths.WeakTicks > 0)
        {
            states.Add(new RuleStateView(OathsRecord.Rule, OathStatus.Weakened) { SecondsLeft = SecondsOf(oaths.WeakTicks * match.WeakTimeFactorOf(side)) });
        }
    }

    private static ValueList<RuleMeasure> MeasuresOf(SideOaths oaths, OathRecord oath)
    {
        RuleMeasure count = new(OathStatus.MeasureOf(oath.Task), SimMath.Min(oaths.Count, oath.Count), oath.Count);
        return oath.Task == OathTask.HoldGround
            ? [count, new RuleMeasure(OathStatus.Held, oaths.HeldTicks / TickRate.TicksPerSecond, (int)oath.HoldSeconds)]
            : [count];
    }

    private static float SecondsOf(float ticks) => ticks * TickRate.TickSeconds;
}

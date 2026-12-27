using System.Collections.Generic;
using System.Linq;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Statecraft;

namespace NexusClash.Simulation.Views;

/// <summary>The Assembly, the same for every viewer.</summary>
public static partial class Observer
{
    private static AssemblyView? AssemblyOf(Match match)
    {
        if (match.Assembly is not AssemblyState assembly)
        {
            return null;
        }

        IReadOnlyList<SideId> sides = MatchFormats.Sides(match.Settings.Format);
        return new AssemblyView(
            assembly.Open is Motion open ? new MotionView(open.Law, open.By, open.Named, TickRate.SecondsOf((int)(open.EndsAt - match.Tick))) : null,
            assembly.Law is Motion law ? new MotionView(law.Law, law.By, law.Named, match.Weather == null ? TickRate.SecondsOf((int)(law.EndsAt - match.Tick)) : null) : null,
            match.LawsOfUse,
            assembly.Open == null ? [] : [.. sides.Where(side => assembly.VoteOf(side) != null && !match.IsOutOfPlay(side)).Select(side => new VoteView(side, assembly.VoteOf(side) == true))],
            [.. sides.Where(match.HasCalledAssembly)],
            assembly.Law == null ? [] : [.. sides.Where(side => assembly.BreachesOf(side) > 0).Select(side => new BreachView(side, assembly.BreachesOf(side)))])
        {
            Peoples = [.. match.Peoples.Where(people => people.Flag != null).Select(people => new PeopleVoteView(people.Event, people.Flag!.Value))],
        };
    }
}

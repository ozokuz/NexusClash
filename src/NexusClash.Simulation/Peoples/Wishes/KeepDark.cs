using System.Collections.Generic;
using System.Linq;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Simulation.Peoples.Wishes;

/// <summary>None of <paramref name="Lights"/>, which are kinds of buildings, stands within <paramref name="Range"/> metres of the settlement. One is an insult by whoever owns it, once a cycle ends.</summary>
public sealed record KeepDark(ValueList<DefinitionId> Lights, float Range) : PeopleWish
{
    internal override WishProgress ProgressOf(IPeopleHost host, PeopleState people, SideId side)
    {
        int lights = host.CountNear(people, side, Lights, Range);
        return new WishProgress(lights, 0, lights == 0);
    }

    internal override WishAnswer Judge(IPeopleHost host, PeopleState people, SideId side) => ProgressOf(host, people, side).IsMet ? WishAnswer.Met : WishAnswer.Insulted;

    internal override void RequireSane(string owner, MatchModeRecord mode, NeutralPeopleRecord people) => Require(Lights.Count > 0 && Range > 0f, owner);
}

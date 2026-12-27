using System.Linq;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Events.Stories;
using NexusClash.Simulation.Matches;

namespace NexusClash.Simulation.Events.Contests.Company;

/// <summary>The Company builds on every plot it bought: workshops where <paramref name="IsTown"/>, for which it hires Workers, and shops otherwise (<see cref="CompanyStory.Build"/>). Everybody sees it, and nobody is asked.</summary>
public sealed record OpenBranches(bool IsTown) : ContestRules
{
    internal override Contest Create() => new OpenBranchesContest(this);

    internal override void RequireSane(string owner, MatchModeRecord mode) => Require(mode.Events != null, owner);
}

/// <summary>Its parts are what was built, each with whose land it is and how many of that Side work there.</summary>
internal sealed class OpenBranchesContest(OpenBranches rules) : FieldContest
{
    /// <summary>Whoever sold land left: there is nothing to see.</summary>
    public override bool IsDecided => Parts.Count == 0;

    public override void Open(IEventHost host)
    {
        CompanyStory story = host.StoryAs<CompanyStory>();
        if (story.Plots.Count == 0)
        {
            return;
        }

        story.Arrive(host, host.Places[0]);
        story.Build(host, rules.IsTown);
        story.Note(host.Event, rules.IsTown ? StoryDeed.CompanyTownOpened : StoryDeed.ShopsOpened);
        Parts.AddRange(story.Plots.Select(plot => new FieldPart(plot.Center, Side: plot.Land, Count: story.Hands.Count(hand => hand.Side == plot.Land))));
    }

    public override void Leave(IEventHost host, SideId side)
    {
        if (host.IsOut(side))
        {
            Parts.RemoveAll(part => part.Side == side);
        }
    }

    protected override void WalkMore(IStateWalker walker)
    {
    }
}

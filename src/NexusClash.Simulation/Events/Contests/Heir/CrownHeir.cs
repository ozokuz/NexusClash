using System.Linq;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Events.Stories;
using NexusClash.Simulation.Matches;

namespace NexusClash.Simulation.Events.Contests.Heir;

/// <summary>A coronation: whoever supported the Heir gets a title and <paramref name="Renown"/>, and from then on the new ruler taxes all roads (<see cref="HeirStoryRules.TaxEvery"/>). There is nothing to do but to watch.</summary>
public sealed record CrownHeir(int Renown) : ContestRules
{
    internal override Contest Create() => new CrownHeirContest(this);

    internal override ContestRules WithPrize(int perMille) => this with { Renown = Prize.Of(Renown, perMille) };

    internal override void RequireSane(string owner, MatchModeRecord mode) => Require(mode.Events?.Open != null && Renown >= 0, owner);
}

/// <summary>Its part is where they stand. A Side's score is its title.</summary>
internal sealed class CrownHeirContest(CrownHeir rules) : FieldContest
{
    private const int Nobody = 1;

    public override bool IsDecided => Phase == Nobody;

    public override void Open(IEventHost host)
    {
        HeirStory story = host.StoryAs<HeirStory>();
        Parts.Add(new FieldPart(host.Places[0]));
        if (story.Fate != HeirFate.Crowned)
        {
            // Whoever stood by them left after this was planned: there is nobody to crown them.
            return;
        }

        story.GoTo(host, host.Places[0]);
        story.Crown();
        story.Note(host.Event, StoryDeed.HeirCrowned);
        foreach (SideId side in story.Supporters.Where(side => !host.IsOut(side)))
        {
            story.GiveTitle(side);
            Score(side, 1);
            Honour(host, side, rules.Renown);
        }
    }

    public override void Tick(IEventHost host)
    {
        if (host.StoryAs<HeirStory>().Fate != HeirFate.Crowned)
        {
            Begin(host, Nobody);
        }
    }

    protected override void WalkMore(IStateWalker walker)
    {
    }
}

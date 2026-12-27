using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Events.Stories;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Movement;

namespace NexusClash.Simulation.Events.Contests.Heir;

/// <summary>The Heir walks to the HQ of the Side that supported them, with a suitcase and a hen, and stays there as a guest. The way is long enough for everybody to see whose they are.</summary>
/// <param name="Reach">How near the HQ they have arrived, in metres.</param>
public sealed record VisitHost(float Reach) : ContestRules
{
    internal override Contest Create() => new VisitHostContest(this);

    internal override void RequireSane(string owner, MatchModeRecord mode) => Require(mode.Events?.Open != null && Reach > 0f, owner);
}

/// <summary>Its part is the HQ they walk to, and whose that is.</summary>
internal sealed class VisitHostContest(VisitHost rules) : FieldContest
{
    private const int Arrived = 1;

    public override bool IsDecided => Phase == Arrived;

    public override void Open(IEventHost host)
    {
        HeirStory story = host.StoryAs<HeirStory>();
        Vector3 home = story.Owner is SideId owner && host.HomeOf(owner) is Vector3 hq ? hq : host.Places[0];
        Parts.Add(new FieldPart(home, Side: story.Owner));
        story.GoTo(host, home);
    }

    public override void Tick(IEventHost host)
    {
        HeirStory story = host.StoryAs<HeirStory>();
        if (story.Owner != Parts[0].Side || story.PlaceOfHeir(host) is not Vector3 place || UnitMover.FlatDistance(place, Parts[0].Place) <= rules.Reach)
        {
            Close(host);
        }
    }

    public override void Close(IEventHost host)
    {
        HeirStory story = host.StoryAs<HeirStory>();
        if (!IsDecided && story.Owner is SideId owner)
        {
            story.MoveIn();
            story.Note(host.Event, StoryDeed.HeirMovedIn, owner);
            Score(owner, 1);
            if (owner != Parts[0].Side && host.HomeOf(owner) is Vector3 home)
            {
                // Their first host left meanwhile.
                story.GoTo(host, home);
            }
        }

        Begin(host, Arrived);
    }

    protected override void WalkMore(IStateWalker walker)
    {
    }
}

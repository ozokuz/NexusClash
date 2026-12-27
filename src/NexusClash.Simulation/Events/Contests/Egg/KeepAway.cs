using System.Linq;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Events.Stories;
using NexusClash.Simulation.Matches;

namespace NexusClash.Simulation.Events.Contests.Egg;

/// <summary>The child hatches in its crater, and nobody knows what comes for it. Whoever is the first within <paramref name="Radius"/> metres of it loses <paramref name="Renown"/>, and finds nothing when its mother was there.</summary>
public sealed record KeepAway(float Radius, int Renown) : ContestRules
{
    internal override Contest Create() => new KeepAwayContest(this);

    internal override void RequireSane(string owner, MatchModeRecord mode) => Require(mode.Events?.Open != null && Radius > 0f && Renown >= 0, owner);
}

/// <summary>Its part is the child, with whoever went near it.</summary>
internal sealed class KeepAwayContest(KeepAway rules) : FieldContest
{
    private const int Disturbed = 1;

    public override bool IsDecided => Phase == Disturbed;

    public override void Open(IEventHost host)
    {
        EggStory story = host.StoryAs<EggStory>();
        story.Hatch(host);
        Parts.Add(new FieldPart(host.PlaceOf(story.Unit) ?? story.Crater));
    }

    public override void Tick(IEventHost host)
    {
        EggStory story = host.StoryAs<EggStory>();
        if (IsDecided || host.Tick % TickRate.TicksPerSecond != 0 || host.PeopleNear(Parts[0].Place, rules.Radius).FirstOrDefault() is not { Unit.IsNone: false } first)
        {
            return;
        }

        story.Bold.Add(first.Side);
        story.Note(host.Event, StoryDeed.WentNearChild, first.Side);
        Honour(host, first.Side, -rules.Renown);
        Parts[0] = Parts[0] with { Side = first.Side, State = Disturbed };
        Score(first.Side, 1);
        Begin(host, Disturbed);
    }

    public override void Close(IEventHost host)
    {
        if (!IsDecided)
        {
            host.StoryAs<EggStory>().Note(host.Event, StoryDeed.NobodyWentNearChild);
        }
    }

    protected override void WalkMore(IStateWalker walker)
    {
    }
}

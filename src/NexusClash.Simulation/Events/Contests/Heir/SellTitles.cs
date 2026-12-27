using System.Collections.Generic;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Events.Stories;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;

namespace NexusClash.Simulation.Events.Contests.Heir;

/// <summary>The Heir has a small shop that sells titles for <paramref name="Price"/> each, <paramref name="Most"/> to a Side. People are proud of one for a while (<see cref="HeirStory.GiveTitle"/>). That is all it does.</summary>
public sealed record SellTitles(GoodAmount Price, int Most) : ContestRules
{
    internal override bool CanBeMet(IReadOnlySet<DefinitionId> goods) => goods.Contains(Price.Good);

    internal override Contest Create() => new SellTitlesContest(this);

    internal override void RequireSane(string owner, MatchModeRecord mode) => Require(mode.Events?.Open != null && Price.Amount >= 1 && Most >= 1, owner);
}

/// <summary>Its part is the counter, with the price. A Side's score is the titles it bought.</summary>
internal sealed class SellTitlesContest(SellTitles rules) : FieldContest, ITakesDeliveries
{
    public int PerTrip => rules.Price.Amount;

    /// <summary>A part of a title is no title.</summary>
    public int LeastPerTrip => rules.Price.Amount;

    public override void Open(IEventHost host)
    {
        HeirStory story = host.StoryAs<HeirStory>();
        Parts.Add(new FieldPart(host.Places[0], Good: rules.Price.Good, Most: rules.Price.Amount));
        story.GoTo(host, host.Places[0]);
        story.Note(host.Event, StoryDeed.HeirOpenedShop);
    }

    public bool Wants(IEventHost host, DefinitionId good) => good == rules.Price.Good;

    public int RoomFor(IEventHost host, SideId side, DefinitionId good) => (rules.Most - Of(side).Score) * rules.Price.Amount;

    public void Take(IEventHost host, SideId side, DefinitionId good, int amount)
    {
        HeirStory story = host.StoryAs<HeirStory>();
        for (int i = 0; i < amount / rules.Price.Amount; i++)
        {
            story.GiveTitle(side);
            Score(side, 1);
        }

        Parts[0] = Parts[0] with { Count = Parts[0].Count + (amount / rules.Price.Amount) };
        story.NoteOnce(host.Event, StoryDeed.TitleBought, side);
    }

    protected override void WalkMore(IStateWalker walker)
    {
    }
}

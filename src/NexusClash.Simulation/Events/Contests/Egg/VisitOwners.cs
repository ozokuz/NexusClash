using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Events.Stories;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Movement;

namespace NexusClash.Simulation.Events.Contests.Egg;

/// <summary>
/// The <paramref name="Mother"/> follows the smell of the Egg that was sold: she goes from owner to owner, in the order in which they had it, and each loses the building nearest to where she stands, but no HQ. Whoever has it now can
/// still say sorry with <paramref name="Apology"/> at the place of the event before she is there, and loses nothing.
/// </summary>
/// <param name="Reach">How near an HQ she is there, in metres.</param>
/// <param name="LookSeconds">How long she stays with each.</param>
public sealed record VisitOwners(DefinitionId Mother, float Reach, int LookSeconds, GoodAmount Apology, int PerTrip) : ContestRules
{
    internal override IEnumerable<DefinitionId> Walkers => [Mother];

    internal override bool CanBeMet(IReadOnlySet<DefinitionId> goods) => goods.Contains(Apology.Good);

    internal override Contest Create() => new VisitOwnersContest(this);

    internal override void RequireSane(string owner, MatchModeRecord mode) => Require(mode.Events?.Open != null && Reach > 0f && LookSeconds >= 1 && Apology.Amount >= 1 && PerTrip >= 1, owner);
}

/// <summary>What the mother in a <see cref="VisitOwners"/> does.</summary>
public enum SearchPhase
{
    Walks = 0,
    Looks = 1,
    Over = 2,
}

/// <summary>Its parts are the mother, with whom she goes to, the heap of meat, and then the owners in their order, with what each lost. A Side's score is the meat it brought.</summary>
internal sealed class VisitOwnersContest(VisitOwners rules) : FieldContest, ITakesDeliveries
{
    private const int Walks = (int)SearchPhase.Walks;
    private const int Looks = (int)SearchPhase.Looks;
    private const int Over = (int)SearchPhase.Over;

    private const int Heap = 1;
    private const int FirstOwner = 2;

    private EntityId _mother;
    private int _at;

    public int PerTrip => rules.PerTrip;

    public override bool IsDecided => Phase == Over;

    private bool IsSorry => Parts[Heap].Count >= rules.Apology.Amount;

    public override void Open(IEventHost host)
    {
        EggStory story = host.StoryAs<EggStory>();
        _mother = host.SendOut(rules.Mother, host.Places[0]);
        Parts.Add(new FieldPart(host.Places[0]));
        Parts.Add(new FieldPart(host.Places[0], Side: story.Owner, Good: rules.Apology.Good, Most: story.Owner != null ? rules.Apology.Amount : 0));
        Parts.AddRange(story.Owners.Select(owner => new FieldPart(host.HomeOf(owner) ?? host.Places[0], Side: owner)));
        Head(host);
    }

    public bool Wants(IEventHost host, DefinitionId good) => good == rules.Apology.Good;

    public int RoomFor(IEventHost host, SideId side, DefinitionId good) => IsDecided || Parts[Heap].Side != side ? 0 : Parts[Heap].Most - Parts[Heap].Count;

    public void Take(IEventHost host, SideId side, DefinitionId good, int amount)
    {
        Parts[Heap] = Parts[Heap] with { Count = Parts[Heap].Count + amount };
        Score(side, amount);
    }

    public override void Tick(IEventHost host)
    {
        if (IsDecided)
        {
            return;
        }

        Vector3 place = host.PlaceOf(_mother) ?? Parts[0].Place;
        Parts[0] = Parts[0] with { Place = place };
        if (Phase == Looks)
        {
            if (IsPhaseOver(host))
            {
                Visit(host, place);
                _at++;
                Head(host);
            }

            return;
        }

        if (_at >= Parts.Count - FirstOwner)
        {
            End(host);
        }
        else if (Parts[FirstOwner + _at].Side is SideId next && (host.IsOut(next) || host.HomeOf(next) is not Vector3 home))
        {
            // Nobody lives there any more.
            _at++;
            Head(host);
        }
        else if (host.PlaceOf(_mother) == null || UnitMover.FlatDistance(place, Parts[FirstOwner + _at].Place) <= rules.Reach)
        {
            Begin(host, Looks, rules.LookSeconds);
        }
    }

    private void Head(IEventHost host)
    {
        Begin(host, Walks);
        if (_at < Parts.Count - FirstOwner)
        {
            Parts[0] = Parts[0] with { Side = Parts[FirstOwner + _at].Side };
            host.Direct(_mother, NeutralGoal.Stand(host.OpenPlaceNear(Parts[FirstOwner + _at].Place)));
        }
    }

    private void Visit(IEventHost host, Vector3 place)
    {
        FieldPart owner = Parts[FirstOwner + _at];
        bool isForgiven = IsSorry && owner.Side == Parts[Heap].Side;
        int lost = isForgiven || owner.Side is not SideId side ? 0 : host.FellBuildings(side, place, 1);
        Parts[FirstOwner + _at] = owner with { State = 1, Count = lost };
    }

    /// <summary>She was slower than the clock: those she didn't reach have her at the door all the same.</summary>
    public override void Close(IEventHost host)
    {
        for (; !IsDecided && _at < Parts.Count - FirstOwner; _at++)
        {
            Visit(host, Parts[FirstOwner + _at].Place);
        }

        if (!IsDecided)
        {
            End(host);
        }
    }

    private void End(IEventHost host)
    {
        EggStory story = host.StoryAs<EggStory>();
        story.Note(host.Event, StoryDeed.MotherGotEggBack, IsSorry ? Parts[Heap].Side : null);
        story.End(host);
        host.SendAway(_mother);
        Parts[0] = Parts[0] with { Side = null };
        Begin(host, Over);
    }

    protected override void WalkMore(IStateWalker walker)
    {
        walker.Walk(ref _mother);
        walker.Walk(ref _at);
    }
}

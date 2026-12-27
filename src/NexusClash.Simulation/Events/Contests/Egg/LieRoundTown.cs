using System.Collections.Generic;
using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Events.Stories;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Movement;

namespace NexusClash.Simulation.Events.Contests.Egg;

/// <summary>
/// The <paramref name="Mother"/> comes in the Omen for the child that was hauled home. If it is well she lies down round the town, and no Storm reaches that; in the morning she leaves <paramref name="Scales"/> before the HQ and
/// <paramref name="Renown"/>. If it isn't she takes it with her, and the <paramref name="Felled"/> buildings nearest to where she stood.
/// </summary>
/// <param name="Reach">How near the HQ she is there, in metres.</param>
public sealed record LieRoundTown(DefinitionId Mother, float Reach, GoodAmount Scales, int Renown, int Felled) : ContestRules
{
    internal override IEnumerable<DefinitionId> Walkers => [Mother];

    internal override IEnumerable<GoodAmount> Goods => [Scales];

    internal override Contest Create() => new LieRoundTownContest(this);

    internal override ContestRules WithPrize(int perMille) => this with { Scales = Prize.Of(Scales, perMille), Renown = Prize.Of(Renown, perMille) };

    internal override void RequireSane(string owner, MatchModeRecord mode) => Require(
        mode is { Events.Open: not null, Weather: not null } && Reach > 0f && Scales.Amount >= 1 && Renown >= 0 && Felled >= 0, owner);
}

/// <summary>What the mother does: the phase, and the state of her own part, which is the only one.</summary>
public enum MotherPhase
{
    Comes = 0,
    LiesDown = 1,
    Gone = 2,
}

/// <summary>She walks from the middle of the Map, and looks once she is there. Until then everything can still go well.</summary>
internal sealed class LieRoundTownContest(LieRoundTown rules) : FieldContest
{
    /// <summary>How far before the HQ the scales lie, in metres.</summary>
    private const float BeforeHq = 5f;

    private EntityId _mother;

    public override bool IsDecided => Phase == (int)MotherPhase.Gone;

    public override void Open(IEventHost host)
    {
        _mother = host.SendOut(rules.Mother, host.Places[0]);
        Parts.Add(new FieldPart(host.Places[0], Side: host.StoryAs<EggStory>().Owner));
        Head(host);
    }

    private void Head(IEventHost host)
    {
        if (Parts[0].Side is SideId owner && host.HomeOf(owner) is Vector3 home)
        {
            host.Direct(_mother, NeutralGoal.Stand(host.OpenPlaceNear(home)));
        }
    }

    public override void Tick(IEventHost host)
    {
        EggStory story = host.StoryAs<EggStory>();
        if (IsDecided)
        {
            return;
        }

        if (story.Owner is not SideId owner)
        {
            // Nobody has it any more. She finds it on its way to the crater.
            Leave(host, story, StoryDeed.MotherTookChildHome, null);
            return;
        }

        // One that somebody managed to kill comes back for the child all the same: she was only stunned.
        Vector3 place = host.PlaceOf(_mother) ?? Parts[0].Place;
        Parts[0] = Parts[0] with { Place = place, Side = owner };
        if (Phase == (int)MotherPhase.Comes && (host.PlaceOf(_mother) == null || host.HomeOf(owner) is not Vector3 home || UnitMover.FlatDistance(place, home) <= rules.Reach))
        {
            Meet(host, story, owner, place);
        }
    }

    private void Meet(IEventHost host, EggStory story, SideId owner, Vector3 place)
    {
        if (story.IsWell(host))
        {
            story.Shelter();
            Turn(host, MotherPhase.LiesDown);
            return;
        }

        host.FellBuildings(owner, place, rules.Felled);
        Leave(host, story, StoryDeed.MotherAngry, owner);
    }

    /// <summary>The Storm is over: if she lay there all night she is thankful now.</summary>
    public override void Close(IEventHost host)
    {
        EggStory story = host.StoryAs<EggStory>();
        if (IsDecided)
        {
            return;
        }

        if (story.Owner is not SideId owner)
        {
            Leave(host, story, StoryDeed.MotherTookChildHome, null);
            return;
        }

        if (Phase == (int)MotherPhase.Comes)
        {
            Meet(host, story, owner, Parts[0].Place);
        }

        if (IsDecided)
        {
            return;
        }

        if (host.HomeOf(owner) is Vector3 home)
        {
            host.Lay([rules.Scales], host.OpenPlaceNear(home + new Vector3(0f, 0f, BeforeHq)));
        }

        Honour(host, owner, rules.Renown);
        Score(owner, 1);
        Leave(host, story, StoryDeed.MotherThankful, owner);
    }

    private void Leave(IEventHost host, EggStory story, StoryDeed deed, SideId? side)
    {
        story.Note(host.Event, deed, side);
        story.End(host);
        host.SendAway(_mother);
        Turn(host, MotherPhase.Gone);
    }

    private void Turn(IEventHost host, MotherPhase phase)
    {
        Begin(host, (int)phase);
        Parts[0] = Parts[0] with { State = (int)phase };
    }

    protected override void WalkMore(IStateWalker walker) => walker.Walk(ref _mother);
}

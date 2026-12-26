using System.Collections.Generic;
using System.Linq;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Fog;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Statecraft;

namespace NexusClash.Simulation.Matches;

/// <summary>
/// Paid ears (<see cref="BuyEars"/>): somebody in a rival's building who tells what lies there, what is made and what is studied. A rival who has the building looked through finds every ear in
/// it, and says from then on what each of them hears. Whose ear was found isn't told, and nothing gives a story away: it is made of what the owner chose and of nothing else.
/// </summary>
public sealed partial class Match
{
    private readonly List<EarState> _ears = [];

    /// <summary>Every ear, in the order they were bought.</summary>
    internal IReadOnlyList<EarState> Ears => _ears;

    /// <summary>The rule for ears that this mode has, whoever knows it; null for none.</summary>
    internal BuyEars? EarsOfMode => EffectOfMode<BuyEars>();

    /// <summary>The first effect of type <typeparamref name="T"/> among all technologies that everybody can learn: for what a rule says to those too who don't know it.</summary>
    private T? EffectOfMode<T>()
        where T : CardEffect
    {
        foreach (TechnologyRecord technology in Mode.Research?.Technologies ?? [])
        {
            foreach (CardEffect effect in technology.Effects)
            {
                if (effect is T found)
                {
                    return found;
                }
            }
        }

        return null;
    }

    /// <summary>True for a building in which there is anything to hear: Goods, work or study.</summary>
    internal bool CanHaveEar(BuildingState building) => building.IsStanding && building.Side != SideId.Neutral && _stores?.At(building.Id) != null;

    private EarState? EarIn(EntityId building, SideId owner) => _ears.Find(ear => ear.Building == building && ear.Owner == owner);

    /// <summary>Puts an ear of <paramref name="owner"/> into <paramref name="building"/>, seen or not, for a stage of a match. It wants its pay from then on.</summary>
    internal void StageEar(SideId owner, EntityId building) =>
        _ears.Add(new EarState { Owner = owner, Building = building, PaidUntil = _tick + TicksOf(EarsOfMode!.EverySeconds) });

    private OrderRejection SubmitEarOrder(SideId issuer, MatchOrder order) => order.Kind switch
    {
        MatchOrderKind.BuyEar => BuyEar(issuer, order.Target),
        MatchOrderKind.EndEar => _ears.RemoveAll(ear => ear.Building == order.Target && ear.Owner == issuer) > 0 ? OrderRejection.None : OrderRejection.InvalidTarget,
        MatchOrderKind.SearchForEars => SearchForEars(issuer, order.Target),
        _ => TellEar(issuer, order),
    };

    private OrderRejection BuyEar(SideId issuer, EntityId target)
    {
        if (LearnedEffect<BuyEars>(issuer) is not BuyEars rule)
        {
            return OrderRejection.NeedsTechnology;
        }

        if (!Fog.HasDiscovered(issuer, target))
        {
            return OrderRejection.InvalidTarget;
        }

        if (!Fog.IsVisibleTo(issuer, target))
        {
            return OrderRejection.TargetNotVisible;
        }

        if (!_buildingsById.TryGetValue(target, out BuildingState? building) || AreAllies(issuer, building.Side) || !CanHaveEar(building))
        {
            return OrderRejection.NothingToHear;
        }

        if (EarIn(target, issuer) != null)
        {
            return OrderRejection.AlreadySet;
        }

        if (_ears.Count(ear => ear.Owner == issuer) >= rule.Most)
        {
            return OrderRejection.TooManyEars;
        }

        if (!ChargeForBuilding(issuer, GoodsContext.SideWide, rule.Price))
        {
            return OrderRejection.NotAffordable;
        }

        _ears.Add(new EarState { Owner = issuer, Building = target, PaidUntil = _tick + TicksOf(rule.EverySeconds) });
        return OrderRejection.None;
    }

    private OrderRejection SearchForEars(SideId issuer, EntityId target)
    {
        OrderRejection rejection = ValidateOwnBuilding(issuer, target, out BuildingState? building);
        if (rejection != OrderRejection.None)
        {
            return rejection;
        }

        if (EarsOfMode is not BuyEars rule || !CanHaveEar(building!))
        {
            return OrderRejection.NothingToHear;
        }

        if (!ChargeForBuilding(issuer, GoodsContext.SideWide, rule.SearchCost))
        {
            return OrderRejection.NotAffordable;
        }

        int found = 0;
        foreach (EarState ear in _ears)
        {
            if (ear.Building == target && !ear.IsFound)
            {
                ear.IsFound = true;
                found++;
            }
        }

        _tickEvents.Add(new EarNews(_tick, issuer, building!.Position, target, found > 0 ? EarNewsKind.Found : EarNewsKind.NothingFound));
        return OrderRejection.None;
    }

    /// <summary><paramref name="building"/> has a new owner, who has found nobody in there yet and told nobody what to say.</summary>
    private void ForgetEarsFoundIn(EntityId building)
    {
        foreach (EarState ear in _ears)
        {
            if (ear.Building == building)
            {
                (ear.IsFound, ear.Story) = (false, EarStory.Truth);
            }
        }
    }

    private OrderRejection TellEar(SideId issuer, MatchOrder order)
    {
        OrderRejection rejection = ValidateOwnBuilding(issuer, order.Target, out _);
        if (rejection != OrderRejection.None)
        {
            return rejection;
        }

        if (EarIn(order.Target, order.EarOwner) is not { IsFound: true } ear)
        {
            return OrderRejection.InvalidTarget;
        }

        EarStory story = order.Story;
        bool isSane = story.Kind switch
        {
            EarStoryKind.Truth or EarStoryKind.Nothing => story is { What: null, Amount: 0 },
            EarStoryKind.Good => story.What is DefinitionId good && _stores!.Has(good) && story.Amount > 0 && story.Amount <= EarsOfMode?.MostTold,
            EarStoryKind.Study => story.What is DefinitionId technology && ResearchOf(issuer)?.Tree.NumberOf(technology) != null && story.Amount == 0,
            _ => false,
        };
        if (!isSane)
        {
            return OrderRejection.InvalidOrder;
        }

        ear.Story = story;
        return OrderRejection.None;
    }

    /// <summary>In every tick: whoever isn't paid leaves, and so does whoever has lost the building.</summary>
    private void TickEars()
    {
        for (int i = _ears.Count - 1; i >= 0; i--)
        {
            EarState ear = _ears[i];
            bool isThere = _buildingsById.TryGetValue(ear.Building, out BuildingState? building) && CanHaveEar(building) && !AreAllies(ear.Owner, building.Side);
            if (isThere && _tick < ear.PaidUntil)
            {
                continue;
            }

            if (isThere && LearnedEffect<BuyEars>(ear.Owner) is BuyEars rule && ChargeForBuilding(ear.Owner, GoodsContext.SideWide, rule.Price))
            {
                ear.PaidUntil += TicksOf(rule.EverySeconds);
                continue;
            }

            _ears.RemoveAt(i);
            _tickEvents.Add(new EarNews(_tick, ear.Owner, building?.Position ?? HqPlaceOf(ear.Owner), ear.Building, isThere ? EarNewsKind.Unpaid : EarNewsKind.BuildingLost));
        }
    }

    /// <summary>What <paramref name="side"/> sees now of the colonies of its rivals.</summary>
    private void LookIntoColonies(SideId side)
    {
        if (!WantsDeed(side, DeedKind.SeeRivalColony))
        {
            return;
        }

        using FogOfWar.StillScope still = Fog.WhileNothingMoves();
        foreach (SideId rival in _sides)
        {
            if (!AreAllies(side, rival) && _buildings.Exists(building => building.Side == rival && CanHaveEar(building) && Fog.IsVisibleTo(side, building.Id)))
            {
                NoteDeed(side, DeedKind.SeeRivalColony, of: (int)rival + 1, what: (int)rival + 1);
            }
        }
    }

    private void WalkEars(IStateWalker walker) => WalkList(walker, _ears, ear =>
    {
        EarState walked = ear ?? new EarState();
        walked.Walk(walker);
        return walked;
    });
}

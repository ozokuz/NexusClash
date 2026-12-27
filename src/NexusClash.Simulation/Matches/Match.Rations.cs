using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Weather;

namespace NexusClash.Simulation.Matches;

/// <summary>Rations (<see cref="SetRations"/>): a Side gives its people less or more than usual, for good or bad mood, and stands by that until the next Calm.</summary>
public sealed partial class Match
{
    private static readonly RationStepRecord _usualRations = new();
    private CustomsState[]? _customs;

    /// <summary>What <paramref name="side"/> has decided for its people; null for one that can decide nothing.</summary>
    private CustomsState? CustomsOf(SideId side) => !HasKnowHow || side == SideId.Neutral ? null : (_customs ??= CreateCustoms())[(int)side];

    private CustomsState[] CreateCustoms()
    {
        var customs = new CustomsState[_sides.Count];
        for (int i = 0; i < customs.Length; i++)
        {
            customs[i] = new CustomsState(_sides.Count);
        }

        return customs;
    }

    private void WalkCustoms(IStateWalker walker)
    {
        foreach (SideId side in _sides)
        {
            CustomsOf(side)!.Walk(walker);
        }
    }

    /// <summary>The first effect of type <typeparamref name="T"/> that works for <paramref name="side"/> now, of its cards or of what it has learned; null without one. Cheap enough for every tick.</summary>
    internal T? LearnedEffect<T>(SideId side)
        where T : CardEffect
    {
        if (_cards.Count > 0)
        {
            foreach (T effect in EffectsFor<T>(side))
            {
                return effect;
            }

            return null;
        }

        foreach (CardEffect effect in LearnedBy(side))
        {
            if (effect is T found)
            {
                return found;
            }
        }

        return null;
    }

    /// <summary>The number of the step <paramref name="side"/> gives now; null for one that has no choice.</summary>
    internal int? RationStepOf(SideId side) => LearnedEffect<SetRations>(side) is SetRations rations ? rations.Usual + CustomsOf(side)!.Rations : null;

    /// <summary>What <paramref name="side"/> gives its people now.</summary>
    internal RationStepRecord RationsOf(SideId side) =>
        CustomsOf(side) is { Rations: not 0 } customs && LearnedEffect<SetRations>(side) is SetRations rations ? rations.Steps[rations.Usual + customs.Rations] : _usualRations;

    /// <summary>How many ticks nearer to the next meal this one brings people of <paramref name="side"/> who use up <paramref name="ticks"/> of a usual one.</summary>
    private int RationedTicks(SideId side, int ticks)
    {
        int use = RationsOf(side).UsePerMille;
        return use == 1000 ? ticks : (int)(((_tick + 1) * ticks * use / 1000) - (_tick * ticks * use / 1000));
    }

    /// <summary>True for a building with the sign of its Side's rations at the door: people get theirs there.</summary>
    internal bool ShowsRations(BuildingState building) =>
        building.IsStanding && RationStepOf(building.Side) != null && ((Eats(building.Side) && _stores?.At(building.Id)?.Table != null) || IsCharger(building));

    /// <summary>What <paramref name="building"/> shows of what its Side has decided for its people, and of what they have done to it.</summary>
    private TechnologySet CustomsShownBy(BuildingState building, ResearchTree tree) =>
        (CustomsOf(building.Side) is { Rations: not 0 } && ShowsRations(building) ? tree.With<SetRations>() : default)
            .Or(building.KnowHow.CellarPlaces > 0 ? tree.With<DigCellars>() : default)
            .Or(building.KnowHow.Posted > 0 ? tree.With<PostFighters>() : default)
            .Or(IsHq(building) && SecondsOfLevy(building.Side) != null ? tree.With<ArmWorkers>() : default)
            .Or(PromisedAt(building.Id)?.By == building.Side ? tree.With<PromiseGoods>() : default);

    private OrderRejection ChooseRations(SideId issuer, MatchOrder order)
    {
        if (LearnedEffect<SetRations>(issuer) is not SetRations rations)
        {
            return OrderRejection.NeedsTechnology;
        }

        if (order.Value < 0 || order.Value >= rations.Steps.Count)
        {
            return OrderRejection.InvalidOrder;
        }

        CustomsState customs = CustomsOf(issuer)!;
        if (rations.Usual + customs.Rations == order.Value)
        {
            return OrderRejection.AlreadySet;
        }

        if (PhaseFor(issuer) != WeatherPhase.Calm)
        {
            return OrderRejection.OnlyInTheCalm;
        }

        customs.Rations = order.Value - rations.Usual;
        return OrderRejection.None;
    }
}

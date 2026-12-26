using System.Collections.Generic;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Oaths;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Units;
using NexusClash.Simulation.Weather;

namespace NexusClash.Simulation.Matches;

/// <summary>
/// Oaths (<see cref="OathsRecord"/>). What counts for a sworn Oath is noted as it happens, and settled once a
/// tick after the dead have left (<see cref="TickOaths"/>). The tick an Oath is sworn in is the first of its
/// time, and what happens in the last still counts. Only what a Side's own Units and buildings do counts for it,
/// not its allies' or what is neutral; what the rules themselves destroy, as at a Defeat, is nobody's deed.
/// </summary>
public sealed partial class Match
{
    // In Seat order; null for a Side whose Faction swears none.
    private readonly SideOaths?[] _oaths;

    /// <summary>Where <paramref name="side"/> stands with its Oaths; null when its Faction swears none.</summary>
    public SideOaths? OathsOf(SideId side)
    {
        for (int i = 0; i < _sides.Count; i++)
        {
            if (_sides[i] == side)
            {
                return _oaths[i];
            }
        }

        return null;
    }

    /// <summary>True when <paramref name="side"/> has a finished building to swear at.</summary>
    internal bool CanSwear(SideId side)
    {
        DefinitionId? place = FactionOf(side).Oaths?.SwornAt;
        foreach (BuildingState building in _buildings)
        {
            if (building.Side == side && building.Definition == place && building.IsOperational)
            {
                return true;
            }
        }

        return false;
    }

    private OrderOutcome SubmitChoose(SideId issuer, MatchOrder order, OrderTag tag)
    {
        OrderRejection rejection = SwearOath(issuer, order.Definition);
        return OrderOutcome.Of(tag, order.Kind, rejection);
    }

    private OrderRejection SwearOath(SideId side, DefinitionId? choice)
    {
        if (OathsOf(side) is not SideOaths state || FactionOf(side).Oaths?.OathOf(choice) is not OathRecord oath || !Offers(state, oath.Id))
        {
            return OrderRejection.NotOffered;
        }

        if (!CanSwear(side))
        {
            return OrderRejection.NeedsRuleBuilding;
        }

        state.Swear(oath);
        return OrderRejection.None;
    }

    /// <summary>Changes the Oath <paramref name="side"/> has sworn for the <paramref name="choice"/>th of the others offered with it; that needs no building, as a sworn Oath doesn't.</summary>
    private OrderRejection ChangeSwornOath(SideId side, int choice)
    {
        if (OathsOf(side) is not { Sworn: not null } state)
        {
            return OrderRejection.NoOathToChange;
        }

        if (state.HasChanged)
        {
            return OrderRejection.OathAlreadyChanged;
        }

        if (choice < 1 || choice > state.Others.Count || FactionOf(side).Oaths?.OathOf(state.Others[choice - 1]) is not OathRecord oath)
        {
            return OrderRejection.NotOffered;
        }

        state.Change(oath);
        return OrderRejection.None;
    }

    /// <summary>The share of its time a broken Oath weakens <paramref name="side"/> for: less while its Hero lives, inside a building too, and has a way about it.</summary>
    internal float WeakTimeFactorOf(SideId side) =>
        LivingUnitOf(HeroOf(side)) is { IsAlive: true } hero && HeroRecordOf(hero).EffectOf<ShorterOathPenalty>() is ShorterOathPenalty shorter ? shorter.TimeFactor : 1f;

    private static bool Offers(SideOaths state, DefinitionId oath)
    {
        foreach (DefinitionId offer in state.Offers)
        {
            if (offer == oath)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Gives every Unit of a Side that broke its Oath the condition for it, those that joined since too.</summary>
    private void WeakenOathbreakers()
    {
        for (int i = 0; i < _sides.Count; i++)
        {
            if (_oaths[i] is not { WeakTicks: > 0 } || Factions[i].Oaths is not OathsRecord rule)
            {
                continue;
            }

            foreach (UnitState unit in _units)
            {
                if (unit.Side == _sides[i] && unit.IsAlive)
                {
                    unit.Conditions.Give(new UnitCondition(UnitConditionKind.DamageDealt, OneTickOfCondition, rule.BrokenDamageFactor), unit.Side);
                }
            }
        }
    }

    /// <summary>One tick of every Side's Oaths, in Seat order: the sworn one is kept, broken or goes on, and new ones are offered when it is time.</summary>
    private void TickOaths()
    {
        if (_outcome.IsOver)
        {
            return;
        }

        for (int i = 0; i < _sides.Count; i++)
        {
            if (_oaths[i] is not SideOaths state || Factions[i].Oaths is not OathsRecord rule)
            {
                continue;
            }

            SideId side = _sides[i];
            if (IsOutOfPlay(side))
            {
                state.Clear();
                continue;
            }

            state.PassTime(WeakTimeFactorOf(side));
            if (rule.OathOf(state.Sworn) is OathRecord oath)
            {
                Settle(side, state, rule, oath);
            }
            else if (state.RestTicks == 0 && state.Offers.Count == 0 && CanSwear(side))
            {
                OfferOaths(state, rule);
            }
        }
    }

    private void Settle(SideId side, SideOaths state, OathsRecord rule, OathRecord oath)
    {
        bool isLastTick = state.TicksLeft == 0;
        bool kept;
        switch (oath.Task)
        {
            case OathTask.LoseNobody:
                kept = isLastTick && !state.LostUnit && state.Count > 0;
                break;
            case OathTask.HoldGround:
                state.Count = CountForwardFighters(side);
                state.HeldTicks = state.Count >= oath.Count ? state.HeldTicks + 1 : 0;
                kept = state.HeldTicks >= SideOaths.TicksOf(oath.HoldSeconds);
                break;
            default:
                kept = state.Count >= oath.Count;
                break;
        }

        if (kept)
        {
            Goods.Deposit(side, GoodsContext.SideWide, rule.Good, oath.Reward);
        }
        else if (isLastTick || (oath.Task == OathTask.LoseNobody && state.LostUnit))
        {
            state.WeakTicks = SideOaths.TicksOf(rule.BrokenSeconds);
        }
        else
        {
            return;
        }

        state.End(kept, SideOaths.TicksOf(rule.SecondsBetween));
    }

    /// <summary>Draws different Oaths from the rule's list on the match RNG.</summary>
    private void OfferOaths(SideOaths state, OathsRecord rule)
    {
        List<OathRecord> left = [.. rule.Oaths];
        for (int i = 0; i < rule.Offers && left.Count > 0; i++)
        {
            int drawn = (int)(Random.NextDouble() * left.Count);
            state.Offer(left[drawn].Id);
            left.RemoveAt(drawn);
        }
    }

    /// <summary>How many Combat units of <paramref name="side"/> on the ground stand closer to a finished enemy HQ its Side knows of than to every one of its own. Everyone is told the number, so an HQ still hidden mustn't change it.</summary>
    private int CountForwardFighters(SideId side)
    {
        int count = 0;
        foreach (UnitState unit in _units)
        {
            if (unit.Side == side && unit.IsAlive && unit.IsCombatUnit && IsForward(unit))
            {
                count++;
            }
        }

        return count;
    }

    private bool IsForward(UnitState unit)
    {
        float own = float.PositiveInfinity;
        float enemy = float.PositiveInfinity;
        foreach (BuildingState building in _buildings)
        {
            if (!building.IsAlive || building.IsUnderConstruction || !IsHq(building))
            {
                continue;
            }

            float distance = DistanceToEdge(building, unit.Position);
            if (building.Side == unit.Side)
            {
                own = SimMath.Min(own, distance);
            }
            else if (!AreAllies(building.Side, unit.Side) && KnowsHq(unit.Side, building))
            {
                enemy = SimMath.Min(enemy, distance);
            }
        }

        return enemy < own;
    }

    /// <summary>True when <paramref name="side"/> knows of <paramref name="hq"/>: a Side's starting one, or one its Team found.</summary>
    internal bool KnowsHq(SideId side, BuildingState hq) => hq.Id == StartingHqOf(hq.Side) || Fog.HasDiscovered(side, hq.Id);

    /// <summary>Notes that <paramref name="by"/> took <paramref name="hp"/> off something of <paramref name="victim"/>.</summary>
    private void NoteHurt(SideId? by, SideId victim, int hp)
    {
        if (hp > 0 && victim != SideId.Neutral && Counting(by, OathTask.LoseNobody) is SideOaths state && !AreAllies(by!.Value, victim))
        {
            state.Count = 1;
        }
    }

    /// <summary>Notes that <paramref name="by"/> killed <paramref name="unit"/>.</summary>
    private void NoteDefeated(SideId? by, UnitState unit)
    {
        NoteDeedBy(by, unit.Side, DeedKind.LoseUnitInFight);
        if (unit.IsCombatUnit && unit.Side != SideId.Neutral && Counting(by, OathTask.DefeatCombatUnits) is SideOaths state && !AreAllies(by!.Value, unit.Side))
        {
            state.Count++;
        }
    }

    /// <summary>Notes that <paramref name="by"/> destroyed <paramref name="building"/>.</summary>
    private void NoteDestroyed(SideId? by, BuildingState building)
    {
        NoteDeedBy(by, building.Side, DeedKind.LoseBuildingToEnemy);
        if (building.Side != SideId.Neutral && Counting(by, OathTask.DestroyBuildings) is SideOaths state && !AreAllies(by!.Value, building.Side))
        {
            state.Count++;
        }
    }

    private void NoteLost(SideId side)
    {
        NoteDeed(side, DeedKind.LoseUnit);
        if (MoodOf(side) is People.SideMood mood)
        {
            mood.Lost++;
        }

        if (Counting(side, OathTask.LoseNobody) is SideOaths state)
        {
            state.LostUnit = true;
        }
    }

    /// <summary>Notes that <paramref name="unit"/> just came out of its training with a new job.</summary>
    private void NoteRetrained(UnitState unit)
    {
        if (unit.IsCombatUnit && Counting(unit.Side, OathTask.RetrainFighters) is SideOaths state)
        {
            state.Count++;
        }
    }

    private void NoteFinished(SideId side)
    {
        if (Counting(side, OathTask.FinishBuildings) is SideOaths state)
        {
            state.Count++;
        }
    }

    /// <summary>The Oaths of <paramref name="side"/> when the one it has sworn is a <paramref name="task"/>; null otherwise.</summary>
    private SideOaths? Counting(SideId? side, OathTask task) =>
        side is SideId by && OathsOf(by) is { Sworn: { } sworn } state && FactionOf(by).Oaths?.OathOf(sworn)?.Task == task ? state : null;

    private void WalkOaths(IStateWalker walker)
    {
        foreach (SideOaths? state in _oaths)
        {
            state?.Walk(walker);
        }
    }
}

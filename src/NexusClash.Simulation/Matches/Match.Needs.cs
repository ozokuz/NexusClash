using System.Collections.Generic;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.People;
using NexusClash.Simulation.Power;
using NexusClash.Simulation.Units;

namespace NexusClash.Simulation.Matches;

/// <summary>
/// What the Units of a Faction want besides food (<see cref="FactionRecord.Needs"/>), and how much of it their Side has. The mood, the Tiers, the reasons and the screens
/// all ask <see cref="NeedOf(SideId, NeedKind)"/>, so another kind is one more line there. Meals have their own clock in Match.Meals.cs, and Goods used on Units in Match.Care.cs.
/// </summary>
public sealed partial class Match
{
    /// <summary>How <paramref name="side"/> stands with <paramref name="kind"/>; null when its Units don't want that, or nothing in this world and mode asks for it.</summary>
    internal NeedState? NeedOf(SideId side, NeedKind kind) => side == SideId.Neutral || FactionOf(side).NeedFor(kind) is not NeedRecord need ? null : kind switch
    {
        NeedKind.Food => FoodOf(side) is FoodState food ? new NeedState(food.Eaters - food.Hungry, food.Eaters) : null,
        NeedKind.Charge => Mode.Batteries != null ? CountCharge(side) : null,
        NeedKind.DryPlace => _weather != null && IsEverWet(Environment.Storm!) ? CountDryPlaces(side) : null,
        NeedKind.Care => CountCare(side, need),
        NeedKind.Air => Environment.Air != null ? CountAir(side) : null,
        _ => null,
    };

    /// <summary>True once <paramref name="side"/> has come as far as <paramref name="need"/> counts from.</summary>
    private bool IsNeedOn(SideId side, NeedRecord need)
    {
        if (need.FromTier is not DefinitionId from || TierStateOf(side) is not { } state)
        {
            return true;
        }

        ValueList<TierRecord> tiers = RightsOf(side).Tiers;
        for (int i = 0; i <= state.Tier && i < tiers.Count; i++)
        {
            if (tiers[i].Id == from)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// For how many Units of <paramref name="side"/> with a battery there is charge: as many as its pads with power keep going, the walks there not counted, and
    /// no more than aren't flat. An HQ that is closed for a new Tier counts all the same: it opens again before anybody runs flat.
    /// </summary>
    private NeedState CountCharge(SideId side)
    {
        int robots = 0;
        int flat = 0;
        int shortest = int.MaxValue;
        foreach (List<UnitState> units in new[] { _units, _unitsInside })
        {
            foreach (UnitState unit in units)
            {
                if (unit.Side == side && unit.IsAlive && unit.Battery is BatteryState battery)
                {
                    robots++;
                    flat += battery.IsFlat ? 1 : 0;
                    shortest = SimMath.Min(shortest, Definitions.GetUnit(unit.Definition).Battery?.WorkSeconds ?? shortest);
                }
            }
        }

        if (robots == 0)
        {
            return default;
        }

        float kept = 0f;
        foreach (BuildingState building in _buildings)
        {
            if (building.Side == side && building.IsStanding && ChargingOf(building) is ChargingRecord pads)
            {
                kept += pads.Pads * (ChargeShareOf(building) / (float)PowerState.Full) * shortest / pads.Seconds;
            }
        }

        return new NeedState(SimMath.Min(robots - flat, (int)kept), robots);
    }

    /// <summary>True when some Hazard of <paramref name="storm"/> does more to those who want a dry place than to others.</summary>
    private static bool IsEverWet(StormRecord storm)
    {
        foreach (HazardRecord hazard in storm.Hazards)
        {
            if (hazard.WetHarmPerMinute > 0 || hazard.ShortEverySeconds > 0)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>For how many people of <paramref name="side"/> there is a place inside: those of a crew have theirs where they work.</summary>
    private NeedState CountDryPlaces(SideId side)
    {
        int people = 0;
        int places = 0;
        foreach (UnitState unit in _units)
        {
            people += unit.Side == side && unit.IsAlive && MindsStorm(unit) ? 1 : 0;
        }

        foreach (UnitState unit in _unitsInside)
        {
            bool isMine = unit.Side == side && unit.IsAlive;
            people += isMine ? 1 : 0;
            places += isMine && unit.Refuge == null ? 1 : 0;
        }

        foreach (BuildingState building in SheltersFor(side))
        {
            places += building.IsStanding ? ShelterPlacesOf(building) : 0;
        }

        return new NeedState(SimMath.Min(places, people), people);
    }

    /// <summary>What <paramref name="side"/> lacks of what its Units want besides meals, for its mood. True when there is such a need, all of them count already and none is missing for anybody.</summary>
    private bool JudgeNeeds(SideId side, SideMood mood, List<MoodCause> causes)
    {
        bool hasAll = false;
        bool lacks = false;
        ValueList<NeedRecord> needs = FactionOf(side).Needs;
        for (int i = 0; i < needs.Count; i++)
        {
            NeedRecord need = needs[i];
            if (need.Kind == NeedKind.Food || NeedOf(side, need.Kind) is not NeedState state)
            {
                continue;
            }

            hasAll |= !need.IsTakenForGranted;
            lacks |= !IsNeedOn(side, need) || state.Missing > 0;
            if (IsNeedOn(side, need) && state.Missing > 0)
            {
                int steps = !IsMissing(need, state) ? 0 : -1 - (need.AddsUp ? mood.CyclesWithout(i) : 0);
                causes.Add(new MoodCause(MoodCauseKind.NeedMissing, steps, need.Choices.Count > 0 ? need.Choices[0].Good : null, state.Have, state.Want) { Wants = need.Kind });
            }
        }

        return hasAll && !lacks;
    }

    /// <summary>True when so many go without that it counts for the mood.</summary>
    internal static bool IsMissing(NeedRecord need, NeedState state) => state.Missing > 0 && state.Missing * 100 >= state.Want * need.MissingPercent;

    /// <summary>Notes which needs were missing when the match looked, for those that get worse with each cycle.</summary>
    private void NoteNeeds(SideId side, SideMood mood)
    {
        ValueList<NeedRecord> needs = FactionOf(side).Needs;
        for (int i = 0; i < needs.Count; i++)
        {
            if (needs[i].AddsUp && IsNeedOn(side, needs[i]) && NeedOf(side, needs[i].Kind) is NeedState state && IsMissing(needs[i], state))
            {
                mood.NoteWithout(i);
            }
        }
    }
}

/// <summary>How a Side stands with something its Units want: <paramref name="Have"/> of the <paramref name="Want"/> who want it have it.</summary>
public readonly record struct NeedState(int Have, int Want)
{
    /// <summary>How many go without.</summary>
    public int Missing => SimMath.Max(0, Want - Have);
}

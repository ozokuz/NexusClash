using System.Collections.Generic;
using System.Linq;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Glades;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Navigation;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Units;

namespace NexusClash.Simulation.Matches;

/// <summary>
/// Camps: how a crew answers a Glade. A Camp is a building like any other, so it is built, crewed, filled and hit as those are; what makes it one is a <see cref="GladeCamp"/> with a Choice and a bar. The bar fills while there is crew and
/// uses up the price as it does. The first that is full wins. A bar without a crew stands for a while, and whoever works for the same Choice meanwhile goes on from where it stood.
/// </summary>
public sealed partial class Match
{
    /// <summary>A bar counts thousandths of a tick.</summary>
    private const int WorkPerTick = 1000;

    internal bool IsCamp(DefinitionId building) => GladeRules?.Camp?.Building == building;

    /// <summary>The Glade with the Camp <paramref name="building"/>; null when that is none.</summary>
    internal GladeState? GladeOfCamp(EntityId building) => _glades.Find(glade => glade.CampAt(building) != null);

    /// <summary>The Camp of <paramref name="side"/> in <paramref name="glade"/>, finished or not; null without one.</summary>
    internal GladeCamp? CampOf(GladeState glade, SideId side) => glade.Camps.Find(camp => _buildingsById.TryGetValue(camp.Building, out BuildingState? building) && building.IsAlive && building.Side == side);

    /// <summary>How full the bar of <paramref name="camp"/> is, in thousandths.</summary>
    internal int FilledOf(GladeState glade, GladeCamp camp) => ContentOf(glade).Find(camp.Choice) is GladeChoiceRecord choice ? (int)((long)camp.Work * 1000 / WorkOf(glade, camp, choice)) : 0;

    private void NoteCamp(BuildingState building)
    {
        if (IsCamp(building.Definition) && _glades.Find(glade => glade.Screen.CellAt(building.Position) >= 0) is GladeState glade)
        {
            glade.Camps.Add(new GladeCamp(building.Id));
        }
    }

    private OrderOutcome SubmitGladeChoice(SideId issuer, MatchOrder order, OrderTag tag)
    {
        OrderRejection rejection = GladeRules == null ? OrderRejection.InvalidOrder
            : FindGlade(order.Target) is GladeState called ? ChooseForSurvey(issuer, called, order.Definition)
            : ChooseForCamp(issuer, order);
        return OrderOutcome.Of(tag, order.Kind, rejection);
    }

    private OrderRejection ChooseForCamp(SideId issuer, MatchOrder order)
    {
        OrderRejection rejection = ValidateOwnBuilding(issuer, order.Target, out BuildingState? building);
        if (rejection != OrderRejection.None)
        {
            return rejection;
        }

        if (GladeOfCamp(order.Target) is not GladeState glade || ContentOf(glade).Find(order.Definition) is not GladeChoiceRecord choice)
        {
            return OrderRejection.InvalidOrder;
        }

        GladeCamp camp = glade.CampAt(order.Target)!;
        bool byWay = order.Value == 1;
        rejection = !choice.IsPeaceful || order.Value is < 0 or > 1 ? OrderRejection.InvalidOrder
            : !building!.IsOperational ? OrderRejection.NotOperational
            : camp.Choice == choice.Id && camp.IsByWay == byWay ? OrderRejection.AlreadySet
            : byWay ? CheckChoiceByWay(glade, choice, issuer) : CheckChoice(glade, choice, issuer);
        if (rejection == OrderRejection.None)
        {
            ChooseAt(glade, camp, choice.Id, byWay);
        }

        return rejection;
    }

    /// <summary>Why <paramref name="side"/> can't give the answer <paramref name="choice"/> in <paramref name="glade"/> whatever it brings; none when it can.</summary>
    internal OrderRejection CheckChoice(GladeState glade, GladeChoiceRecord choice, SideId side) =>
        choice.Faction is DefinitionId faction && faction != FactionOf(side).Id ? OrderRejection.InvalidOrder
        : !CanStillChoose(glade, choice.Id, side) ? OrderRejection.ChoiceGone
        : choice.TalksTo is DefinitionId people && _gladeGrudges.Exists(grudge => grudge.Side == side && grudge.People == people) ? OrderRejection.TheyWontTalk
        : IsStormOn && WaitsOutStorm(choice) ? OrderRejection.StormIsOn
        : choice.NeedsSecondLane && !HasSecondLane(glade) ? OrderRejection.NeedsSecondLane
        : choice.Effects.Select(effect => effect.Check(this, side)).FirstOrDefault(why => why != OrderRejection.None);

    /// <summary>Sets what <paramref name="camp"/> is for. A partner goes on alone, and what the new Choice doesn't need can be fetched again.</summary>
    private void ChooseAt(GladeState glade, GladeCamp camp, DefinitionId? choice, bool byWay = false)
    {
        LeavePartner(glade, camp);
        BuildingState building = _buildingsById[camp.Building];
        camp.Choose(choice, byWay, ContentOf(glade).Find(choice) is GladeChoiceRecord chosen ? ScarceTo(building.Side, chosen) : null);
        FitTrays(building);
    }

    private void LeavePartner(GladeState glade, GladeCamp camp)
    {
        if (glade.CampAt(camp.Partner) is GladeCamp partner)
        {
            partner.Partner = EntityId.None;
            camp.Partner = EntityId.None;
            if (_buildingsById.TryGetValue(partner.Building, out BuildingState? building) && building.IsAlive)
            {
                SizeTrays(building);
            }
        }
    }

    /// <summary>What still has to be brought to the Camp <paramref name="building"/> for its Choice, with what is there already; nothing for another building.</summary>
    internal GoodAmounts CampNeedsOf(BuildingState building)
    {
        if (!IsCamp(building.Definition) || GladeOfCamp(building.Id) is not GladeState glade || glade.IsOver || glade.CampAt(building.Id) is not GladeCamp camp || ContentOf(glade).Find(camp.Choice) is not GladeChoiceRecord choice)
        {
            return [];
        }

        return [.. PriceAt(camp, choice).Select(price => price with { Amount = ShareOf(price.Amount, camp) - DueAt(ShareOf(price.Amount, camp), camp.Work, WorkOf(glade, camp, choice)) })];
    }

    private static int ShareOf(int amount, GladeCamp camp) => camp.Partner.IsNone ? amount : (amount + 1) / 2;

    /// <summary>How much of <paramref name="amount"/> a bar at <paramref name="work"/> of <paramref name="total"/> has used up: always enough for what it is.</summary>
    private static int DueAt(int amount, int work, int total) => (int)((((long)amount * SimMath.Min(work, total)) + total - 1) / total);

    /// <summary>How many of those inside <paramref name="camp"/> work.</summary>
    internal int CrewAt(GladeCamp camp)
    {
        if (!_buildingsById.TryGetValue(camp.Building, out BuildingState? building) || !building.IsOperational)
        {
            return 0;
        }

        int crew = 0;
        foreach (UnitState unit in _unitsInside)
        {
            crew += unit.Inside == building.Id && unit.IsAlive && unit.IsOfCrew && !IsRestingIn(building, unit) && !StartsLate(unit) ? 1 : 0;
        }

        return crew;
    }

    private void TickCamps(GladeState glade)
    {
        if (glade.Camps.Count == 0)
        {
            return;
        }

        foreach (GladeCamp gone in glade.Camps.Where(camp => !_buildingsById.TryGetValue(camp.Building, out BuildingState? building) || !building.IsAlive).ToArray())
        {
            LeavePartner(glade, gone);
            glade.Camps.Remove(gone);
        }

        GladeRecord content = ContentOf(glade);
        foreach (GladeCamp camp in glade.Camps)
        {
            GladeCamp? partner = glade.CampAt(camp.Partner);
            if (content.Find(camp.Choice) is not GladeChoiceRecord choice || (partner != null && partner.Building.CompareTo(camp.Building) < 0))
            {
                continue;
            }

            int crew = CrewAt(camp) + (partner == null ? 0 : CrewAt(partner));
            int least = SimMath.Max(1, choice.Crew);
            AddGladeWay? way = WayOf(camp);
            if (crew < least && IsQuiet(way) && camp.Work > 0 && crew + AwayFrom(camp) >= least)
            {
                // It waits for those who are at their meal.
                camp.LeftAt = _tick;
                continue;
            }

            if (crew < least && (choice.KeepsCrew || IsQuiet(way)) && camp.Work > 0)
            {
                Fill(camp, partner, 0);
                SizeTraysOf(camp, partner);
            }

            if (crew < least)
            {
                Sink(camp, partner);
                continue;
            }

            if (choice.MostCrew > 0 && crew > choice.MostCrew)
            {
                HurtCrewOf(camp, choice.MostCrew);
                crew = choice.MostCrew;
            }

            if (choice.NeedsStillness && camp.Work > 0 && glade.ClockEndsAt != null && IsAnybodyMovingIn(glade))
            {
                Fill(camp, partner, 0);
                glade.ClockEndsAt = _tick;
                return;
            }

            if (!IsRightWeather(choice))
            {
                camp.LeftAt = _tick;
                continue;
            }

            if (glade.IsAsleep && !IsQuiet(way))
            {
                WakeUp(glade);
                return;
            }

            GoOnFromOther(glade, camp, partner);
            int total = WorkOf(glade, camp, choice);
            int next = SimMath.Min(total, camp.Work + (WorkPerTick * SimMath.Min(crew, choice.KeepsCrew ? least : SimMath.Max(least, GladeRules!.Camp!.MostAtWork)) / least));
            Fill(camp, partner, TryPayUpTo(choice, camp, partner, next, total, out bool hasPaid) ? next : camp.Work);
            if (hasPaid)
            {
                // What is used up isn't brought again.
                SizeTraysOf(camp, partner);
            }

            if (camp.Work >= total && IsAnsweredWhenFull(glade, choice))
            {
                AnswerGlade(glade, choice, _buildingsById[camp.Building].Side, partner == null ? null : _buildingsById[partner.Building].Side, way);
                if (!glade.IsOver)
                {
                    // It can be given again, for the same price.
                    Fill(camp, partner, 0);
                    SizeTraysOf(camp, partner);
                    DropGoneChoices(glade);
                }

                return;
            }
        }
    }

    /// <summary>A bar without a crew stands for a while, and then goes down again.</summary>
    private void Sink(GladeCamp camp, GladeCamp? partner)
    {
        if (camp.Work > 0 && _tick - camp.LeftAt > TicksOf(GladeRules!.Camp!.StandsSeconds))
        {
            int left = SimMath.Max(0, camp.Work - WorkPerTick);
            camp.Work = left;
            if (partner != null)
            {
                partner.Work = left;
            }

            // What it takes to fill it again has to be brought again.
            if (left == 0 || _tick % TickRate.TicksPerSecond == 0)
            {
                SizeTraysOf(camp, partner);
            }
        }
    }

    private void Fill(GladeCamp camp, GladeCamp? partner, int work)
    {
        camp.Work = work;
        camp.LeftAt = _tick;
        if (partner != null)
        {
            partner.Work = work;
            partner.LeftAt = _tick;
        }
    }

    /// <summary>The crew of <paramref name="camp"/> goes on where another left off that worked for the same Choice: that one's bar becomes its own, with what was paid for it.</summary>
    private void GoOnFromOther(GladeState glade, GladeCamp camp, GladeCamp? partner)
    {
        GladeCamp? left = null;
        foreach (GladeCamp other in glade.Camps)
        {
            if (other != camp && other != partner && other.Choice == camp.Choice && other.IsByWay == camp.IsByWay && !IsQuiet(WayOf(camp)) && other.LeftAt < _tick - 1 && other.Work > (left?.Work ?? camp.Work))
            {
                left = other;
            }
        }

        if (left == null)
        {
            return;
        }

        Fill(camp, partner, left.Work);
        left.Work = 0;
        if (glade.CampAt(left.Partner) is GladeCamp leftPartner)
        {
            leftPartner.Work = 0;
        }

        SizeTraysOf(left, glade.CampAt(left.Partner));
        SizeTraysOf(camp, partner);
    }

    private void SizeTraysOf(GladeCamp camp, GladeCamp? partner)
    {
        SizeTrays(_buildingsById[camp.Building]);
        if (partner != null)
        {
            SizeTrays(_buildingsById[partner.Building]);
        }
    }

    /// <summary>Takes what filling the bar up to <paramref name="next"/> uses out of the trays, each partner its half; false and nothing taken when some of it isn't there.</summary>
    private bool TryPayUpTo(GladeChoiceRecord choice, GladeCamp camp, GladeCamp? partner, int next, int total, out bool hasPaid)
    {
        hasPaid = false;
        ValueList<GoodAmount> price = PriceAt(camp, choice);
        GoodAmounts due = [.. price.Select(each => each with { Amount = DueAt(ShareOf(each.Amount, camp), next, total) - DueAt(ShareOf(each.Amount, camp), camp.Work, total) }).Where(each => each.Amount > 0)];
        if (due.Count == 0)
        {
            return true;
        }

        BuildingState[] payers = [_buildingsById[camp.Building], .. partner == null ? [] : new[] { _buildingsById[partner.Building] }];
        if (!System.Array.TrueForAll(payers, payer => Goods.CanAfford(payer.Side, InTrayOf(payer), due)))
        {
            return false;
        }

        foreach (BuildingState payer in payers)
        {
            Goods.TryCharge(payer.Side, InTrayOf(payer), due);
        }

        hasPaid = true;
        return true;
    }

    private static GoodsContext InTrayOf(BuildingState building) => new(building.Id, building.Position) { Reach = GoodsReach.InTray };

    /// <summary>Nobody has anything more to do here: crews come out, and what is left in a Camp can be fetched again.</summary>
    private void CloseCamps(GladeState glade)
    {
        foreach (GladeCamp camp in glade.Camps)
        {
            if (!_buildingsById.TryGetValue(camp.Building, out BuildingState? building) || !building.IsAlive)
            {
                // The answer took it as well.
                continue;
            }

            ChooseAt(glade, camp, null);
            foreach (UnitState unit in UnitsInsideOf(building.Id))
            {
                ClearOrders(unit);
                unit.Queue.Clear();
                LeaveBuilding(unit, building);
            }
        }
    }

    /// <summary>A Camp whose Choice the clock took away is for nothing until its Side says so.</summary>
    private void DropGoneChoices(GladeState glade)
    {
        foreach (GladeCamp camp in glade.Camps)
        {
            if (camp.Choice is DefinitionId choice && !CanStillChoose(glade, choice, _buildingsById.TryGetValue(camp.Building, out BuildingState? building) ? building.Side : null))
            {
                ChooseAt(glade, camp, null);
            }
        }
    }

    /// <summary>Why <paramref name="side"/> and <paramref name="other"/> can't share <paramref name="choice"/> in the Glade called <paramref name="id"/>; none when they can.</summary>
    private OrderRejection CheckShare(SideId side, SideId other, DefinitionId choice, EntityId id)
    {
        if (FindGlade(id) is not GladeState glade || CampOf(glade, side) is not GladeCamp own || CampOf(glade, other) is not GladeCamp theirs
            || !_buildingsById[own.Building].IsOperational || !_buildingsById[theirs.Building].IsOperational)
        {
            return OrderRejection.NeedsBothCamps;
        }

        if (ContentOf(glade).Find(choice) is not GladeChoiceRecord { CanShare: true } record)
        {
            return OrderRejection.CannotBeShared;
        }

        OrderRejection rejection = CheckChoice(glade, record, side);
        return rejection != OrderRejection.None ? rejection
            : !own.Partner.IsNone || !theirs.Partner.IsNone ? OrderRejection.CannotBeShared
            : CheckChoice(glade, record, other);
    }

    /// <summary>The Camps of both work for <paramref name="choice"/> together from now on: one bar, as full as the fuller of theirs, half the price and half of what it gives.</summary>
    private void ShareChoice(SideId side, SideId other, DefinitionId choice, EntityId id)
    {
        GladeState glade = FindGlade(id)!;
        GladeCamp[] camps = [CampOf(glade, side)!, CampOf(glade, other)!];
        foreach (GladeCamp camp in camps)
        {
            if (camp.Choice != choice || camp.IsByWay)
            {
                ChooseAt(glade, camp, choice);
            }
        }

        (camps[0].Partner, camps[1].Partner) = (camps[1].Building, camps[0].Building);
        int work = SimMath.Max(camps[0].Work, camps[1].Work);
        Fill(camps[0], camps[1], work);
        foreach (GladeCamp camp in camps)
        {
            FitTrays(_buildingsById[camp.Building]);
        }
    }

    /// <summary>Sizes the trays of a Camp for what it needs now, and puts out what is too much.</summary>
    private void FitTrays(BuildingState building)
    {
        GoodAmounts needs = CampNeedsOf(building);
        if (_stores?.At(building.Id)?.InTray is GoodsStore tray)
        {
            foreach (GoodAmount held in _stores.HeldIn(tray).Where(held => held.Amount > needs[held.Good]))
            {
                _stores.HandOver(building.Id, StoreRole.InTray, StoreRole.OutTray, held.Good, held.Amount - needs[held.Good]);
            }
        }

        SizeTrays(building);
    }
}

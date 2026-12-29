using System.Collections.Generic;
using System.Numerics;
using NexusClash.Simulation.Bot.Chances;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Glades;
using NexusClash.Simulation.Glades.Relics;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Offers;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Units;
using NexusClash.Simulation.Views;

namespace NexusClash.Simulation.Bot.Field;

/// <summary>What the crew does once it has a Glade: a lane, a Camp, the Choice, and what lies there afterwards.</summary>
internal sealed partial class GladeDirector
{
    private void Follow(FieldDesk desk, GladesRecord rules, GladeView glade, BotCombatDirector combat)
    {
        if (glade.Content is { IsOver: true })
        {
            End(desk, double.PositiveInfinity);
            return;
        }

        if (desk.IsStormNear)
        {
            _crew.LetGoOutside(desk);
            _movedAt = desk.Seconds;
            return;
        }

        int mark = MarkOf(desk, rules, glade);
        if (mark != _mark)
        {
            (_mark, _movedAt) = (mark, desk.Seconds);
        }
        else if (!WaitsForStorm(desk, rules, glade) && desk.Seconds - _movedAt > desk.Rules.StallSeconds / SimMath.Max(0.25d, desk.ShareOfTimeAt(glade.Position)))
        {
            End(desk, desk.Rules.RestSeconds);
            return;
        }

        if (!glade.IsOpen || (GladeGuess.HasClosed(glade, rules) && !(CampIn(desk, rules, glade) is { IsOperational: true } camp && desk.InsideOf(camp) > 0)))
        {
            CutIn(desk, rules, glade);
        }
        else if (glade.Content is GladeContentView content)
        {
            Answer(desk, rules, glade, content, combat);
        }
    }

    /// <summary>True while a crew sits in its Camp for an answer that only a Storm brings on, up to the end of the next one.</summary>
    private bool WaitsForStorm(FieldDesk desk, GladesRecord rules, GladeView glade)
    {
        return desk.Cycle <= _begunIn + 1 && glade.Content is GladeContentView content && CampIn(desk, rules, glade) is BuildingState camp && desk.InsideOf(camp) > 0
            && OwnCamp(glade, camp.Id)?.Choice is DefinitionId choice && GladeGuess.ContentOf(content, rules, desk.Faction).Find(choice)?.StormSeconds > 0;
    }

    private static GladeCampView? OwnCamp(GladeView glade, EntityId camp)
    {
        foreach (GladeCampView view in glade.Camps)
        {
            if (view.Building == camp)
            {
                return view;
            }
        }

        return null;
    }

    /// <summary>A number that is another one as soon as something went on there.</summary>
    private static int MarkOf(FieldDesk desk, GladesRecord rules, GladeView glade)
    {
        BuildingState? camp = CampIn(desk, rules, glade);
        int mark = glade.Gone.Count + (camp == null ? 0 : 1000 + (int)(camp.Hp / 5f)) + (camp?.IsOperational == true ? 100_000 : 0);
        foreach (GladeCampView view in glade.Camps)
        {
            mark += view.Side == desk.Side ? (view.FilledPerMille + 1) * 1_000_000 : 0;
        }

        foreach (GladeLaneView lane in glade.Lanes)
        {
            mark += lane.Side == desk.Side ? (lane.Done * 2) + (lane.IsPaid ? 1 : 0) : 0;
        }

        foreach (GladeForceView force in glade.Forces)
        {
            mark += force.Side == desk.Side ? force.FilledPerMille * 1_000_000 : 0;
        }

        return mark;
    }

    private static BuildingState? CampIn(FieldDesk desk, GladesRecord rules, GladeView glade)
    {
        foreach (BuildingState building in desk.Buildings)
        {
            if (building.IsAlive && building.Definition == rules.Camp!.Building && glade.Screen().IsInsideAt(building.Position))
            {
                return building;
            }
        }

        return null;
    }

    /// <summary>Has the crew cut a lane on the side of its own HQ, or takes the way that costs a Good and not so much time when it has plenty.</summary>
    private void CutIn(FieldDesk desk, GladesRecord rules, GladeView glade)
    {
        Hire(desk, SimMath.Max(1, SimMath.Min(rules.MostAtLane, desk.Daring.MostHands)), glade.Position);
        // Those inside begin at their own end of a lane, so nobody else can work with them.
        List<EntityId> idle = _crew.Units.FindAll(unit => !desk.IsOccupied(unit) && !desk.IsIndoors(unit));
        idle = idle.FindAll(unit => IsWithin(desk, glade, unit)) is { Count: > 0 } inside ? inside : idle;
        if (idle.Count > 0 && !Cut(desk, rules, glade, idle))
        {
            End(desk, desk.Rules.RestSeconds);
        }
    }

    private static bool IsWithin(FieldDesk desk, GladeView glade, EntityId unit) => desk.Unit(unit) is UnitState own && glade.Screen().IsInsideAt(own.Position);

    /// <summary>Lets those cut their way out behind whom the Cover of a Glade closed, unless they have something to do there. Nobody else gets to them, and they to nobody.</summary>
    private void CutOut(FieldDesk desk, GladesRecord rules, GladesView glades)
    {
        foreach (GladeView glade in glades.All)
        {
            if (!GladeGuess.HasClosed(glade, rules))
            {
                continue;
            }

            bool isAtWork = glade.Id == _glade && glade.Content is { IsOver: false } && CampIn(desk, rules, glade) is { IsOperational: true };
            List<EntityId> shut = desk.HandsIn(glade.Screen());
            shut.RemoveAll(unit => desk.IsOccupied(unit) || (isAtWork && _crew.Units.Contains(unit)));
            if (shut.Count > 0 && Cut(desk, rules, glade, shut))
            {
                return;
            }
        }
    }

    /// <summary>Has <paramref name="idle"/> cut a lane towards home. False when they can't; true as well when that lane is through and their Side hasn't seen it yet.</summary>
    private static bool Cut(FieldDesk desk, GladesRecord rules, GladeView glade, List<EntityId> idle)
    {
        Vector3 edge = glade.Position + (Vector3.Normalize(desk.Home - glade.Position + new Vector3(0.01f, 0f, 0f)) * (glade.Cells * 0.5f * BuildGrid.CellSize));
        foreach (GladeOpening opening in rules.GetCover(glade.Cover).Openings)
        {
            if ((opening.Price is not GoodAmount price || desk.CanSpare(price)) && desk.Does(MatchOrder.OpenGlade(desk.Side, idle, glade.Id, edge, opening.Id)))
            {
                return true;
            }

            if (desk.Refusal == OrderRejection.NoCoverThere)
            {
                // The way is cut already, and its Side sees that in a moment.
                return true;
            }
        }

        return false;
    }

    /// <summary>Works out again which Choice is best, now that it sees them, and works for that one.</summary>
    private void Answer(FieldDesk desk, GladesRecord rules, GladeView glade, GladeContentView content, BotCombatDirector combat)
    {
        GladeRecord record = GladeGuess.ContentOf(content, rules, desk.Faction);
        int fighters = combat.IsHqRecallActive ? 0 : _force.Count + desk.Fighters(combat.IsInAttackGroup).Count;
        BuildingState? camp = CampIn(desk, rules, glade);
        bool isUp = camp is { IsOperational: true };
        double before = isUp ? 0d : desk.Definitions.GetBuilding(rules.Camp!.Building).ConstructionSeconds + (desk.WayTo(glade.Position) * 2d);
        (EntityId Relic, Vector3 Place, int Seconds)? stop = isUp && desk.InsideOf(camp!) > 0 && content.SecondsLeft != null ? StopBeside(desk, glade, camp!) : null;
        Outlook outlook = new(desk, rules, glade, GladeGuess.WithoutTenant(content, rules, desk.Faction), fighters, before - (stop?.Seconds ?? 0), before, 0d, isUp);
        // Who gives an answer together with somebody stays with it.
        DefinitionId? shared = camp != null && OwnCamp(glade, camp.Id) is { Partner: not null } half ? half.Choice : null;
        GladeChoiceRecord? best = null;
        bool isByWay = false;
        double most = 0d;
        foreach (GladeChoiceView choice in content.Choices)
        {
            if (record.Find(choice.Id) is not GladeChoiceRecord whole || (shared != null && choice.Id != shared))
            {
                continue;
            }

            GladeChoiceRecord rule = camp == null ? whole : LeftOf(whole, OwnCamp(glade, camp.Id));
            if (choice.Blocked == OrderRejection.None && NetOf(outlook, rule) is double plain && plain > most)
            {
                (best, most, isByWay) = (rule, plain, false);
            }

            if (choice.BlockedByWay == OrderRejection.None && desk.Glades!.Way is GladeWayView way
                && (WorthOf(outlook, rule) * content.KeepsPerMille / 1000d * way.RewardPercent / 100d) - WayCostOf(desk, rule, way) is double learned && learned > most)
            {
                (best, most, isByWay) = (rule, learned, true);
            }
        }

        if (best == null)
        {
            End(desk, desk.Rules.RestSeconds);
        }
        else if (!best.IsPeaceful)
        {
            Force(desk, glade, best, combat);
        }
        else if (!isByWay && IsLate(content, best, before) && stop is (EntityId relic, Vector3 place, _))
        {
            // The clock stands still, and the crew in its Camp works on.
            desk.Does(MatchOrder.UseRelic(desk.Side, relic, place));
        }
        else
        {
            Camp(desk, rules, glade, best, isByWay, camp);
        }
    }

    /// <summary>What is left to do of <paramref name="choice"/> in <paramref name="camp"/>, whose bar may be half full already.</summary>
    private static GladeChoiceRecord LeftOf(GladeChoiceRecord choice, GladeCampView? camp) =>
        camp is GladeCampView own && own.Choice == choice.Id && own.FilledPerMille > 0 ? choice with { Seconds = choice.Seconds * (1000 - own.FilledPerMille) / 1000 } : choice;

    /// <summary>Its Relic that stops time, and where to do so to hold up the clock of <paramref name="glade"/> and not its own <paramref name="camp"/>; null when it has none ready or the Camp is too near the middle.</summary>
    private static (EntityId Relic, Vector3 Place, int Seconds)? StopBeside(FieldDesk desk, GladeView glade, BuildingState camp)
    {
        const float Spare = 0.5f;
        if (desk.ReadyRelic<StopTime>() is not (EntityId relic, StopTime stop))
        {
            return null;
        }

        Vector3 away = (glade.Position - camp.Position) with { Y = 0f };
        float reach = desk.Definitions.GetBuilding(camp.Definition).WidthCells * BuildGrid.CellSize * 0.75f;
        return away.Length() <= reach + Spare ? null : (relic, glade.Position + (Vector3.Normalize(away) * ((stop.Cells * BuildGrid.CellSize) - Spare)), stop.Seconds);
    }

    private void Force(FieldDesk desk, GladeView glade, GladeChoiceRecord choice, BotCombatDirector combat)
    {
        if (_force.Count < choice.Fighters)
        {
            Gather(desk, desk.Fighters(combat.IsInAttackGroup), choice.Fighters - _force.Count, glade.Position);
        }

        List<EntityId> idle = _force.FindAll(unit => !desk.IsBusy(unit));
        if (idle.Count > 0 && !desk.Does(MatchOrder.ForceGlade(desk.Side, idle, glade.Id, choice.Id)))
        {
            End(desk, desk.Rules.RestSeconds);
        }
    }

    private void Camp(FieldDesk desk, GladesRecord rules, GladeView glade, GladeChoiceRecord choice, bool isByWay, BuildingState? camp)
    {
        int crew = choice.MostCrew > 0 ? SimMath.Min(CrewFor(choice), choice.MostCrew) : CrewFor(choice);
        if (_isFoughtOver && camp is not { IsOperational: true })
        {
            return;
        }

        if (camp == null)
        {
            _crew.Plan(desk, rules.Camp!.Building, glade.Position, glade.Cells / 2, isReached: true);
            return;
        }

        if (camp.IsUnderConstruction)
        {
            _crew.Raise(desk, camp, crew);
            return;
        }

        GladeCampView? own = OwnCamp(glade, camp.Id);
        if ((own?.Choice != choice.Id || own?.IsByWay != isByWay) && desk.Does(MatchOrder.ChooseInGlade(desk.Side, camp.Id, choice.Id, isByWay)))
        {
            return;
        }

        if (own is GladeCampView ours && Share(desk, glade, choice, ours))
        {
            return;
        }

        int inside = desk.CrewOf(camp);
        if (inside < crew)
        {
            Hire(desk, crew - inside + _crew.Units.FindAll(unit => IsInside(desk, unit)).Count, glade.Position);
            List<EntityId> free = _crew.Units.FindAll(unit => !IsInside(desk, unit) && !desk.IsGoingIn(unit) && !desk.IsOccupied(unit));
            if (free.Count > 0)
            {
                desk.Does(MatchOrder.ForUnits(MatchOrderKind.Crew, desk.Side, free, camp.Id));
            }
        }
    }

    /// <summary>Offers a Side whose Camp there is ahead of its own to give the answer together: half of it is more than nothing. A friend is asked anyway, a rival by who trusts one, and nobody twice.</summary>
    private bool Share(FieldDesk desk, GladeView glade, GladeChoiceRecord choice, GladeCampView own)
    {
        if (!choice.CanShare || own is not { Partner: null, IsByWay: false } || _asked.Contains(glade.Id))
        {
            return false;
        }

        foreach (GladeCampView other in glade.Camps)
        {
            if (other.Side == desk.Side || other.Partner != null || other.Choice == null || other.FilledPerMille <= own.FilledPerMille)
            {
                continue;
            }

            _asked.Add(glade.Id);
            return (desk.IsFriend(other.Side) || random.Next(0, 1000) < desk.Daring.TrustPerMille)
                && desk.Does(MatchOrder.MakeOffer(desk.Side, new OfferTerms(other.Side, [OfferItem.Share(choice.Id, glade.Id)], [])));
        }

        return false;
    }

    /// <summary>Takes on Workers until the crew has <paramref name="count"/>, but nobody while there is a fight.</summary>
    private void Hire(FieldDesk desk, int count, Vector3 place)
    {
        if (!_isFoughtOver)
        {
            _crew.Hire(desk, count, place);
        }
    }

    /// <summary>
    /// Sees to its Camps at Glades it isn't at any more. Nobody else lets a crew out there, so it does unless they still get on with their answer, and a Camp is worth its Goods again once its Glade is over.
    /// </summary>
    private void LeaveCamps(FieldDesk desk)
    {
        if (desk.IsStormNear || desk.Glades is not GladesView glades || desk.Mode.Glades is not { Camp: GladeCampRecord } rules)
        {
            return;
        }

        foreach (GladeView glade in glades.All)
        {
            if (glade.Id == _glade || CampIn(desk, rules, glade) is not { IsDeconstructing: false } camp)
            {
                continue;
            }

            if (glade.Content is { IsOver: true })
            {
                desk.Does(MatchOrder.ForBuilding(MatchOrderKind.Deconstruct, desk.Side, camp.Id));
                return;
            }

            if (desk.InsideOf(camp) == 0 || desk.ThreatsNear(glade.Position, (glade.Cells * 0.5f) + desk.Rules.FleeMeters) > 0)
            {
                continue;
            }

            int filled = OwnCamp(glade, camp.Id)?.FilledPerMille ?? 0;
            bool getsOn = filled > _left.GetValueOrDefault(camp.Id, -1);
            _left[camp.Id] = filled;
            if (!getsOn)
            {
                _left.Remove(camp.Id);
                desk.CallOut(camp);
                return;
            }
        }
    }
}

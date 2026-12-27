using System.Collections.Generic;
using System.Numerics;
using NexusClash.Simulation.Bot.Chances;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Glades;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Units;
using NexusClash.Simulation.Views;

namespace NexusClash.Simulation.Bot.Field;

/// <summary>What the crew does once it has a Glade: a lane, a Camp, the Choice, and what lies there afterwards.</summary>
internal sealed partial class GladeDirector
{
    /// <summary>More than these don't get a Camp up any sooner, as most of that time goes on the way.</summary>
    private const int MostBuilders = 2;

    private void Follow(FieldDesk desk, GladesRecord rules, GladeView glade, BotCombatDirector combat)
    {
        if (glade.Content is { IsOver: true })
        {
            End(desk, double.PositiveInfinity);
            return;
        }

        if (desk.IsStormNear)
        {
            // The bell takes care of those outside. Whoever works in the Camp stays under its roof.
            foreach (EntityId unit in _crew.FindAll(unit => !IsInside(desk, unit)))
            {
                desk.LetGo(unit);
                _crew.Remove(unit);
            }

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

        if (!glade.IsOpen)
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
        List<EntityId> idle = _crew.FindAll(unit => !desk.IsOccupied(unit));
        if (idle.Count == 0)
        {
            return;
        }

        Vector3 edge = glade.Position + (Vector3.Normalize(desk.Home - glade.Position + new Vector3(0.01f, 0f, 0f)) * (glade.Cells * 0.5f * BuildGrid.CellSize));
        foreach (GladeOpening opening in rules.GetCover(glade.Cover).Openings)
        {
            if ((opening.Price is not GoodAmount price || desk.CanSpare(price)) && desk.Does(MatchOrder.OpenGlade(desk.Side, idle, glade.Id, edge, opening.Id)))
            {
                return;
            }
        }

        End(desk, desk.Rules.RestSeconds);
    }

    /// <summary>Works out again which Choice is best, now that it sees them, and works for that one.</summary>
    private void Answer(FieldDesk desk, GladesRecord rules, GladeView glade, GladeContentView content, BotCombatDirector combat)
    {
        GladeRecord record = GladeGuess.ContentOf(content, rules, desk.Faction);
        int fighters = combat.IsHqRecallActive ? 0 : _force.Count + desk.Fighters(combat.IsInAttackGroup).Count;
        BuildingState? camp = CampIn(desk, rules, glade);
        double before = camp is { IsOperational: true } ? 0d : desk.Definitions.GetBuilding(rules.Camp!.Building).ConstructionSeconds + (desk.WayTo(glade.Position) * 2d);
        GladeChoiceRecord? best = null;
        bool isByWay = false;
        double most = 0d;
        foreach (GladeChoiceView choice in content.Choices)
        {
            if (record.Find(choice.Id) is not GladeChoiceRecord rule)
            {
                continue;
            }

            bool isLate = !rule.HoldsToClock && !content.IsAsleep && content.SecondsLeft is float left && left < before + rule.Seconds;
            double gain = EffectWorth.Of(rule.Effects, desk) * content.KeepsPerMille / 1000d;
            if (choice.Blocked == OrderRejection.None && !isLate && gain - CostOf(desk, rule, 0d, fighters, camp is { IsOperational: true }) is double plain && plain > most)
            {
                (best, most, isByWay) = (rule, plain, false);
            }

            if (choice.BlockedByWay == OrderRejection.None && desk.Glades!.Way is GladeWayView way && (gain * way.RewardPercent / 100d) - WayCostOf(desk, rule, way) is double learned && learned > most)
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
        else
        {
            Camp(desk, rules, glade, best, isByWay, camp);
        }
    }

    private static double WayCostOf(FieldDesk desk, GladeChoiceRecord choice, GladeWayView way) =>
        way.IsFree ? desk.LabourOf(CrewFor(choice), choice.Seconds * way.TimePercent / 100d) : CostOf(desk, choice, 0d, 0);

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
        if (camp == null)
        {
            if (_crew.Count > 0 && desk.FindPlace(rules.Camp!.Building, glade.Position, glade.Cells / 2, _crew[0]) is BuildPlacement place && desk.Does(MatchOrder.PlaceBuilding(desk.Side, rules.Camp.Building, place)))
            {
                return;
            }

            // Nobody plans a Camp on ground they don't see, so somebody goes in first and has a look.
            Hire(desk, 1, glade.Position);
            List<EntityId> idle = _crew.FindAll(unit => desk.Unit(unit) is { Mover.IsMoving: false } && !desk.IsOccupied(unit));
            if (idle.Count > 0)
            {
                desk.Does(MatchOrder.GroupMove(MatchOrderKind.Move, desk.Side, [.. idle], glade.Position, -1f, 1.5f));
            }

            return;
        }

        if (camp.IsUnderConstruction)
        {
            Hire(desk, SimMath.Max(1, SimMath.Min(crew, MostBuilders)), glade.Position);
            if (!_crew.Exists(unit => desk.IsCarryingTo(unit, camp.Id)) && Supply(desk, camp.Id))
            {
                return;
            }

            List<EntityId> free = _crew.FindAll(unit => !desk.IsCarryingTo(unit, camp.Id) && desk.Unit(unit)?.Builder is { ConstructionSite.IsNone: true } && !desk.IsOccupied(unit));
            if (free.Count > 0)
            {
                desk.Does(MatchOrder.ForUnits(MatchOrderKind.Build, desk.Side, free, camp.Id));
            }

            return;
        }

        GladeCampView? own = OwnCamp(glade, camp.Id);
        if ((own?.Choice != choice.Id || own?.IsByWay != isByWay) && desk.Does(MatchOrder.ChooseInGlade(desk.Side, camp.Id, choice.Id, isByWay)))
        {
            return;
        }

        int inside = desk.CrewOf(camp);
        if (inside < crew)
        {
            Hire(desk, crew - inside + _crew.FindAll(unit => IsInside(desk, unit)).Count, glade.Position);
            List<EntityId> free = _crew.FindAll(unit => !IsInside(desk, unit) && !desk.IsGoingIn(unit) && !desk.IsOccupied(unit));
            if (free.Count > 0)
            {
                desk.Does(MatchOrder.ForUnits(MatchOrderKind.Crew, desk.Side, free, camp.Id));
            }
        }
    }

    /// <summary>Has one of the crew bring what <paramref name="camp"/> is built of, as no hauler comes this far. True when somebody goes.</summary>
    private bool Supply(FieldDesk desk, EntityId camp)
    {
        List<EntityId> free = _crew.FindAll(unit => !desk.IsOccupied(unit));
        if (free.Exists(unit => desk.CanBring(unit, camp) && desk.Does(MatchOrder.Carry(desk.Side, [unit], camp))))
        {
            return true;
        }

        if (desk.WaitsForHands(camp))
        {
            // Those with their hands full of something else, such as what the Cover was made of, are no use here. Others take their place.
            foreach (EntityId unit in free.FindAll(unit => desk.Unit(unit)?.Gathering is { HasCargo: true } && !desk.CanBring(unit, camp)))
            {
                _crew.Remove(unit);
                desk.LetGo(unit);
            }
        }

        return false;
    }

    /// <summary>Takes on Workers until the crew has <paramref name="count"/>, but nobody while there is a fight.</summary>
    private void Hire(FieldDesk desk, int count, Vector3 place)
    {
        if (_crew.Count < count && !_isFoughtOver)
        {
            List<EntityId> hands = desk.PickHands(count - _crew.Count, place);
            _crew.AddRange(hands);
            desk.Keep(hands);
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

    /// <summary>Has somebody carry home what came out of a Glade and nobody has, takes what such a thing gives once it is there, and puts a guardian that follows it before its HQ.</summary>
    private void FetchWhatLiesThere(FieldDesk desk, GladesView glades)
    {
        foreach (GladeBurdenView burden in glades.Burdens)
        {
            if (desk.Seconds < _rests.GetValueOrDefault(burden.Id))
            {
                continue;
            }

            BurdenRecord record = desk.Burden(burden.Kind);
            bool isHome = desk.Building(burden.At) is { } at && at.Side == desk.Side;
            bool isDone = isHome
                ? record.Gives.Count == 0 || desk.Does(MatchOrder.UseBurden(desk.Side, burden.Id))
                : !burden.At.IsNone || !burden.Carrier.IsNone || desk.IsStormNear || !Carry(desk, burden, record);
            if (isDone)
            {
                _rests[burden.Id] = desk.Seconds + desk.Rules.RestSeconds;
            }

            if (desk.HasActed)
            {
                return;
            }
        }

        foreach (GuardianView guardian in glades.Guardians)
        {
            if (guardian.Side == desk.Side && guardian.Post.IsNone && desk.Seconds >= _rests.GetValueOrDefault(guardian.Unit) && desk.HqId is { IsNone: false } hq)
            {
                _rests[guardian.Unit] = desk.Seconds + desk.Rules.RestSeconds;
                desk.Does(MatchOrder.PostGuardian(desk.Side, guardian.Unit, hq));
                return;
            }
        }
    }

    /// <summary>Sends somebody for <paramref name="burden"/>; false when it isn't worth the way or nobody can go.</summary>
    private static bool Carry(FieldDesk desk, GladeBurdenView burden, BurdenRecord record)
    {
        double way = desk.WayTo(burden.Position);
        double pace = SimMath.Max(1, record.PacePerMille) / 1000d;
        if (!desk.Pays(EffectWorth.Of(record, desk) * desk.Daring.NervePerMille / 1000d, desk.LabourOf(1, way + (way / pace))) || desk.ThreatsNear(burden.Position, desk.Rules.FleeMeters) > 0)
        {
            return false;
        }

        List<EntityId> arms = desk.PickHands(1, burden.Position);
        return arms.Count > 0 && desk.Does(MatchOrder.CarryBurden(desk.Side, arms, burden.Id));
    }
}

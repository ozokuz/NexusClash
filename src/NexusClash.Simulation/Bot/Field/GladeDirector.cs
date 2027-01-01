using System.Collections.Generic;
using System.Numerics;
using NexusClash.Simulation.Bot.Business;
using NexusClash.Simulation.Bot.Chances;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Glades;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Units;
using NexusClash.Simulation.Views;

namespace NexusClash.Simulation.Bot.Field;

/// <summary>
/// The crew of a Bot at a Glade, one Glade at a time. It works out what each one it can reach brings on average, by the signs until it knows, less the work, the price and the danger. It listens where that tells it more, opens the best, and
/// when it sees what is there it decides anew: a Camp for the best Choice, fighters for one by force, or home.
/// </summary>
internal sealed partial class GladeDirector(MatchRandom random)
{
    private readonly Delays<EntityId> _notices = new(random);

    /// <summary>The Glades it leaves alone, and until when.</summary>
    private readonly Dictionary<EntityId, double> _rests = [];

    /// <summary>Those it won't listen at again to hear more.</summary>
    private readonly HashSet<EntityId> _heardOut = [];

    /// <summary>Those at which it offered somebody to share an answer.</summary>
    private readonly HashSet<EntityId> _asked = [];

    private readonly FieldCrew _crew = new();
    private readonly List<EntityId> _force = [];
    private EntityId _glade;

    /// <summary>Who listens, and where; none while nobody does.</summary>
    private EntityId _ears;
    private EntityId _heard;
    private double _movedAt;
    private int _mark;

    /// <summary>The Weather cycle in which it went for the Glade it is at.</summary>
    private int _begunIn;

    /// <summary>True while something hostile is there and its fighters see to that.</summary>
    private bool _isFoughtOver;

    /// <summary>How full the bars of the Camps were that it left with people inside.</summary>
    private readonly Dictionary<EntityId, int> _left = [];

    /// <summary>The Glade it is at; none while it is at none.</summary>
    public EntityId Current => _glade;

    /// <summary>Runs or fights before anything else, whatever its people are at.</summary>
    public void Watch(FieldDesk desk, BotCombatDirector combat)
    {
        _crew.Count(desk);
        _force.RemoveAll(unit => desk.Unit(unit) is not { IsAlive: true });
        if (_force.Exists(unit => combat.IsTaken(desk.Unit(unit)!)))
        {
            Release(desk, _force);
        }

        _isFoughtOver = false;
        LeaveCamps(desk);
        if (_glade.IsNone || desk.Glades?.Find(_glade) is not GladeView glade)
        {
            End(desk, 0d);
            return;
        }

        int threats = desk.ThreatsNear(glade.Position, (glade.Cells * 0.5f) + desk.Rules.FleeMeters);
        if (threats == 0)
        {
            return;
        }

        // Those who work there run, and come back once somebody has made it safe.
        _crew.Release(desk);

        _isFoughtOver = true;
        if (_force.Count > 0)
        {
            return;
        }

        List<UnitState> fighters = desk.Fighters(combat.IsTaken);
        int wanted = SimMath.Max(1, threats * desk.Rules.FightersPerCreature);
        if (glade.Danger > desk.Daring.MostDanger || fighters.Count < wanted || combat.IsHqRecallActive)
        {
            End(desk, desk.Rules.RestSeconds);
            return;
        }

        Gather(desk, fighters, wanted, glade.Position);
        desk.Does(MatchOrder.GroupMove(MatchOrderKind.AttackMove, desk.Side, [.. _force], glade.Position, -1f, 2f));
        _movedAt = desk.Seconds;
    }

    public void Tick(FieldDesk desk, BotCombatDirector combat)
    {
        if (desk.Glades is not GladesView glades || desk.Mode.Glades is not { Camp: GladeCampRecord } rules)
        {
            return;
        }

        CutOut(desk, rules, glades);
        if (desk.HasActed)
        {
            return;
        }

        if (_glade.IsNone)
        {
            if (!desk.IsStormNear && desk.Seconds >= desk.Rules.FirstSeconds)
            {
                Look(desk, rules, glades, combat);
            }

            return;
        }

        Follow(desk, rules, glades.Find(_glade)!, combat);
    }

    /// <summary>Goes for the Glade that brings most for its work, or first finds out more about it.</summary>
    private void Look(FieldDesk desk, GladesRecord rules, GladesView glades, BotCombatDirector combat)
    {
        if (!_ears.IsNone)
        {
            if (desk.IsBusy(_ears))
            {
                return;
            }

            // Whatever that told it is all it gets to know for now.
            _rests[_heard] = desk.Glades!.Find(_heard)?.Danger == null ? desk.Seconds + desk.Rules.RestSeconds : 0d;
            _heardOut.Add(_heard);
            _ears = EntityId.None;
        }

        if (desk.FreeHands < 1)
        {
            return;
        }

        int fighters = -1;
        GladeView? best = null;
        double most = 0d;
        GladeView? unheard = null;
        double nearest = double.PositiveInfinity;
        foreach (GladeView glade in glades.All)
        {
            double meters = desk.MetersTo(glade.Position);
            if (glade.Content is { IsOver: true } || desk.Seconds < _rests.GetValueOrDefault(glade.Id) || _notices.IsMissed(glade.Id) || meters > desk.Rules.ReachMeters)
            {
                continue;
            }

            if (glade.Danger == null || (desk.Daring.ReadsSigns && glade.Sign == null && !_heardOut.Contains(glade.Id) && glade.Content == null && rules.ListenSeconds > 0))
            {
                // One walk tells how many stones there are, and those who know the signs hear more.
                (unheard, nearest) = meters < nearest && (glade.Danger == null || GladeGuess.Dares(glade, rules, desk.Daring)) ? (glade, meters) : (unheard, nearest);
                if (glade.Danger == null)
                {
                    continue;
                }
            }

            if (!GladeGuess.Dares(glade, rules, desk.Daring))
            {
                continue;
            }

            fighters = fighters < 0 ? desk.Fighters(combat.IsTaken).Count : fighters;
            double worth = GainOf(desk, rules, glade, fighters);
            if (worth > most)
            {
                (best, most) = (glade, worth);
            }
        }

        if (unheard != null && _notices.IsDue(unheard.Id, desk.Seconds, desk.Daring.LeastSeconds, desk.Daring.MostSeconds, desk.Daring.HeedPerMille))
        {
            List<EntityId> ears = desk.PickHands(1, unheard.Position);
            bool names = rules.NamePrice is GoodAmount price && desk.Daring.ReadsSigns && unheard.Danger > GladeDanger.Quiet && desk.CanSpare(price);
            if (ears.Count == 0 || !desk.Does(MatchOrder.ListenAtGlade(desk.Side, ears, unheard.Id, names)))
            {
                _rests[unheard.Id] = desk.Seconds + desk.Rules.RestSeconds;
            }
            else
            {
                (_ears, _heard) = (ears[0], unheard.Id);
            }

            return;
        }

        if (best != null && _notices.IsDue(best.Id, desk.Seconds, desk.Daring.LeastSeconds, desk.Daring.MostSeconds, desk.Daring.HeedPerMille))
        {
            (_glade, _movedAt, _mark, _begunIn) = (best.Id, desk.Seconds, -1, desk.Cycle);
        }
    }

    /// <summary>True for one that is inside a building, where it works or shelters.</summary>
    private static bool IsInside(FieldDesk desk, EntityId unit) => desk.IsIndoors(unit);

    private void Gather(FieldDesk desk, List<UnitState> fighters, int count, Vector3 place)
    {
        fighters.Sort((a, b) => BotWorld.HorizontalSqrDistance(a.Position, place) is float first && BotWorld.HorizontalSqrDistance(b.Position, place) is float second && first != second ? first.CompareTo(second) : a.Id.CompareTo(b.Id));
        for (int i = 0; i < fighters.Count && i < count; i++)
        {
            _force.Add(fighters[i].Id);
        }

        desk.Keep(_force);
    }

    private static void Release(FieldDesk desk, List<EntityId> units)
    {
        desk.SendHome(units);
        foreach (EntityId unit in units)
        {
            desk.LetGo(unit);
        }

        units.Clear();
    }

    /// <summary>Is done with the Glade, and leaves it alone for <paramref name="rest"/> seconds.</summary>
    private void End(FieldDesk desk, double rest)
    {
        _crew.Release(desk);
        Release(desk, _force);
        if (!_glade.IsNone && rest > 0d)
        {
            _rests[_glade] = desk.Seconds + rest;
        }

        _glade = EntityId.None;
    }
}

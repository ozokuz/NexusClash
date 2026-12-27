using System.Collections.Generic;
using System.Numerics;
using NexusClash.Simulation.Bot.Chances;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Glades;
using NexusClash.Simulation.Glades.Relics;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Units;
using NexusClash.Simulation.Views;

namespace NexusClash.Simulation.Bot.Field;

/// <summary>
/// What a Bot does with things out of Glades that take both arms to carry. It brings home what lies about, also when whoever carried it is dead, takes what such a thing gives, and puts a guardian before its HQ. Of a Relic it goes by what
/// that does: one that works alone it puts where most work waits, and time it stops when its HQ is about to fall. Others work by being there.
/// </summary>
internal sealed class RelicDirector
{
    /// <summary>What it leaves alone for now, and until when.</summary>
    private readonly Dictionary<EntityId, double> _rests = [];

    /// <summary>Whom it sent for what.</summary>
    private readonly Dictionary<EntityId, EntityId> _sent = [];

    public void Tick(FieldDesk desk, BotCombatDirector combat)
    {
        if (desk.Glades is not GladesView glades)
        {
            return;
        }

        StopAttack(desk, combat);
        foreach (GladeBurdenView burden in glades.Burdens)
        {
            if (desk.HasActed)
            {
                return;
            }

            if (desk.Seconds >= _rests.GetValueOrDefault(burden.Id))
            {
                See(desk, burden, desk.Burden(burden.Kind));
            }
        }

        foreach (GuardianView guardian in glades.Guardians)
        {
            if (!desk.HasActed && guardian.Side == desk.Side && guardian.Post.IsNone && desk.Seconds >= _rests.GetValueOrDefault(guardian.Unit))
            {
                Rest(desk, guardian.Unit);
                desk.Does(MatchOrder.PostGuardian(desk.Side, guardian.Unit, desk.HqId));
            }
        }
    }

    private void See(FieldDesk desk, GladeBurdenView burden, BurdenRecord record)
    {
        // Whoever comes for something doesn't have it yet, and nobody else is told to.
        if (!burden.Carrier.IsNone || (_sent.TryGetValue(burden.Id, out EntityId sent) && desk.IsCarrying(sent, burden.Id)))
        {
            return;
        }

        if (burden.At.IsNone)
        {
            if (!desk.IsStormNear && desk.ThreatsNear(burden.Position, desk.Rules.FleeMeters) == 0)
            {
                Fetch(desk, burden, record);
            }
        }
        else if (desk.Building(burden.At) is not { } at || at.Side != desk.Side)
        {
            Rest(desk, burden.Id);
        }
        else if (record.Relic?.PowerOf<WorkAlone>() != null)
        {
            PutToWork(desk, burden, record, at);
        }
        else if (record.Gives.Count == 0 || !desk.Does(MatchOrder.UseBurden(desk.Side, burden.Id)))
        {
            Rest(desk, burden.Id);
        }
    }

    /// <summary>Has somebody carry home what lies about, when it is worth the way.</summary>
    private void Fetch(FieldDesk desk, GladeBurdenView burden, BurdenRecord record)
    {
        double way = desk.WayTo(burden.Position);
        if (!desk.Pays(EffectWorth.Of(record, desk) * desk.Daring.NervePerMille / 1000d, desk.LabourOf(1, way + (way / PaceWith(record)))))
        {
            Rest(desk, burden.Id);
            return;
        }

        Send(desk, burden, EntityId.None);
    }

    /// <summary>Puts it into the building where somebody who fills every empty place makes most, when that is worth carrying it there and it does no good where it is.</summary>
    private void PutToWork(FieldDesk desk, GladeBurdenView burden, BurdenRecord record, BuildingState at)
    {
        BuildingState? best = null;
        double most = desk.WorthOfCrewIn(at);
        foreach (BuildingState building in desk.Buildings)
        {
            if (building.IsAlive && desk.WorthOfCrewIn(building) is double worth && worth > most)
            {
                (best, most) = (building, worth);
            }
        }

        // Until the next Storm it stays there. Then it goes where it likes.
        double minutes = SimMath.Min(desk.Guesses.LongestMinutes, desk.SecondsToStorm / 60d);
        if (best == null || desk.IsStormNear || !desk.Pays((most - desk.WorthOfCrewIn(at)) * minutes, desk.LabourOf(1, Vector3.Distance(at.Position, best.Position) / desk.WorkerSpeed / PaceWith(record))) || !Send(desk, burden, best.Id))
        {
            Rest(desk, burden.Id);
        }
    }

    private bool Send(FieldDesk desk, GladeBurdenView burden, EntityId to)
    {
        if (desk.PickHands(1, burden.Position) is not [EntityId arms])
        {
            return false;
        }

        if (!desk.Does(MatchOrder.CarryBurden(desk.Side, [arms], burden.Id, to)))
        {
            Rest(desk, burden.Id);
            return false;
        }

        _sent[burden.Id] = arms;
        return true;
    }

    /// <summary>
    /// With more rivals before its HQ than it has fighters there, and others of its own on their way, it stops time where the attackers stand. Nothing takes damage there meanwhile, and the others are in time.
    /// </summary>
    private static void StopAttack(FieldDesk desk, BotCombatDirector combat)
    {
        if (!combat.IsHqRecallActive || desk.ReadyRelic<StopTime>() is not (EntityId relic, StopTime stop) || desk.PlaceOf(combat.HqThreat) is not Vector3 place)
        {
            return;
        }

        float radius = stop.Cells * BuildGrid.CellSize;
        int near = 0;
        int away = 0;
        foreach (UnitState fighter in desk.Fighters(_ => false))
        {
            bool isNear = BotWorld.HorizontalDistance(fighter.Position, place) <= radius;
            near += isNear ? 1 : 0;
            away += isNear ? 0 : 1;
        }

        if (away > 0 && desk.ThreatsNear(place, radius) > near)
        {
            desk.Does(MatchOrder.UseRelic(desk.Side, relic, place));
        }
    }

    private static double PaceWith(BurdenRecord record) => SimMath.Max(1, record.PacePerMille) / 1000d;

    private void Rest(FieldDesk desk, EntityId thing) => _rests[thing] = desk.Seconds + desk.Rules.RestSeconds;
}

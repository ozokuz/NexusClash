using System.Collections.Generic;
using System.Numerics;
using NexusClash.Simulation.Bot.Business;
using NexusClash.Simulation.Bot.Chances;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Glades;
using NexusClash.Simulation.Glades.Ruins;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Views;

namespace NexusClash.Simulation.Bot.Field;

/// <summary>
/// What a Bot builds on emptied Glades (<see cref="Rebuilt"/>), one at a time: what makes most there for its price and the way, by its recipe. No hauler comes that far, so it also has somebody fetch what lies ready.
/// </summary>
internal sealed class RuinDirector(MatchRandom random)
{
    /// <summary>What a trip takes besides the way, in seconds.</summary>
    private const double HandlingSeconds = 5d;

    private readonly Delays<EntityId> _notices = new(random);

    /// <summary>The Glades and buildings it leaves alone, and until when.</summary>
    private readonly Dictionary<EntityId, double> _rests = [];
    private readonly FieldCrew _crew = new();
    private EntityId _glade;
    private DefinitionId _building;
    private double _movedAt;
    private int _hp;

    /// <summary>Lets everybody go before a Storm or a fight.</summary>
    public void Watch(FieldDesk desk)
    {
        _crew.Count(desk);
        if (_glade.IsNone || desk.Glades?.Find(_glade) is not GladeView glade)
        {
            return;
        }

        if (desk.ThreatsNear(glade.Position, (glade.Cells * 0.5f) + desk.Rules.FleeMeters) > 0)
        {
            End(desk, desk.Rules.RestSeconds);
        }
        else if (desk.IsStormNear)
        {
            _crew.LetGoOutside(desk);
            _movedAt = desk.Seconds;
        }
    }

    public void Tick(FieldDesk desk)
    {
        if (desk.Glades is not GladesView glades || desk.IsStormNear || desk.Seconds < desk.Rules.FirstSeconds)
        {
            return;
        }

        if (_glade.IsNone)
        {
            Look(desk, glades);
        }

        if (!_glade.IsNone)
        {
            Build(desk, glades.Find(_glade)!);
        }

        foreach (BuildingState ruin in desk.Buildings)
        {
            if (desk.HasActed)
            {
                return;
            }

            if (ruin.IsAlive && ruin.IsOperational && desk.IsRuin(ruin))
            {
                Empty(desk, ruin);
            }
        }
    }

    private void Look(FieldDesk desk, GladesView glades)
    {
        if (desk.FreeHands < 1 || !desk.CarriesAnywhere)
        {
            return;
        }

        double most = 0d;
        foreach (GladeView glade in glades.All)
        {
            if (glade is not { IsOpen: true, Danger: GladeDanger danger, Content.IsOver: true } || desk.Seconds < _rests.GetValueOrDefault(glade.Id) || _notices.IsMissed(glade.Id)
                || desk.MetersTo(glade.Position) > desk.Rules.ReachMeters || desk.ShareOfTimeAt(glade.Position) <= 0d || RuinIn(desk, glade) != null)
            {
                continue;
            }

            foreach ((BuildingRecord building, FactoryRecipeRecord recipe) in desk.RuinsFor(danger))
            {
                if (GainOf(desk, glade, building, recipe) is double gain && gain > most)
                {
                    (_glade, _building, most) = (glade.Id, building.Id, gain);
                }
            }
        }

        if (!_glade.IsNone && !_notices.IsDue(_glade, desk.Seconds, desk.Daring.LeastSeconds, desk.Daring.MostSeconds, desk.Daring.HeedPerMille))
        {
            _glade = EntityId.None;
        }

        (_movedAt, _hp) = (desk.Seconds, 0);
    }

    /// <summary>What <paramref name="building"/> makes as far ahead as the Bot looks, once somebody has carried it home, less what it costs to build there; 0 when it doesn't pay.</summary>
    private static double GainOf(FieldDesk desk, GladeView glade, BuildingRecord building, FactoryRecipeRecord recipe)
    {
        double cost = desk.LabourOf(2, (desk.WayTo(glade.Position) * 2d) + building.ConstructionSeconds);
        foreach (GoodAmount part in desk.CostOf(building.Id))
        {
            cost += desk.CanSpare(part) ? desk.WorthOf(part) : double.PositiveInfinity;
        }

        double gain = 0d;
        foreach (GoodAmount output in recipe.Outputs)
        {
            double trips = output.Amount * desk.SecondsLeft / recipe.CycleSeconds / desk.HandLoad;
            gain += SimMath.Max(0d, trips * GainOfTrip(desk, glade.Position, new GoodAmount(output.Good, desk.HandLoad)));
        }

        gain *= desk.Daring.NervePerMille / 1000d;
        return desk.Pays(gain, cost) ? gain - cost : 0d;
    }

    private static double GainOfTrip(FieldDesk desk, Vector3 place, GoodAmount load) => desk.WorthOf(load) - desk.LabourOf(1, (desk.WayTo(place) * 2d) + HandlingSeconds);

    private void Build(FieldDesk desk, GladeView glade)
    {
        BuildingState? site = RuinIn(desk, glade);
        int hp = site == null ? 0 : 1 + (int)site.Hp;
        if (hp != _hp)
        {
            (_hp, _movedAt) = (hp, desk.Seconds);
        }

        if (site is { IsUnderConstruction: false } || desk.Seconds - _movedAt > desk.Rules.StallSeconds / SimMath.Max(0.25d, desk.ShareOfTimeAt(glade.Position)))
        {
            End(desk, desk.Rules.RestSeconds);
        }
        else if (site == null)
        {
            // It goes over what stood in the middle, which makes way for it.
            _crew.Plan(desk, _building, glade.Position, cells: 1, isReached: false);
        }
        else
        {
            _crew.Raise(desk, site, 2);
        }
    }

    /// <summary>Has somebody fetch what lies ready in <paramref name="ruin"/> once that is an armful and worth the way. They go on until nothing is left.</summary>
    private void Empty(FieldDesk desk, BuildingState ruin)
    {
        if (desk.Seconds < _rests.GetValueOrDefault(ruin.Id) || desk.LeftIn(ruin) is not GoodAmount left || left.Amount < desk.HandLoad || desk.IsEmptied(ruin.Id)
            || desk.ThreatsNear(ruin.Position, desk.Rules.FleeMeters) > 0)
        {
            return;
        }

        if (GainOfTrip(desk, ruin.Position, new GoodAmount(left.Good, desk.HandLoad)) <= 0d || desk.PickHands(1, ruin.Position) is not [EntityId porter]
            || !desk.Does(MatchOrder.Carry(desk.Side, [porter], desk.HqId, ruin.Id, left.Good)))
        {
            _rests[ruin.Id] = desk.Seconds + desk.Rules.StallSeconds;
        }
    }

    private static BuildingState? RuinIn(FieldDesk desk, GladeView glade)
    {
        CoverScreen screen = glade.Screen();
        foreach (BuildingState building in desk.Buildings)
        {
            if (building.IsAlive && desk.IsRuin(building) && screen.CellAt(building.Position) >= 0)
            {
                return building;
            }
        }

        return null;
    }

    private void End(FieldDesk desk, double rest)
    {
        _crew.Release(desk);
        _rests[_glade] = desk.Seconds + rest;
        _glade = EntityId.None;
    }
}

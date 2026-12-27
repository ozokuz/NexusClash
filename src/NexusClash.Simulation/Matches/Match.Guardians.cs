using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Events;
using NexusClash.Simulation.Events.Effects;
using NexusClash.Simulation.Glades;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Power;
using NexusClash.Simulation.Units;

namespace NexusClash.Simulation.Matches;

/// <summary>
/// Guardians of Glades that Sides keep (<see cref="KeepGuardians"/>). Each is a neutral Unit that holds one building of its Side and takes no Order but where that is. It needs no Ammo, but eats out of that building, or lives on the power
/// there. One that went hungry for too long goes for its post first and then for whoever comes near, and is nobody's any more.
/// </summary>
public sealed partial class Match
{
    /// <summary>For how many meals a post asks its haulers.</summary>
    private const int MealsAtPost = 2;

    /// <summary>The guardians that somebody keeps, in the order they came.</summary>
    private readonly List<KeptGuardian> _guardians = [];

    internal IReadOnlyList<KeptGuardian> Guardians => _guardians;

    OrderRejection IEventHost.CheckKeeping(SideId side) => LearnedEffect<KeepGuardians>(side) is not KeepGuardians rule ? OrderRejection.NeedsTechnology
        : _guardians.Count(guardian => guardian.Side == side) >= rule.Most ? OrderRejection.KeepsEnough
        : OrderRejection.None;

    void IEventHost.KeepGuardian(ContestResult result, KeepGuardian kept)
    {
        if (result.Glade is not GladeState glade || !result.Winners.Any())
        {
            return;
        }

        SideId side = result.Winners.First();
        UnitState? unit = CreaturesOf(glade).FirstOrDefault(creature => creature.Definition == kept.Unit);
        unit ??= GetUnit(SpawnNeutral(kept.Unit, PlaceInside(glade), NeutralGoal.Stand()));
        _creatures.RemoveAll(creature => creature.Unit == unit.Id);
        GoodAmount? meal = kept.Meal is not GladePriceRecord food ? null
            : food.Otherwise is GoodAmount certain && _makeable is HashSet<DefinitionId> all && !all.Contains(food.Good) ? certain : new GoodAmount(food.Good, food.Amount);
        EntityId home = _buildings.Find(building => building.Side == side && building.IsOperational && IsHq(building))?.Id ?? EntityId.None;
        KeptGuardian guardian = new(unit.Id, side, home, meal, (int)TicksOf(kept.MealSeconds), kept.Power, kept.Radius, kept.Reach, _tick + TicksOf(kept.MealSeconds));
        _guardians.Add(guardian);
        SendToPost(guardian, unit);
    }

    /// <summary>True for a building that a guardian can hold: an HQ, or any where fighters can have a post.</summary>
    internal bool CanHoldGuardian(BuildingState building) => building.IsOperational && (IsHq(building) || PostPlacesOf(building) > 0);

    private OrderOutcome SubmitPostGuardian(SideId issuer, MatchOrder order, OrderTag tag)
    {
        OrderRejection rejection = ValidateOwnBuilding(issuer, order.Target, out BuildingState? building);
        KeptGuardian? guardian = _guardians.Find(each => each.Unit.Value == order.Value && each.Side == issuer);
        rejection = rejection != OrderRejection.None ? rejection
            : guardian == null || !_unitsById.TryGetValue(guardian.Unit, out UnitState? unit) || !unit.IsAlive ? OrderRejection.InvalidOrder
            : !CanHoldGuardian(building!) ? building!.IsOperational ? OrderRejection.InvalidTarget : OrderRejection.NotOperational
            : guardian.Post == building!.Id ? OrderRejection.AlreadySet
            : TryValidateDestination(unit.Id, DoorOf(building, unit), out _, out _) ? OrderRejection.None : OrderRejection.TargetUnreachable;
        if (rejection == OrderRejection.None)
        {
            EntityId before = guardian!.Post;
            guardian.Post = building!.Id;
            SizeTraysAt(before);
            SendToPost(guardian, _unitsById[guardian.Unit]);
        }

        return OrderOutcome.Of(tag, order.Kind, rejection);
    }

    private void SendToPost(KeptGuardian guardian, UnitState unit)
    {
        Vector3 post = _buildingsById.TryGetValue(guardian.Post, out BuildingState? building) ? DoorOf(building, unit) : unit.Position;
        unit.Weapon?.ClearOrder();
        unit.Mover.Stop(this);
        unit.Neutral!.Follow(NeutralGoal.GuardFor(guardian.Side, guardian.Radius, guardian.Reach, post), unit.Position);
        SizeTraysAt(guardian.Post);
    }

    private void SizeTraysAt(EntityId building)
    {
        if (_buildingsById.TryGetValue(building, out BuildingState? at) && at.IsAlive)
        {
            SizeTrays(at);
        }
    }

    /// <summary>What the In-tray of <paramref name="building"/> should hold for the guardians that hold it.</summary>
    private IEnumerable<GoodAmount> GuardianMealsAt(BuildingState building) => _guardians.Count == 0 || !ServesPosts(Definitions.GetBuilding(building.Definition)) ? []
        : _guardians.Where(guardian => guardian.Post == building.Id && guardian.Side == building.Side && guardian.Meal != null).Select(guardian => guardian.Meal!.Value with { Amount = guardian.Meal.Value.Amount * MealsAtPost });

    /// <summary>One tick of all guardians: once a second each eats when it is time, or goes hungry.</summary>
    private void TickGuardians()
    {
        if (_guardians.Count == 0 || _tick % TickRate.TicksPerSecond != 0)
        {
            return;
        }

        foreach (KeptGuardian guardian in _guardians.ToArray())
        {
            if (!_unitsById.TryGetValue(guardian.Unit, out UnitState? unit) || !unit.IsAlive)
            {
                _guardians.Remove(guardian);
                SizeTraysAt(guardian.Post);
                continue;
            }

            if (guardian.Meal == null ? guardian.HasPower : _tick < guardian.NextMealAt || TryFeed(guardian))
            {
                guardian.HungrySince = 0;
            }
            else if (guardian.HungrySince == 0)
            {
                guardian.HungrySince = _tick;
                _tickEvents.Add(new ForbiddenNews(_tick, guardian.Side, unit.Position, ForbiddenNewsKind.GuardianHungry, SideId.Neutral, unit.Definition, 0));
            }
            else if (SecondsToTurning(guardian) is <= 0f)
            {
                Turn(guardian, unit);
            }
        }
    }

    private bool TryFeed(KeptGuardian guardian)
    {
        GoodAmount meal = guardian.Meal!.Value;
        if (!_buildingsById.TryGetValue(guardian.Post, out BuildingState? building) || !building.IsOperational || building.Side != guardian.Side || SupplyIn(_stores!, building, meal.Good) < meal.Amount)
        {
            return false;
        }

        _stores!.Note(GoodsFlow.Eaten, [meal with { Amount = TakeSupplyFrom(_stores, building.Id, meal.Good, meal.Amount) }]);
        guardian.NextMealAt = _tick + guardian.MealTicks;
        return true;
    }

    /// <summary>How long <paramref name="guardian"/> stays with its Side if nobody feeds it, in seconds; null while it isn't hungry, and where no Weather counts the cycles.</summary>
    internal float? SecondsToTurning(KeptGuardian guardian) => guardian.HungrySince == 0 || Mode.Weather == null ? null
        : SimMath.Max(0f, (guardian.HungrySince + ((long)CycleTicks * (LearnedEffect<KeepGuardians>(guardian.Side)?.HungerCycles ?? 1)) - _tick) * TickRate.TickSeconds);

    /// <summary>Nobody fed it: it goes for what it was told to hold, and then for whoever comes near.</summary>
    private void Turn(KeptGuardian guardian, UnitState unit)
    {
        _guardians.Remove(guardian);
        SizeTraysAt(guardian.Post);
        unit.Weapon?.ClearOrder();
        unit.Neutral!.Follow(NeutralGoal.Guard(guardian.Radius, guardian.Reach, unit.Neutral.Post), unit.Position);
        unit.Neutral.Attacker = guardian.Post;
        _tickEvents.Add(new ForbiddenNews(_tick, guardian.Side, unit.Position, ForbiddenNewsKind.GuardianTurned, SideId.Neutral, unit.Definition, 0));
    }

    /// <summary>What the guardians that hold a post at <paramref name="island"/> want of its power.</summary>
    private long GuardianPowerOn(PowerIsland island)
    {
        long wanted = 0;
        foreach (KeptGuardian guardian in _guardians)
        {
            wanted += IslandFor(guardian) == island ? guardian.Power : 0;
        }

        return wanted;
    }

    private void PowerGuardians(SideId side, PowerIsland? island, bool hasPower)
    {
        foreach (KeptGuardian guardian in _guardians)
        {
            if (guardian.Side == side && guardian.Power > 0 && (island == null || IslandFor(guardian) == island))
            {
                guardian.HasPower = hasPower;
            }
        }
    }

    /// <summary>The part of the network that feeds the ground at the post of <paramref name="guardian"/>; null for none, and for one that needs no power.</summary>
    private PowerIsland? IslandFor(KeptGuardian guardian) => guardian.Power > 0 && _buildingsById.TryGetValue(guardian.Post, out BuildingState? post) && post.IsAlive && post.Side == guardian.Side
        ? PowerNetworkOf(guardian.Side).IslandAt(PowerGround.Of(post.Position, post.Footprint)) : null;
}

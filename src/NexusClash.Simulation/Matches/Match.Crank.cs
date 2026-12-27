using System.Collections.Generic;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Units;

namespace NexusClash.Simulation.Matches;

/// <summary>
/// Cranking (<see cref="CrankRecord"/>): its player turns a building's Crank on and off with an Order. On, it
/// works faster, doesn't heal and wears down; one that reaches 0 HP while Cranked, whatever took the last of
/// it, explodes at the end of that tick's Side phase. Explosions go off in the order the buildings fell, and
/// one may set off the next. Its owner taking it down, or being Defeated, turns the Crank off first.
/// A building that falls near a Hero of its Side with <see cref="RiggedBuildings"/> blows up too, Cranked or not.
/// </summary>
public sealed partial class Match
{
    // Filled and emptied within one tick, so not part of the walked state.
    private readonly Queue<Explosion> _explosions = new();

    private OrderRejection SetCranked(BuildingState building, bool cranked)
    {
        if (CrankOf(building) == null)
        {
            return OrderRejection.CannotCrank;
        }

        if (!IsOpen(building))
        {
            return OrderRejection.NotOperational;
        }

        if (building.IsCranked == cranked)
        {
            return OrderRejection.AlreadySet;
        }

        building.SetCranked(cranked);
        return OrderRejection.None;
    }

    private CrankRecord? CrankOf(BuildingState building) => Definitions.GetBuilding(building.Definition).Crank;

    /// <summary>How fast its Crank makes <paramref name="building"/> work, as a share of its rate without; 1 while it is off.</summary>
    private float CrankFactorOf(BuildingState building) => building.RunsCranked ? CrankOf(building)?.WorkFactor ?? 1f : 1f;

    /// <summary>Wears a Cranked building down by one tick. That is no attack: it neither opens the under-attack window nor shows as a hit.</summary>
    private void WearDown(BuildingState building)
    {
        if (building.IsCranked && !building.Conditions.IsKicked && CrankOf(building) is CrankRecord crank)
        {
            int lost = building.WearDown(crank.HpShareLostPerSecond * TickRate.TickSeconds);
            if (lost > 0)
            {
                DamageBuilding(building.Id, lost, isAttack: false);
            }
        }
    }

    /// <summary>Cranks every building of the Hero's Side near it that can be, for free and for a while.</summary>
    private OrderRejection KickCranksNear(UnitState hero, KickCranks kick)
    {
        bool any = false;
        foreach (BuildingState building in _buildings)
        {
            if (building.Side == hero.Side && building.IsOperational && CrankOf(building) != null && DistanceToEdge(building, hero.Position) <= kick.Radius)
            {
                building.Conditions.Kick(kick.Seconds);
                any = true;
            }
        }

        return any ? OrderRejection.None : OrderRejection.NothingToAffect;
    }

    /// <summary>Notes that <paramref name="building"/>, just destroyed, will explode if it is Cranked, rigged, full of power or Sawdust, or at work on something that blows up.</summary>
    private void NoteExplosion(BuildingState building)
    {
        RiggedBuildings? rigged = null;
        UnitState? hero = null;
        if (!building.IsDemolished)
        {
            TryGetOwnHeroNear(building, out hero, out rigged, static effect => effect.Radius);
        }

        int fire = FireOf(building);
        FactoryRecipeRecord? batch = BlastingRecipeOf(building);
        if (rigged != null || building.RunsCranked || BurstOf(building, Mode.Power) > 0 || fire > 0 || batch != null)
        {
            _explosions.Enqueue(new Explosion(building, building.RunsCranked ? CrankOf(building) : null, rigged, hero?.Id ?? EntityId.None, fire, batch));
        }
    }

    /// <summary>What an Accumulator does to everything round it when it is destroyed: as much as it has in it.</summary>
    private int BurstOf(BuildingState building, PowerRecord? power)
    {
        int room = power == null || building.IsDemolished ? 0 : Definitions.GetBuilding(building.Definition).Power?.Stores * TickRate.TicksPerSecond ?? 0;
        return power != null && room > 0 ? (int)((long)power.BurstDamage * building.Power.Charge / room) : 0;
    }

    /// <summary>What a heap does to everything round it when it is destroyed: the more waste that burns lies on it, the more. Asked before its stores are closed.</summary>
    private int FireOf(BuildingState building) =>
        Mode.Workshops is { BurningWaste: DefinitionId waste } rules && !building.IsDemolished && _stores?.At(building.Id)?.Heap is GoodsStore heap
            ? (int)((long)rules.FireDamage * heap.Held(_stores.IndexOf(waste)) / heap.Room) : 0;

    /// <summary>The recipe that takes <paramref name="building"/> down with a bang; null for one that only falls.</summary>
    private FactoryRecipeRecord? BlastingRecipeOf(BuildingState building) =>
        building is { IsDemolished: false, IsUnderConstruction: false } && ActiveRecipeOf(building) is { BlastRadius: > 0f } recipe ? recipe : null;

    private void ResolveExplosions()
    {
        while (_explosions.TryDequeue(out Explosion? explosion))
        {
            BuildingState building = explosion.Building;
            if (explosion.Crank != null || explosion.Batch != null || explosion.Fire > 0 || BurstOf(building, Mode.Power) > 0)
            {
                NoteDeed(building.Side, DeedKind.LoseToFire);
            }

            if (explosion.Crank is CrankRecord crank)
            {
                List<EntityId> hit = NearEdgeOf(building, crank.BlastRadius, sparesOwnTeam: explosion.Rigged != null);
                _tickEvents.Add(new BuildingExploded(_tick, building.Side, building.Position, building.Id));
                HurtAll(hit, crank.BlastDamage, building.Id, building.Side);
            }

            if (Mode.Power is PowerRecord power && BurstOf(building, power) is > 0 and int burst)
            {
                float radius = power.BurstRadius;
                List<EntityId> hit = NearEdgeOf(building, radius, sparesOwnTeam: false);
                _tickEvents.Add(new AccumulatorBurst(_tick, building.Side, building.Position, building.Id, radius));
                HurtAll(hit, burst, building.Id, building.Side);
            }

            if (explosion.Batch is FactoryRecipeRecord batch)
            {
                List<EntityId> hit = NearEdgeOf(building, batch.BlastRadius, sparesOwnTeam: false);
                _tickEvents.Add(new BuildingBurned(_tick, building.Side, building.Position, building.Id, batch.BlastRadius));
                HurtAll(hit, batch.BlastDamage, building.Id, building.Side);
            }

            if (explosion.Fire > 0 && Mode.Workshops is WorkshopsRecord workshops)
            {
                float radius = workshops.FireRadius;
                List<EntityId> hit = NearEdgeOf(building, radius, sparesOwnTeam: false);
                _tickEvents.Add(new BuildingBurned(_tick, building.Side, building.Position, building.Id, radius));
                HurtAll(hit, explosion.Fire, building.Id, building.Side);
            }

            if (explosion.Rigged is RiggedBuildings rigged)
            {
                List<EntityId> hit = NearEdgeOf(building, rigged.BlastRadius, sparesOwnTeam: true);
                float reach = rigged.BlastRadius + (SimMath.Min(building.Footprint.X, building.Footprint.Y) * 0.5f);
                _tickEvents.Add(new AbilityBlast(_tick, building.Side, building.Position, explosion.Hero, building.Position, reach));
                HurtAll(hit, rigged.Damage, explosion.Hero, building.Side);
            }
        }
    }

    /// <summary>Every live Unit, then every building, whose edge is within <paramref name="radius"/> of that of <paramref name="middle"/>, by id.</summary>
    private List<EntityId> NearEdgeOf(BuildingState middle, float radius, bool sparesOwnTeam)
    {
        List<EntityId> near = [];
        foreach (UnitState unit in _units)
        {
            if (unit.IsAlive && !IsSpared(unit.Side) && DistanceToEdge(middle, unit.Position) - unit.CollisionRadius <= radius)
            {
                near.Add(unit.Id);
            }
        }

        foreach (BuildingState building in _buildings)
        {
            if (building.IsAlive && !IsSpared(building.Side) && DistanceBetweenEdges(middle, building) <= radius)
            {
                near.Add(building.Id);
            }
        }

        return near;

        bool IsSpared(SideId side) => sparesOwnTeam && AreAllies(side, middle.Side);
    }

    private void HurtAll(List<EntityId> targets, int damage, EntityId source, SideId side)
    {
        foreach (EntityId target in targets)
        {
            DealDamage(target, damage, source, side);
        }
    }

    private static float DistanceBetweenEdges(BuildingState a, BuildingState b)
    {
        float x = SimMath.Max(0f, SimMath.Abs(a.Position.X - b.Position.X) - ((a.Footprint.X + b.Footprint.X) * 0.5f));
        float z = SimMath.Max(0f, SimMath.Abs(a.Position.Z - b.Position.Z) - ((a.Footprint.Y + b.Footprint.Y) * 0.5f));
        return SimMath.Sqrt((x * x) + (z * z));
    }

    /// <summary>A destroyed building about to explode: by its Crank, by what the Hero <paramref name="Hero"/> of its Side rigs, by the power in it, by the waste or the Goods in it that burn, or by several of them.</summary>
    private sealed record Explosion(BuildingState Building, CrankRecord? Crank, RiggedBuildings? Rigged, EntityId Hero, int Fire, FactoryRecipeRecord? Batch);
}

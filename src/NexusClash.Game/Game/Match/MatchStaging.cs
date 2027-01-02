using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using NexusClash.Entities;
using NexusClash.Entities.Buildings;
using NexusClash.Entities.Units;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Roads;
using NexusClash.Simulation.Units;
using NexusClash.Simulation.Weather;
using NexusClash.Data;
using NexusClash.World;
using SimulationMatch = NexusClash.Simulation.Matches.Match;

namespace NexusClash.Match;

/// <summary>
/// Sets up a match between ticks for screenshots and tests: every change goes into the match through
/// its staging calls, then the views redraw from it. Views never write the match themselves, and
/// play code never stages: it orders.
/// </summary>
public static class MatchStaging
{
    private const int MostShooters = 100;
    private const float ShooterSpacing = 1.2f;
    private const float NearestShooter = 1.5f;
    private const float FarthestShooter = 6f;
    private const float WalkSeconds = 60f;

    /// <summary>
    /// Deals <paramref name="amount"/> damage to <paramref name="entity"/> the way play does: Combat
    /// units of its first standing enemy Side spawn around it and shoot it through an Attack order, so
    /// a building also counts as under attack. The amount must be whole shots of a Combat unit. Once
    /// the shots land, the shooters' own debug orders destroy them, so no Unit staging made stays in
    /// the match. Where the match takes no debug orders (a LAN match, a playing Replay) or no order at
    /// all (it has ended), they stay and their ids are returned, so a test can send them off. Bots hold still
    /// meanwhile. A view outside any match only shows the hit.
    /// </summary>
    public static IReadOnlyList<EntityId> Damage(SideEntity entity, int amount)
    {
        if (!IsBound(entity))
        {
            entity.ShowUnboundHit(amount);
            return [];
        }

        return Damage(ControllerOf(entity), entity.Id, amount);
    }

    /// <summary>Deals <paramref name="amount"/> damage to Unit or building <paramref name="target"/> of <paramref name="match"/>, as <see cref="Damage(SideEntity, int)"/> does.</summary>
    public static IReadOnlyList<EntityId> Damage(MatchController match, EntityId target, int amount)
    {
        int damage = ShotDamage(match);
        if (amount <= 0 || amount % damage != 0)
        {
            throw new ArgumentOutOfRangeException(nameof(amount), amount, $"Staged damage comes in whole Combat unit shots of {damage}.");
        }

        return WithBotsHeld(match, () => Shoot(match, [(target, amount / damage)]));
    }

    /// <summary>
    /// Destroys <paramref name="entities"/> all in the same tick, running ticks until that tick ran, so
    /// the match has removed them and judged what their loss means (Sides losing their last HQs
    /// together share a placing). Each owner's debug destroy order destroys its entity, so no Unit is
    /// left behind even when the loss ends the match. Where the match takes no debug orders (a LAN
    /// match, a playing Replay), Combat units shoot them as <see cref="Damage(SideEntity, int)"/> does,
    /// and those that end the match stay, since no order applies after it.
    /// </summary>
    public static void Destroy(params SideEntity[] entities)
    {
        ArgumentOutOfRangeException.ThrowIfZero(entities.Length);
        MatchController match = ControllerOf(entities[0]);
        SimulationMatch simulation = SimulationOf(match);
        int damage = ShotDamage(match);
        if (match.AllowsDebugOrders)
        {
            WithBotsHeld(match, () => DestroyByOwners(match, simulation, entities));
        }
        else
        {
            WithBotsHeld(match, () => Shoot(match, [.. entities.Select(entity => (entity.Id, (HpOf(simulation, entity.Id) + damage - 1) / damage))]));
        }

        foreach (SideEntity entity in entities)
        {
            if (HpOf(simulation, entity.Id) > 0)
            {
                throw new InvalidOperationException($"Staging did not destroy {entity.Name}.");
            }
        }
    }

    /// <summary>
    /// Spawns a <paramref name="type"/> of <paramref name="side"/> on the navmesh near
    /// <paramref name="position"/> and redraws the views. Returns its entity id: the Unit has a node
    /// only while the local viewer sees it.
    /// </summary>
    public static EntityId SpawnUnit(MatchController match, SideId side, DefinitionId type, Vector3 position, float yaw = 0f)
    {
        SimulationMatch simulation = SimulationOf(match);
        Vector3 at = match.OnGround(position);
        if (simulation.TrySampleNavMesh(at.ToNumerics(), 6f, out System.Numerics.Vector3 sampled))
        {
            at = match.OnGround(sampled.ToGodot());
        }

        EntityId id = simulation.SpawnUnit(side, type, at.ToNumerics(), yaw);
        match.RedrawStaged();
        return id;
    }

    /// <summary>Walks Unit <paramref name="id"/> of <paramref name="match"/> to <paramref name="position"/>, as <see cref="WalkUnit(Unit, Vector3)"/> does, whether or not its viewer sees it.</summary>
    public static void WalkUnit(MatchController match, EntityId id, Vector3 position)
    {
        SimulationMatch simulation = SimulationOf(match);
        UnitState state = simulation.GetUnit(id);
        WithBotsHeld(match, () =>
        {
            OrderOutcome? outcome = null;
            match.Submit(MatchOrder.GroupMove(MatchOrderKind.Move, state.Side, [id], position.ToNumerics(), -1f, 0f), answer => outcome = answer);
            match.RunTicks(1);
            if (outcome is not { Succeeded: true })
            {
                throw new InvalidOperationException($"Unit {id.Value} cannot walk to {position}: {outcome?.Rejection}.");
            }

            int ticks = (int)(WalkSeconds * TickRate.TicksPerSecond);
            for (int i = 0; i < ticks && simulation.TryGetUnit(id, out UnitState walking) && walking.Mover.IsMoving; i++)
            {
                match.RunTicks(1);
            }

            return id;
        });
    }

    /// <summary>
    /// Walks <paramref name="unit"/> to <paramref name="position"/> through a Move order, running
    /// ticks until it stops, Bots holding still: the match has no other way to put a Unit somewhere.
    /// </summary>
    public static void WalkUnit(Unit unit, Vector3 position) => WalkUnit(ControllerOf(unit), unit.Id, position);

    /// <summary>Fills Combat unit <paramref name="unit"/>'s Magazine with <paramref name="ammo"/>.</summary>
    public static void SetAmmo(Unit unit, int ammo) => SetAmmo(ControllerOf(unit), unit.Id, ammo);

    /// <summary>Fills Combat unit <paramref name="unit"/> of <paramref name="match"/>'s Magazine with <paramref name="ammo"/>, whether or not its viewer sees it.</summary>
    public static void SetAmmo(MatchController match, EntityId unit, int ammo)
    {
        SimulationOf(match).SetAmmo(unit, ammo);
        match.RedrawStaged();
    }

    /// <summary>Leaves <paramref name="unit"/> of <paramref name="match"/> so many thousandths of its battery; with 0 it goes flat in the next tick.</summary>
    public static void SetBattery(MatchController match, EntityId unit, int perMille)
    {
        SimulationOf(match).SetBattery(unit, perMille);
        match.RedrawStaged();
    }

    /// <summary>Gives Worker <paramref name="unit"/> <paramref name="amount"/> of <paramref name="cargo"/> to carry.</summary>
    public static void SetCargo(Unit unit, DefinitionId cargo, int amount)
    {
        MatchController match = ControllerOf(unit);
        SimulationOf(match).SetWorkerCargo(unit.Id, cargo, amount);
        match.RedrawStaged();
    }

    /// <summary>Finishes Construction site <paramref name="site"/> at once.</summary>
    public static void FinishConstruction(Building site)
    {
        if (!site.IsBound)
        {
            site.ShowUnboundFinished();
            return;
        }

        FinishConstruction(ControllerOf(site), site.Id);
    }

    /// <summary>Finishes Construction site <paramref name="site"/> of <paramref name="match"/> at once, whether or not its viewer sees it.</summary>
    public static void FinishConstruction(MatchController match, EntityId site)
    {
        SimulationOf(match).FinishConstruction(site);
        match.RedrawStaged();
    }

    /// <summary>Stands a finished <paramref name="type"/> of <paramref name="side"/> on the Build grid nearest <paramref name="position"/>, whatever is allowed there.</summary>
    public static EntityId AddFinished(MatchController match, SideId side, DefinitionId type, Vector3 position)
    {
        EntityId added = SimulationOf(match).AddBuilding(side, type, position.ToNumerics());
        match.RedrawStaged();
        return added;
    }

    /// <summary>Stands a Construction site of <paramref name="side"/> on the Build grid nearest <paramref name="position"/>, whatever is allowed there.</summary>
    public static EntityId AddSite(MatchController match, SideId side, DefinitionId type, Vector3 position)
    {
        EntityId added = SimulationOf(match).AddBuilding(side, type, position.ToNumerics(), underConstruction: true);
        match.RedrawStaged();
        return added;
    }

    /// <summary>Sets <paramref name="side"/>'s side-wide Goods to <paramref name="amounts"/>.</summary>
    public static void SetGoods(MatchController match, SideId side, GoodAmounts amounts)
    {
        ArgumentNullException.ThrowIfNull(match);
        if (!match.IsInitialized)
        {
            match.InitializeMatch();
        }

        ILogistics goods = SimulationOf(match).Goods;
        goods.TryCharge(side, GoodsContext.SideWide, goods.Available(side, GoodsContext.SideWide));
        goods.Deposit(side, GoodsContext.SideWide, amounts);
        match.RedrawStaged();
    }

    /// <summary>Takes away what a fill has within <paramref name="reach"/> metres of <paramref name="center"/>, along X and Z.</summary>
    public static void ClearGround(MatchController match, Vector3 center, float reach)
    {
        SimulationOf(match).StageCleared(center.ToNumerics(), new System.Numerics.Vector2(reach));
        match.RedrawStaged();
    }

    /// <summary>Puts Goods into one store of <paramref name="building"/>, in a Match mode where they lie in trays and Depots.</summary>
    public static void AddGoods(MatchController match, EntityId building, StoreRole role, GoodAmounts goods)
    {
        SimulationOf(match).StageGoods(building, role, goods);
        match.RedrawStaged();
    }

    /// <summary>Puts the Weather <paramref name="secondsLeft"/> before the end of <paramref name="phase"/> of Storm <paramref name="number"/>, and shows it.</summary>
    public static void SetWeather(MatchController match, WeatherPhase phase, float secondsLeft = 0f, int number = 1)
    {
        match.Simulation!.StageWeather(phase, secondsLeft, number);
        match.RunTicks(1);
    }

    /// <summary>Puts the clock of ground that opens and closes <paramref name="secondsLeft"/> before the end of its turn number <paramref name="turn"/>, from 0.</summary>
    public static void SetTimedGround(MatchController match, int turn, float secondsLeft)
    {
        match.Simulation!.StageTimedGround(turn, secondsLeft);
        match.RunTicks(1);
    }

    /// <summary>Says for how many more <paramref name="seconds"/> the Units of <paramref name="side"/> have been looked after, less than 0 for how long they have gone without.</summary>
    public static void SetCare(MatchController match, SideId side, int seconds) => SimulationOf(match).StageCare(side, seconds);

    /// <summary>Leaves Unit <paramref name="unit"/> hurt with <paramref name="hp"/> HP, in a Match mode where people can be.</summary>
    public static void Hurt(MatchController match, EntityId unit, int hp)
    {
        SimulationOf(match).StageHurt(unit, hp);
        match.RedrawStaged();
    }

    /// <summary>Gives <paramref name="side"/> Tier number <paramref name="tier"/> at once, in a Match mode with Tiers.</summary>
    public static void SetTier(MatchController match, SideId side, int tier)
    {
        SimulationOf(match).StageTier(side, tier);
        match.RedrawStaged();
    }

    /// <summary>Draws a line for <paramref name="side"/> with room for <paramref name="carts"/> Carts, in a Match mode with Carts.</summary>
    public static EntityId AddLine(MatchController match, SideId side, EntityId from, EntityId to, DefinitionId good, DefinitionId? back, int carts)
    {
        EntityId added = SimulationOf(match).AddLine(side, from, to, good, back, carts);
        match.RedrawStaged();
        return added;
    }

    /// <summary>Lays a finished stretch of road from cell to cell along X or Z, in a Match mode with roads.</summary>
    public static void AddRoad(MatchController match, RoadKind kind, (int X, int Z) from, (int X, int Z) to)
    {
        SimulationOf(match).StageRoad(kind, from, to);
        match.RedrawStaged();
    }

    /// <summary>Stands a Cart of <paramref name="side"/> in the yard of <paramref name="building"/>.</summary>
    public static EntityId AddCart(MatchController match, SideId side, EntityId building)
    {
        EntityId added = SimulationOf(match).AddCart(side, building);
        match.RedrawStaged();
        return added;
    }

    /// <summary>Gives each entity's owner a debug destroy order for it through the match's order path, and runs the one tick they apply in.</summary>
    private static bool DestroyByOwners(MatchController match, SimulationMatch simulation, IReadOnlyList<SideEntity> entities)
    {
        List<OrderOutcome> outcomes = [];
        foreach (SideEntity entity in entities)
        {
            match.Submit(MatchOrder.DebugDestroy(SideOf(simulation, entity.Id, out _, out _), entity.Id), outcomes.Add);
        }

        match.RunTicks(1);
        string refusals = string.Join(", ", outcomes.Where(outcome => !outcome.Succeeded).Select(outcome => outcome.Rejection));
        if (refusals.Length > 0)
        {
            throw new InvalidOperationException($"Staging could not destroy {entities.Count} entities: {refusals}.");
        }

        return true;
    }

    /// <summary>
    /// Fires each target's shots at it: for each, shooters of its first standing enemy Side spawn
    /// around it with empty Magazines (one a shot, up to <see cref="MostShooters"/>, so most volleys
    /// land in one tick), a tick runs so
    /// they see it, then each takes its share of the shots and an Attack order, and ticks run until
    /// every shot has landed or every target is gone. Then the shooters are destroyed where the match
    /// allows it (<see cref="RemoveShooters"/>). Returns the shooters still in the match.
    /// </summary>
    private static List<EntityId> Shoot(MatchController match, IReadOnlyList<(EntityId Target, int Shots)> targets)
    {
        SimulationMatch simulation = SimulationOf(match);
        List<(EntityId Target, int Shots, SideId Enemy, List<EntityId> Shooters)> volleys = [];
        foreach ((EntityId target, int shots) in targets)
        {
            SideId side = SideOf(simulation, target, out System.Numerics.Vector3 center, out float halfSize);
            SideId enemy = MatchFormats.EnemiesOf(simulation.Settings.Format, side).First(other => !simulation.IsDefeated(other));
            List<EntityId> shooters = [];
            foreach (System.Numerics.Vector3 spot in ShooterSpots(simulation, center, halfSize, Math.Min(shots, MostShooters)))
            {
                shooters.Add(SpawnUnit(match, enemy, ShooterOf(simulation).Id, spot.ToGodot()));
            }

            if (shooters.Count == 0)
            {
                throw new InvalidOperationException($"No ground around {target} to shoot it from.");
            }

            volleys.Add((target, shots, enemy, shooters));
        }

        match.RunTicks(1);
        int most = 0;
        List<OrderOutcome> outcomes = [];
        foreach ((EntityId target, int shots, SideId enemy, List<EntityId> shooters) in volleys)
        {
            for (int i = 0; i < shooters.Count; i++)
            {
                simulation.SetAmmo(shooters[i], (shots / shooters.Count) + (i < shots % shooters.Count ? 1 : 0));
            }

            most = Math.Max(most, (shots + shooters.Count - 1) / shooters.Count);
            var attack = MatchOrder.ForUnits(MatchOrderKind.Attack, enemy, [.. shooters.Select(shooter => shooter)], target);
            if (match.IsPlayingRecordedOrders)
            {
                // A playing Replay refuses play's orders; staging wrecks it on purpose, through the match's own queue.
                simulation.Submit(enemy, attack);
            }
            else
            {
                match.Submit(attack, outcomes.Add);
            }
        }

        List<EntityId> all = [.. volleys.SelectMany(volley => volley.Shooters)];
        float interval = ShooterOf(simulation).Weapon!.Interval;
        int ticks = (int)((most + 3) * interval * TickRate.TicksPerSecond);
        for (int i = 0; i <= ticks; i++)
        {
            match.RunTicks(1);
            bool targetsGone = volleys.TrueForAll(volley => HpOf(simulation, volley.Target) <= 0);
            bool shotsFired = all.TrueForAll(shooter => !simulation.TryGetUnit(shooter, out UnitState state) || state.Weapon!.Ammo == 0);
            if (targetsGone || shotsFired)
            {
                RemoveShooters(match, all);
                return [.. all.Where(shooter => simulation.TryGetUnit(shooter, out UnitState state) && state.IsAlive)];
            }
        }

        string refusals = string.Join(", ", outcomes.Where(outcome => !outcome.Succeeded).Select(outcome => outcome.Rejection));
        throw new InvalidOperationException($"Staging's shooters did not land their shots{(refusals.Length > 0 ? $": {refusals}" : string.Empty)}.");
    }

    /// <summary>
    /// Destroys staging's <paramref name="shooters"/> through their own Sides' debug orders, given
    /// through the match's order path, in one tick with effects held back, so they leave without a
    /// death on screen. A match that takes no debug orders (a LAN match, a playing Replay) or has
    /// ended keeps them.
    /// </summary>
    private static void RemoveShooters(MatchController match, IReadOnlyList<EntityId> shooters)
    {
        SimulationMatch simulation = SimulationOf(match);
        if (!match.AllowsDebugOrders || simulation.Outcome.IsOver)
        {
            return;
        }

        List<OrderOutcome> outcomes = [];
        int given = 0;
        foreach (EntityId shooter in shooters)
        {
            if (simulation.TryGetUnit(shooter, out UnitState state) && state.IsAlive)
            {
                match.Submit(MatchOrder.DebugDestroy(state.Side, shooter), outcomes.Add);
                given++;
            }
        }

        if (given == 0)
        {
            return;
        }

        bool suppressed = match.EffectsSuppressed;
        match.EffectsSuppressed = true;
        try
        {
            match.RunTicks(1);
        }
        finally
        {
            match.EffectsSuppressed = suppressed;
        }

        if (shooters.Any(shooter => simulation.TryGetUnit(shooter, out UnitState state) && state.IsAlive))
        {
            string refusals = string.Join(", ", outcomes.Where(outcome => !outcome.Succeeded).Select(outcome => outcome.Rejection));
            throw new InvalidOperationException($"Staging could not remove its shooters: {refusals}.");
        }
    }

    /// <summary>
    /// Up to <paramref name="count"/> navmesh spots <see cref="ShooterSpacing"/> apart in rings around
    /// the target, nearest first, all well within a Combat unit's range of its edge.
    /// </summary>
    private static List<System.Numerics.Vector3> ShooterSpots(SimulationMatch simulation, System.Numerics.Vector3 center, float halfSize, int count)
    {
        List<System.Numerics.Vector3> spots = [];
        for (float ring = halfSize + NearestShooter; ring <= halfSize + FarthestShooter && spots.Count < count; ring += ShooterSpacing)
        {
            int steps = Math.Max(6, (int)(MathF.Tau * ring / ShooterSpacing));
            for (int i = 0; i < steps && spots.Count < count; i++)
            {
                float angle = i * MathF.Tau / steps;
                System.Numerics.Vector3 probe = center + (new System.Numerics.Vector3(MathF.Cos(angle), 0f, MathF.Sin(angle)) * ring);
                if (simulation.TrySampleNavMesh(probe, 0.4f, out System.Numerics.Vector3 spot)
                    && spots.TrueForAll(taken => System.Numerics.Vector3.Distance(taken, spot) >= ShooterSpacing * 0.9f))
                {
                    spots.Add(spot);
                }
            }
        }

        return spots;
    }

    /// <summary>Runs <paramref name="staging"/> with the match's Bots held still, so they don't order the Units staging moves.</summary>
    private static T WithBotsHeld<T>(MatchController match, Func<T> staging)
    {
        bool enabled = match.IsBotEnabled;
        match.SetBotEnabled(false);
        try
        {
            return staging();
        }
        finally
        {
            match.SetBotEnabled(enabled);
        }
    }

    private static int ShotDamage(MatchController match) =>
        ShooterOf(SimulationOf(match)).Weapon!.Damage;

    /// <summary>The Unit staging shoots with: the match's first Combat unit.</summary>
    private static UnitRecord ShooterOf(SimulationMatch simulation) =>
        simulation.Definitions.Units.First(unit => unit.Weapon is { Magazine: not null });

    /// <summary>The HP Unit or building <paramref name="id"/> has; 0 once it is gone.</summary>
    private static int HpOf(SimulationMatch simulation, EntityId id)
    {
        if (simulation.TryGetUnit(id, out UnitState unit))
        {
            return unit.IsAlive ? unit.Hp : 0;
        }

        return simulation.TryGetBuilding(id, out BuildingState building) && building.IsAlive ? building.Hp : 0;
    }

    private static SideId SideOf(SimulationMatch simulation, EntityId id, out System.Numerics.Vector3 center, out float halfSize)
    {
        if (simulation.TryGetUnit(id, out UnitState unit))
        {
            center = unit.Position;
            halfSize = 0.5f;
            return unit.Side;
        }

        BuildingState building = simulation.GetBuilding(id);
        center = building.Position;
        halfSize = MathF.Max(building.Footprint.X, building.Footprint.Y) * 0.5f;
        return building.Side;
    }

    /// <summary>False for a view outside any match (screenshot previews, scene tests): staging only redraws it.</summary>
    private static bool IsBound(SideEntity entity) => entity switch
    {
        Unit unit => unit.IsBound,
        Building building => building.IsBound,
        _ => false,
    };

    private static MatchController ControllerOf(SideEntity entity) =>
        MatchController.FindFor(entity) ?? throw new InvalidOperationException($"{entity.Name} is in no match.");

    private static SimulationMatch SimulationOf(MatchController match) =>
        match.Simulation ?? throw new InvalidOperationException("Staging needs a match that runs its simulation.");
}

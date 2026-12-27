using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Units;
using Xunit;

namespace NexusClash.Simulation.Tests.Shared;

/// <summary>
/// Damage dealt the way a match deals it: an enemy Combat robot spawns beside the target, takes an
/// Attack order and fires whole ticks until it is done. Two test-only Combat robot definitions do the
/// work: the Striker fires 1 damage every other tick, so it deals an exact amount, and the Wrecker destroys
/// anything with one shot. Once its damage is dealt, a Striker leaves the match through a debug destroy
/// order, as the game's staging does with its shooters. Add them to a match's definitions with <see cref="WithAttackers"/>.
/// </summary>
internal static class TestDamage
{
    /// <summary>A Combat robot that fires 1 damage every other tick (the shortest shot interval) from a deep Magazine.</summary>
    public static readonly DefinitionId Striker = new("test_striker");

    /// <summary>A Combat robot whose one shot destroys anything.</summary>
    public static readonly DefinitionId Wrecker = new("test_wrecker");

    private const float AttackRange = 7f;
    private const int StrikerMagazine = 100_000;
    private const float StrikerInterval = 0.05f; // The shortest shot interval: one shot every other tick.

    /// <summary>The Striker and Wrecker definitions.</summary>
    public static IReadOnlyList<UnitRecord> Attackers { get; } =
    [
        Attacker(Striker, damage: 1, interval: StrikerInterval, magazine: StrikerMagazine),
        Attacker(Wrecker, damage: 100_000_000, interval: 1f, magazine: 1),
    ];

    /// <summary><paramref name="definitions"/> with the Striker and Wrecker added. In a mode without Ammo they fire whatever others do there.</summary>
    public static MatchDefinitions WithAttackers(MatchDefinitions definitions)
    {
        DefinitionId ammo = definitions.Goods.Any(good => good.Id == ShippedGoods.Ammo)
            ? ShippedGoods.Ammo
            : definitions.Units.Select(unit => unit.Weapon?.Magazine?.Good).OfType<DefinitionId>().First();
        return definitions.With(units: [.. definitions.Units, .. Attackers.Select(unit => unit with { Weapon = unit.Weapon! with { Magazine = unit.Weapon.Magazine! with { Good = ammo } } })]);
    }

    /// <summary>
    /// Deals exactly <paramref name="amount"/> damage to Unit or building <paramref name="target"/>:
    /// a Striker of Side <paramref name="by"/> (the target's first enemy by default) spawns
    /// <paramref name="from"/> (beside the target by default) and attacks it with that many shots, then
    /// leaves the match (<see cref="RemoveStrikers"/>).
    /// </summary>
    public static void Deal(Match match, EntityId target, int amount, Vector3? from = null, SideId? by = null)
    {
        EntityId striker = Spawn(match, Striker, target, from, by);
        Submit(match, striker, target, amount);
        AwaitShots(match, [(striker, target, amount)]);
        RemoveStrikers(match, [striker]);
    }

    /// <summary>
    /// Starts dealing <paramref name="amount"/> damage to <paramref name="target"/> without running a
    /// tick: a Striker of the target's first enemy spawns beside it with that many shots and its Attack
    /// order is queued, so it fires one shot every other tick from the next tick on. Returns the Striker.
    /// </summary>
    public static EntityId QueueDeal(Match match, EntityId target, int amount)
    {
        EntityId striker = Spawn(match, Striker, target, from: null, by: null, waitForSight: false);
        match.SetAmmo(striker, amount);
        SideId side = match.GetUnit(striker).Side;
        match.Submit(side, MatchOrder.ForUnits(MatchOrderKind.Attack, side, [striker], target));
        return striker;
    }

    /// <summary>
    /// Deals each amount to its target at the same time, a Striker of the target's first enemy beside
    /// each, so a building hit early has no time to recover before the last hit lands; then the
    /// Strikers leave the match (<see cref="RemoveStrikers"/>).
    /// </summary>
    public static void DealAll(Match match, params (EntityId Target, int Amount)[] hits)
    {
        List<(EntityId Striker, EntityId Target, int Amount)> strikers = new();
        foreach ((EntityId target, int amount) in hits)
        {
            strikers.Add((QueueDeal(match, target, amount), target, amount));
        }

        AwaitShots(match, strikers);
        RemoveStrikers(match, [.. strikers.Select(hit => hit.Striker)]);
    }

    /// <summary>
    /// Destroys <paramref name="strikers"/> through their own Sides' debug destroy orders, all in one
    /// tick, so no Unit a test did not ask for stays in the match. After the match has ended no
    /// order applies, so they stay then.
    /// </summary>
    internal static void RemoveStrikers(Match match, IReadOnlyList<EntityId> strikers)
    {
        if (match.Outcome.IsOver)
        {
            return;
        }

        int given = 0;
        foreach (EntityId striker in strikers)
        {
            if (match.TryGetUnit(striker, out UnitState unit) && unit.IsAlive && !match.IsDefeated(unit.Side))
            {
                match.Submit(unit.Side, MatchOrder.DebugDestroy(unit.Side, striker));
                given++;
            }
        }

        if (given == 0)
        {
            return;
        }

        TickResult result = ScenarioKeyframes.Step(match);
        Assert.All(result.Outcomes, outcome => Assert.True(outcome.Succeeded, $"A Striker's debug destroy was refused: {outcome.Rejection}."));
    }

    private static void AwaitShots(Match match, IReadOnlyList<(EntityId Striker, EntityId Target, int Amount)> strikers)
    {
        int most = 0;
        foreach ((_, _, int amount) in strikers)
        {
            most = Math.Max(most, amount);
        }

        bool Done()
        {
            foreach ((EntityId striker, EntityId target, _) in strikers)
            {
                if (match.GetUnit(striker).Weapon!.Ammo > 0 && IsStanding(match, target))
                {
                    return false;
                }
            }

            return true;
        }

        Assert.True(TestMatches.RunUntil(match, Done, (most * 2 * TickRate.TickSeconds) + 2f), "A Striker did not deal its damage.");
    }

    /// <summary>
    /// Destroys Unit or building <paramref name="target"/>: a Wrecker of Side <paramref name="by"/>
    /// (the target's first enemy by default) spawns <paramref name="from"/> (beside the target by
    /// default) and shoots it once. The tick the shot lands in runs whole, so the target has left the
    /// match by the time this returns. Returns that tick's result.
    /// </summary>
    public static TickResult Destroy(Match match, EntityId target, Vector3? from = null, SideId? by = null)
    {
        EntityId wrecker = Spawn(match, Wrecker, target, from, by);
        TickResult result = Submit(match, wrecker, target, magazine: 1);
        Assert.False(IsStanding(match, target), $"The Wrecker did not destroy {target}.");
        return result;
    }

    /// <summary>
    /// Destroys <paramref name="target"/> as <see cref="Destroy"/> does but leaves the tick open: the
    /// Wrecker is spawned and its Attack order queued, so the next <see cref="Match.Step"/> destroys it.
    /// Under Fog of war the Wrecker's Side must see the target by then: refresh the fog first.
    /// </summary>
    public static EntityId QueueDestroy(Match match, EntityId target, Vector3? from = null, SideId? by = null)
    {
        EntityId wrecker = Spawn(match, Wrecker, target, from, by, waitForSight: false);
        match.SetAmmo(wrecker, 1);
        UnitState unit = match.GetUnit(wrecker);
        match.Submit(unit.Side, MatchOrder.ForUnits(MatchOrderKind.Attack, unit.Side, [wrecker], target));
        return wrecker;
    }

    private static TickResult Submit(Match match, EntityId attacker, EntityId target, int magazine)
    {
        match.SetAmmo(attacker, magazine);
        SideId side = match.GetUnit(attacker).Side;
        match.Submit(side, MatchOrder.ForUnits(MatchOrderKind.Attack, side, [attacker], target));
        TickResult result = ScenarioKeyframes.Step(match);
        OrderOutcome outcome = result.Outcomes[0];
        Assert.True(outcome.Accepted == 1, $"The attack on {target} was refused: {outcome.Rejection}.");
        return result;
    }

    /// <summary>Spawns the attacker; under Fog of war one tick runs (unless not <paramref name="waitForSight"/>) so its Side sees what it stands by.</summary>
    private static EntityId Spawn(Match match, DefinitionId attacker, EntityId target, Vector3? from, SideId? by, bool waitForSight = true)
    {
        (SideId side, Vector3 center, float reach) = Describe(match, target);
        SideId enemy = by ?? MatchFormats.EnemiesOf(match.Settings.Format, side)[0];
        Vector3 position = from ?? BesideTarget(match, center, reach);
        EntityId unit = match.SpawnUnit(enemy, attacker, position);
        if (waitForSight && match.Settings.FogOfWar)
        {
            ScenarioKeyframes.Step(match);
        }

        return unit;
    }

    private static (SideId Side, Vector3 Center, float Reach) Describe(Match match, EntityId target)
    {
        if (match.TryGetUnit(target, out UnitState unit))
        {
            return (unit.Side, unit.Position, 1.5f);
        }

        BuildingState building = match.GetBuilding(target);
        if (match.Definitions.GetBuilding(building.Definition).KnowHow?.Roof != null)
        {
            return (building.Side, building.Position, 1.5f); // One stands under it.
        }

        float half = MathF.Max(building.Footprint.X, building.Footprint.Y) * 0.5f;
        return (building.Side, building.Position, half + 1.5f);
    }

    /// <summary>A navmesh point <paramref name="reach"/> from <paramref name="center"/>, well inside the attack range.</summary>
    private static Vector3 BesideTarget(Match match, Vector3 center, float reach)
    {
        for (int step = 0; step < 8; step++)
        {
            float angle = step * MathF.PI / 4f;
            Vector3 probe = center + new Vector3(MathF.Cos(angle) * reach, 0f, MathF.Sin(angle) * reach);
            if (match.TrySampleNavMesh(probe, 0.5f, out Vector3 sampled)
                && Vector2.Distance(new Vector2(sampled.X, sampled.Z), new Vector2(center.X, center.Z)) < AttackRange - 1f)
            {
                return sampled;
            }
        }

        throw new InvalidOperationException($"No navmesh point beside {center} to attack from.");
    }

    private static bool IsStanding(Match match, EntityId target) =>
        (match.TryGetUnit(target, out UnitState unit) && unit.IsAlive)
        || (match.TryGetBuilding(target, out BuildingState building) && building.IsAlive);

    private static UnitRecord Attacker(DefinitionId id, int damage, float interval, int magazine) => new()
    {
        Id = id,
        MaxHp = 1_000_000,
        Speed = 3f,
        SightRange = 10f,
        Weapon = new WeaponRecord
        {
            Damage = damage,
            Interval = interval,
            Range = AttackRange,
            PicksTargets = true,
            Magazine = new MagazineRecord(magazine, ShippedGoods.Ammo),
        },
        InteractionReach = 1.25f,
        Radius = 0.25f,
    };
}

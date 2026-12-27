using System;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Combat;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Movement;
using NexusClash.Simulation.Units;

namespace NexusClash.Simulation.Matches;

/// <summary>
/// What belongs to <see cref="SideId.Neutral"/>. Its Units and buildings move, see, fight and die by the ordinary rules, but
/// it has no Goods, Hero or HQ: its weapons never run out, its buildings only stand and shoot, and it takes no Orders.
/// Each Unit follows its <see cref="NeutralGoal"/> instead, in its own slot after the last Side's, and attacks only for that.
/// It shares what it sees among all that is neutral, as a Team does. Nobody attacks by itself what is neutral until that attacks
/// their Team (<see cref="IsHostile(UnitState, SideId)"/>); an Attack Order on it is always allowed. Random choices of neutral things, and of who walks out or seizes, draw from <see cref="EventRandom"/>.
/// </summary>
public sealed partial class Match
{
    /// <summary>The randomness of neutral things and events, seeded from the Event seed: apart from <see cref="Random"/>, so a known Map seed gives none of it away.</summary>
    public MatchRandom EventRandom { get; }

    /// <summary>Adds a neutral Unit of <paramref name="definition"/> that follows <paramref name="goal"/>, standing at <paramref name="position"/> (the caller puts it on the ground and the navmesh).</summary>
    public EntityId SpawnNeutral(DefinitionId definition, Vector3 position, NeutralGoal goal, float yaw = 0f)
    {
        ArgumentNullException.ThrowIfNull(goal);
        if (Definitions.GetUnit(definition).Hero != null)
        {
            throw new ArgumentException("A Hero needs a Side.", nameof(definition));
        }

        if (goal.Good is DefinitionId good)
        {
            Definitions.GetGood(good);
        }

        UnitState unit = AddUnit(SideId.Neutral, definition, position, yaw);
        unit.Neutral = new NeutralState(goal, position);
        if (unit.Weapon is WeaponState weapon)
        {
            weapon.Ammo = weapon.MagazineCapacity;
        }

        return unit.Id;
    }

    /// <summary>True when <paramref name="side"/> fights <paramref name="unit"/> without being told to: any enemy's, and between a Side and what is neutral only one that attacks the other.</summary>
    internal bool IsHostile(UnitState unit, SideId side)
    {
        if (AreAllies(unit.Side, side) || IsInPort(unit.Position))
        {
            return false;
        }

        return (unit.Side != SideId.Neutral && side != SideId.Neutral && !HasSafePassage(unit, side))
            || (unit.Weapon is WeaponState weapon
                && ((weapon.Target.IsLive && IsOnTeamOf(weapon.Target.Id, side)) || (weapon.Charge != null && IsOnTeamOf(weapon.Charge.Target, side))));
    }

    /// <summary>As <see cref="IsHostile(UnitState, SideId)"/>, for a building: a neutral one is only while its Turret aims at the Team.</summary>
    internal bool IsHostile(BuildingState building, SideId side) =>
        !AreAllies(building.Side, side) && PortAt(building.Id) == null
        && ((building.Side != SideId.Neutral && side != SideId.Neutral) || (building.Turret != null && IsOnTeamOf(building.Turret.Target, side)));

    private bool IsOnTeamOf(EntityId id, SideId side) =>
        !id.IsNone && SideOf(id) is SideId owner && AreAllies(owner, side);

    /// <summary>Remembers who just hurt a neutral Unit, for its goal to answer.</summary>
    private void NoteAttacker(UnitState unit, EntityId source, SideId? attacker)
    {
        if (unit.Neutral != null && attacker is not (null or SideId.Neutral))
        {
            unit.Neutral.Attacker = source;
            NoteHitOnCreature(unit.Id, attacker.Value);
        }
    }

    /// <summary>What a neutral Unit carried falls where it died.</summary>
    private void DropCarried(UnitState unit)
    {
        if (unit.Neutral is { Carried: > 0, Goal: { Good: DefinitionId good } goal } state)
        {
            DropPile(good, unit.Position, state.Carried, goal.PileSeconds);
            state.Carried = 0;
        }
    }

    private void TickGoal(UnitState unit)
    {
        if (unit.Neutral is not NeutralState state || !unit.CanWork)
        {
            return;
        }

        state.ScanCooldown = SimMath.Max(0f, state.ScanCooldown - TickRate.TickSeconds);
        switch (state.Goal.Kind)
        {
            case NeutralGoalKind.Stand:
                WalkTo(unit, state, state.Post);
                break;
            case NeutralGoalKind.WalkRoute:
                TickRoute(unit, state);
                break;
            case NeutralGoalKind.Wander:
                TickWander(unit, state);
                break;
            case NeutralGoalKind.Guard:
            case NeutralGoalKind.GuardFor:
            case NeutralGoalKind.Retaliate:
                if (!TickFight(unit, state))
                {
                    WalkTo(unit, state, state.Post);
                }

                break;
            case NeutralGoalKind.Flee:
                TickFlee(unit, state);
                break;
            case NeutralGoalKind.Carry:
                if (WalkTo(unit, state, state.Post) == GoalWalk.Arrived)
                {
                    DropCarried(unit);
                }

                break;
            case NeutralGoalKind.Return:
                TickReturn(unit, state);
                break;
            case NeutralGoalKind.Follow:
                TickFollow(unit, state);
                break;
            case NeutralGoalKind.Visit:
                TickVisit(unit, state);
                break;
        }
    }

    private void TickRoute(UnitState unit, NeutralState state)
    {
        // It passes over a point it can't get to, but goes on trying for the last one of a route that ends.
        NeutralGoal goal = state.Goal;
        if (WalkTo(unit, state, goal.Points[state.Step]) != GoalWalk.Walking && (goal.Loops || state.Step < goal.Points.Count - 1))
        {
            state.Step = (state.Step + 1) % goal.Points.Count;
        }
    }

    private void TickWander(UnitState unit, NeutralState state)
    {
        if (state.Destination is Vector3 spot)
        {
            GoalWalk walk = WalkTo(unit, state, spot);
            if (walk != GoalWalk.Walking)
            {
                state.Destination = null;
                state.PauseLeft = walk == GoalWalk.Arrived ? state.Goal.PauseSeconds : 0f;
            }

            return;
        }

        state.PauseLeft -= TickRate.TickSeconds;
        if (state.PauseLeft <= 0f)
        {
            // The root spreads the spots evenly over the area.
            double distance = SimMath.Sqrt(EventRandom.NextDouble()) * state.Goal.Radius;
            state.Destination = state.Post + (Direction(EventRandom.NextDouble() * 2 * SimMath.Pi) * (float)distance);
        }
    }

    /// <summary>Goes for who attacked it or, for a guard, who came into its area; false when there is nobody, or they are too far from its post.</summary>
    private bool TickFight(UnitState unit, NeutralState state)
    {
        if (unit.Weapon is not WeaponState weapon)
        {
            return false;
        }

        if (weapon is { Order: CombatOrder.Attacking, Target.IsLive: true })
        {
            if (IsInReachOfPost(state, weapon.Target.Id))
            {
                return true;
            }

            weapon.ClearOrder();
            unit.Mover.Stop(this);
        }

        if (state.ScanCooldown > 0f)
        {
            return false;
        }

        state.ScanCooldown = AttackRepathSecondsOf(weapon);
        EntityId foe = state.Attacker;
        state.Attacker = EntityId.None;
        if ((foe.IsNone || !IsInReachOfPost(state, foe)) && state.Goal.Kind is NeutralGoalKind.Guard or NeutralGoalKind.GuardFor)
        {
            foe = NearestIntruder(state.Post, state.Goal.Radius, unit, state.Goal.Spares)?.Id ?? EntityId.None;
        }

        return !foe.IsNone && IsInReachOfPost(state, foe) && Attack(unit, weapon, foe, matchEnded: false) == CombatOrderRejection.None;
    }

    private bool IsInReachOfPost(NeutralState state, EntityId foe) =>
        TryGetTarget(foe, out TargetShape shape) && shape.DistanceToEdge(state.Post) <= state.Goal.Reach;

    /// <summary>The nearest Unit of a Side within <paramref name="radius"/> of <paramref name="center"/> that neutral things see and <paramref name="unit"/> may attack.</summary>
    private UnitState? NearestIntruder(Vector3 center, float radius, UnitState unit, SideId spares = SideId.Neutral)
    {
        UnitState? nearest = null;
        float best = float.MaxValue;
        foreach (UnitState candidate in _units)
        {
            if (!candidate.CanBeHit || candidate.Side == SideId.Neutral || AreAllies(candidate.Side, spares))
            {
                continue;
            }

            float distance = UnitEdgeDistance(candidate, center);
            if (distance <= radius && distance < best && MayAttack(unit, candidate.Id) && IsVisibleTo(SideId.Neutral, candidate.Id))
            {
                nearest = candidate;
                best = distance;
            }
        }

        return nearest;
    }

    private void TickFlee(UnitState unit, NeutralState state)
    {
        if (state.Destination is Vector3 refuge)
        {
            if (WalkTo(unit, state, refuge) != GoalWalk.Walking)
            {
                state.Destination = null;
            }

            return;
        }

        if (state.ScanCooldown > 0f)
        {
            return;
        }

        state.ScanCooldown = Definitions.Rules.CombatRepathSeconds;
        Vector3? threat = TryGetTarget(state.Attacker, out TargetShape attacker) ? attacker.Center : NearestIntruder(unit.Position, state.Goal.Radius, unit)?.Position;
        state.Attacker = EntityId.None;
        if (threat is Vector3 from)
        {
            state.Destination = PickRefuge(unit, state.Goal.Reach, from);
        }
    }

    /// <summary>A spot <paramref name="reach"/> metres away and further from <paramref name="threat"/>: straight away from it, or else as little to the side as there is a way; null when it is cornered.</summary>
    private Vector3? PickRefuge(UnitState unit, float reach, Vector3 threat)
    {
        double away = SimMath.Atan2(unit.Position.X - threat.X, unit.Position.Z - threat.Z);
        float gain = UnitMover.FlatDistance(unit.Position, threat) + ArrivalDistance;
        int steps = Definitions.Rules.OrderPointAngleSteps;
        for (int i = 0; i < steps; i++)
        {
            // Straight away, then one step to one side, one to the other, and so on.
            double turn = (i + 1) / 2 * (i % 2 == 0 ? 1 : -1) * 2 * SimMath.Pi / steps;
            Vector3 spot = unit.Position + (Direction(away + turn) * reach);
            if (TryValidateDestination(unit.Id, spot, out Vector3 sampled, out _) && UnitMover.FlatDistance(sampled, threat) > gain)
            {
                return sampled;
            }
        }

        return null;
    }

    private static Vector3 Direction(double angle) => new((float)SimMath.Sin(angle), 0f, (float)SimMath.Cos(angle));

    private float ArrivalDistance => Definitions.Rules.MoveStoppingDistance + UnitMover.ArrivalTolerance;

    /// <summary>Keeps <paramref name="unit"/> on its way to <paramref name="point"/>, and checks the way again whenever the navmesh changed.</summary>
    private GoalWalk WalkTo(UnitState unit, NeutralState state, Vector3 point)
    {
        if (UnitMover.FlatDistance(unit.Position, point) <= ArrivalDistance)
        {
            if (unit.Mover.IsMoving)
            {
                unit.Mover.Stop(this);
            }

            return GoalWalk.Arrived;
        }

        int navigation = Pathfinder.NavigationVersion;
        bool isOnItsWay = unit.Mover.IsMoving && UnitMover.FlatDistance(unit.Mover.Destination, point) <= unit.Mover.SampleRadius;
        if (isOnItsWay ? state.PathCheckedOn == navigation : unit.RepathCooldown > 0f)
        {
            return GoalWalk.Walking;
        }

        unit.RepathCooldown = Definitions.Rules.WorkerRepathSeconds;
        state.PathCheckedOn = navigation;
        if (!TryValidateDestination(unit.Id, point, out Vector3 sampled, out Vector3[]? path))
        {
            unit.Mover.Stop(this);
            return GoalWalk.Blocked;
        }

        if (UnitMover.FlatDistance(unit.Position, sampled) <= ArrivalDistance)
        {
            // As near as the ground lets it.
            unit.Mover.Stop(this);
            return GoalWalk.Arrived;
        }

        // Something built on the point moves its end to the nearest ground beside that.
        if (!isOnItsWay || UnitMover.FlatDistance(unit.Mover.Destination, sampled) > ArrivalDistance)
        {
            // No Order, which would end its work: a ferryman keeps what it reserved in the stores.
            if (unit.Weapon != null)
            {
                HoldFireForMove(unit.Weapon);
            }

            unit.Mover.TryMoveToValidated(this, sampled, path, Definitions.Rules.MoveStoppingDistance);
        }

        return GoalWalk.Walking;
    }

    private enum GoalWalk
    {
        Walking,
        Arrived,
        Blocked,
    }
}

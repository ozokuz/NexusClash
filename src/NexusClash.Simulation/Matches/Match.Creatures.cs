using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Events;
using NexusClash.Simulation.Glades;
using NexusClash.Simulation.Movement;
using NexusClash.Simulation.Navigation;
using NexusClash.Simulation.Units;

namespace NexusClash.Simulation.Matches;

/// <summary>
/// The creatures of Glades: neutral Units like any other, each with one goal (Match.Neutrals.cs), which an effect of its Glade gives it. Here is which Glade each belongs to, where such a goal leads, and who beat the last of them.
/// </summary>
public sealed partial class Match
{
    /// <summary>How many directions are tried for a way to the edge of the Map.</summary>
    private const int EdgeDirections = 16;

    /// <summary>The creatures that are in the match, in Unit id order.</summary>
    private readonly List<GladeCreature> _creatures = [];

    internal IEnumerable<UnitState> CreaturesOf(GladeState glade)
    {
        foreach (GladeCreature creature in _creatures)
        {
            if (creature.Glade == glade.Id && _unitsById.TryGetValue(creature.Unit, out UnitState? unit) && unit.IsAlive)
            {
                yield return unit;
            }
        }
    }

    private bool IsCreature(UnitState unit) => unit.Side == SideId.Neutral && _creatures.Count > 0 && _creatures.Exists(creature => creature.Unit == unit.Id);

    void IEventHost.SendCreatures(ContestResult result, DefinitionId unit, int count, GladePoint from, CreatureTask task)
    {
        if (result.Glade is not GladeState glade)
        {
            return;
        }

        Vector3 inside = PlaceInside(glade);
        for (int i = 0; i < count; i++)
        {
            Vector3 at = from == GladePoint.Inside ? BesideOthers(inside, i) : inside;
            UnitState creature = GetUnit(SpawnNeutral(unit, at, NeutralGoal.Stand()));
            _creatures.Add(new GladeCreature(creature.Id, glade.Id, SideId.Neutral));
            if (from != GladePoint.Inside && PlaceOf(glade, from, SideId.Neutral, creature) is Vector3 start)
            {
                creature.Position = start;
            }

            Direct(glade, creature, task, result);
        }
    }

    void IEventHost.DirectCreatures(ContestResult result, CreatureTask task)
    {
        if (result.Glade is GladeState glade)
        {
            foreach (UnitState creature in CreaturesOf(glade).ToArray())
            {
                if (task.Kind == CreatureTaskKind.LieDown)
                {
                    _creatures.RemoveAll(each => each.Unit == creature.Id);
                    TakeOffMap(creature);
                    continue;
                }

                Direct(glade, creature, task, result);
            }
        }
    }

    private void Direct(GladeState glade, UnitState creature, CreatureTask task, ContestResult result)
    {
        Vector3 inside = PlaceInside(glade);
        SideId winner = result.Winners.FirstOrDefault(SideId.Neutral);
        Vector3 guarded = task.At == GladePoint.Inside ? inside : PlaceOf(glade, task.At, SidesOf(result, task.Whose).FirstOrDefault(SideId.Neutral), creature) ?? inside;
        NeutralGoal goal = task.Kind switch
        {
            CreatureTaskKind.ComeHome => NeutralGoal.Return(inside, glade.ClockEndsAt ?? _tick),
            CreatureTaskKind.Guard when task.SparesWinner && winner != SideId.Neutral => NeutralGoal.GuardFor(winner, task.Radius, task.Reach, guarded),
            CreatureTaskKind.Guard => NeutralGoal.Guard(task.Radius, task.Reach, guarded),
            CreatureTaskKind.Retaliate => NeutralGoal.Retaliate(task.Reach),
            CreatureTaskKind.Follow => NeutralGoal.Follow(inside, task.Seconds),
            CreatureTaskKind.Visit => NeutralGoal.Visit(
                PlaceOf(glade, task.At, SidesOf(result, task.Whose).FirstOrDefault(SideId.Neutral), creature) ?? creature.Position,
                task.Radius,
                task.Seconds,
                task.ComesBack ? inside : PlaceOf(glade, GladePoint.MapEdge, SideId.Neutral, creature) ?? creature.Position,
                task.ComesBack),
            CreatureTaskKind.Leave => NeutralGoal.Visit(creature.Position, 0f, 0, PlaceOf(glade, GladePoint.MapEdge, SideId.Neutral, creature) ?? creature.Position, comesBack: false),
            CreatureTaskKind.Wander => NeutralGoal.Wander(task.Radius, task.Seconds, inside),
            _ => NeutralGoal.Stand(task.At == GladePoint.Lane ? PlaceOf(glade, GladePoint.Lane, SideId.Neutral, creature) : null),
        };
        creature.Weapon?.ClearOrder();
        creature.Mover.Stop(this);
        creature.Neutral!.Follow(goal, creature.Position);
    }

    /// <summary>The Sides <paramref name="whose"/> means, for <paramref name="result"/>; none when there is no such Side.</summary>
    private IReadOnlyList<SideId> SidesOf(ContestResult result, Whose whose)
    {
        SideId winner = result.Winners.FirstOrDefault(SideId.Neutral);
        SideId opener = result.Glade?.OpenedBy ?? SideId.Neutral;
        if (whose is Whose.Winner or Whose.Opener)
        {
            SideId meant = whose == Whose.Winner ? winner : opener;
            return meant == SideId.Neutral || IsOutOfPlay(meant) ? [] : [meant];
        }

        if (whose == Whose.All)
        {
            return [.. _sides.Where(side => !IsOutOfPlay(side))];
        }

        SideId spared = whose switch
        {
            Whose.WinnersRival => winner,
            Whose.OpenersRival => opener,
            _ => SideId.Neutral,
        };
        return result.Glade is GladeState glade && BuildingNear(glade, building => building.Side != SideId.Neutral && (spared == SideId.Neutral || !AreAllies(building.Side, spared))) is BuildingState nearest ? [nearest.Side] : [];
    }

    /// <summary>The finished building nearest <paramref name="glade"/> for which <paramref name="fits"/> is true. A Camp is no base.</summary>
    private BuildingState? BuildingNear(GladeState glade, System.Func<BuildingState, bool> fits)
    {
        BuildingState? nearest = null;
        float best = float.MaxValue;
        foreach (BuildingState building in _buildings)
        {
            if (building.IsOperational && !IsCamp(building.Definition) && fits(building) && DistanceToEdge(building, glade.Position) is float away && away < best)
            {
                nearest = building;
                best = away;
            }
        }

        return nearest;
    }

    /// <summary>The ground of the open space nearest its middle, beside what stands there.</summary>
    private Vector3 PlaceInside(GladeState glade)
    {
        float reach = SimMath.Max(1f, ((glade.Screen.Cells * 0.5f) - glade.Screen.Ring) * BuildGrid.CellSize);
        return TrySampleNavMesh(glade.Position, reach, out Vector3 sampled) ? sampled : glade.Position;
    }

    /// <summary>The open ground at the inner end of the lane, where one is in everybody's way even while its cells are shut. Of several lanes it is the last.</summary>
    private static Vector3 EndOfLane(GladeState glade)
    {
        Vector3 end = glade.Position;
        float nearest = float.MaxValue;
        foreach (int cut in glade.Cuts)
        {
            Vector3 cell = glade.Screen.CenterOf(cut);
            if (UnitMover.FlatDistance(cell, glade.Position) is float away && away <= nearest + 0.01f)
            {
                (end, nearest) = (cell, away);
            }
        }

        return Vector3.Lerp(end, glade.Position, SimMath.Min(1f, BuildGrid.CellSize / SimMath.Max(BuildGrid.CellSize, nearest)));
    }

    private Vector3 BesideOthers(Vector3 middle, int number)
    {
        float away = 0.7f * SimMath.Sqrt(number);
        Vector3 spot = middle + (Direction(number * CrateTurn) * away);
        return TrySampleNavMesh(spot, 1f, out Vector3 sampled) ? sampled : middle;
    }

    /// <summary>Where <paramref name="point"/> is for <paramref name="creature"/>; null when there is no such place.</summary>
    private Vector3? PlaceOf(GladeState glade, GladePoint point, SideId side, UnitState creature)
    {
        switch (point)
        {
            case GladePoint.Lane:
                return glade.Cuts.Count == 0 ? null : EndOfLane(glade);
            case GladePoint.MapEdge:
                return EdgeOfMapFrom(glade, creature);
            case GladePoint.Base:
                return BuildingNear(glade, building => building.Side == side) is BuildingState home ? DoorOf(home, creature) : null;
            case GladePoint.TallBuilding:
                return TallestNear(glade.Position) is BuildingState tall ? DoorOf(tall, creature) : null;
            case GladePoint.BusyRoad:
                return BusiestRoadNear(glade);
            default:
                return PlaceInside(glade);
        }
    }

    private static Vector3 DoorOf(BuildingState building, UnitState creature) => ClosestEdgePoint(building.Position, building.Footprint, creature.Position);

    private BuildingState? TallestNear(Vector3 place)
    {
        float HeightOf(BuildingState building) => Definitions.GetBuilding(building.Definition).Exposure?.Height ?? 0f;
        return _buildings.Where(building => building.IsOperational && building.Side != SideId.Neutral && !IsCamp(building.Definition))
            .OrderByDescending(building => HeightOf(building) - (DistanceToEdge(building, place) * 0.1f)).ThenBy(building => building.Id.Value).FirstOrDefault();
    }

    /// <summary>The road cell near <paramref name="glade"/> where most others meet, the nearest of those; null without roads.</summary>
    private Vector3? BusiestRoadNear(GladeState glade)
    {
        if (_roads is not Roads.RoadNetwork roads)
        {
            return null;
        }

        Vector3? best = null;
        float most = float.MinValue;
        for (int cell = 0; cell < BuildGrid.CellsX * BuildGrid.CellsZ; cell++)
        {
            if (!roads.At(cell).IsForFeet)
            {
                continue;
            }

            Vector3 at = roads.CenterOf(cell);
            float worth = (BitOperations.PopCount((uint)roads.LinksOf(cell)) * 10f) - (UnitMover.FlatDistance(at, glade.Position) * 0.5f);
            if (worth > most)
            {
                (best, most) = (at, worth);
            }
        }

        return best;
    }

    /// <summary>
    /// The place at the edge of the Map from where <paramref name="creature"/> walks longest to its Glade, as long as it gets there within the clock; else the one with the shortest way. Null when it can get to none.
    /// </summary>
    private Vector3? EdgeOfMapFrom(GladeState glade, UnitState creature)
    {
        Vector2 half = ((Map?.Size ?? Settings.MapSize) * 0.5f) - new Vector2(2f);
        float budget = glade.ClockEndsAt is long end ? TickRate.SecondsOf((int)(end - _tick)) * creature.Speed * 0.9f : float.MaxValue;
        (Vector3? longest, float most) = (null, 0f);
        (Vector3? shortest, float least) = (null, float.MaxValue);
        for (int i = 0; i < EdgeDirections; i++)
        {
            Vector3 way = Direction(i * 2 * SimMath.Pi / EdgeDirections);
            float scale = SimMath.Min(half.X / SimMath.Max(0.001f, SimMath.Abs(way.X)), half.Y / SimMath.Max(0.001f, SimMath.Abs(way.Z)));
            if (!TryValidateDestination(creature.Id, way * scale, out Vector3 sampled, out Vector3[]? path) || path == null)
            {
                continue;
            }

            float length = PathLength(creature.Position, path);
            if (length <= budget && length > most)
            {
                (longest, most) = (sampled, length);
            }

            if (length < least)
            {
                (shortest, least) = (sampled, length);
            }
        }

        return longest ?? shortest;
    }

    /// <summary>Remembers which Side hit a creature last.</summary>
    private void NoteHitOnCreature(EntityId unit, SideId by)
    {
        int index = _creatures.FindIndex(creature => creature.Unit == unit);
        if (index >= 0)
        {
            _creatures[index] = _creatures[index] with { LastHitBy = by };
            if (FindGlade(_creatures[index].Glade) is { IsAsleep: true } glade)
            {
                WakeUp(glade);
            }
        }
    }

    /// <summary>Drops the creatures that are gone. Whoever beat the last one of a Glade has given the answer that is for that.</summary>
    private void DropGoneCreatures(GladeState glade)
    {
        SideId beatenBy = SideId.Neutral;
        bool isAnyLeft = false;
        for (int i = _creatures.Count - 1; i >= 0; i--)
        {
            GladeCreature creature = _creatures[i];
            if (creature.Glade != glade.Id)
            {
                continue;
            }

            if (!_unitsById.TryGetValue(creature.Unit, out UnitState? unit) || !unit.IsAlive)
            {
                beatenBy = beatenBy == SideId.Neutral ? creature.LastHitBy : beatenBy;
                _creatures.RemoveAt(i);
            }
            else if (unit.Neutral is { Goal: { Kind: NeutralGoalKind.Visit, Loops: false }, Step: VisitDone })
            {
                _creatures.RemoveAt(i);
                TakeOffMap(unit);
            }
            else
            {
                isAnyLeft = true;
            }
        }

        if (beatenBy != SideId.Neutral && !isAnyLeft && ContentOf(glade).Choices.FirstOrDefault(choice => choice.BeatsCreatures && CanStillChoose(glade, choice.Id, beatenBy)) is GladeChoiceRecord beaten)
        {
            AnswerGlade(glade, beaten, beatenBy, partner: null);
            DropGoneChoices(glade);
        }
    }

    private void TakeOffMap(UnitState unit)
    {
        ClearOrders(unit);
        unit.Mover.Disable(this);
        _units.Remove(unit);
        _places.Change();
        _unitsById.Remove(unit.Id);
    }
}

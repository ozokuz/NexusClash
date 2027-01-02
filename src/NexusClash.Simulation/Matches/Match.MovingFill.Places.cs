using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Economy;
using NexusClash.Simulation.MapGeneration;
using NexusClash.Simulation.Movement;
using NexusClash.Simulation.Navigation;
using NexusClash.Simulation.Weather;

namespace NexusClash.Simulation.Matches;

/// <summary>
/// Where the pieces of a fill that move lie when a match begins, and where each goes with a Storm: one step with its wind, or as far to the side of that as it takes to pass what it must not cover. It stays where
/// there is no such place. None ever lies near an HQ, on a Deposit that the rules spare or of a special place, on what is kept for something or where it would cut anybody off. In one Storm a building of every player is buried, of about
/// the same worth, or nobody's (<see cref="EvenLoss"/>).
/// </summary>
public sealed partial class Match
{
    /// <summary>How often places for one more piece near each HQ are drawn before there is none.</summary>
    private const int MovingTries = 8;
    private const int MovingPlacesOffered = 60;

    /// <summary>How far to the side of the wind a piece may pass something, in radians, in the order they are tried, and then how long the step is, as a part of a whole one.</summary>
    private static readonly System.Collections.Immutable.ImmutableArray<(float Turn, float Share)> _steps = [(0f, 1f), (0.4f, 1f), (-0.4f, 1f), (0.8f, 1f), (-0.8f, 1f), (0f, 0.6f), (0.4f, 0.6f), (-0.4f, 0.6f)];

    /// <summary>A place where a piece would bury one building of a player, and nothing else of anybody's.</summary>
    private readonly record struct Burial(int Piece, Vector3 Place, EntityId Building, float Worth);

    private void LayMovingPieces()
    {
        if (MovingRules is not MovingFillRecord rules)
        {
            return;
        }

        var random = MatchRandom.ForMovingFill(Settings.MapSeed, 0);
        List<Vector3> hqs = HqPlaces();
        for (int round = 0; round < rules.ForEachSide; round++)
        {
            for (int attempt = 0; attempt < MovingTries; attempt++)
            {
                // Every other one begins on a Deposit, so that the first Storm already frees something.
                if (PlacesForPieces(rules, hqs, onDeposits: round % 2 == 0 && attempt < MovingTries / 2, random) is { } places)
                {
                    places.ForEach(LayPiece);
                    break;
                }
            }
        }
    }

    /// <summary>A place near each of <paramref name="hqs"/>, all as far from theirs as the crow flies; null when somebody has none.</summary>
    private List<Vector3>? PlacesForPieces(MovingFillRecord rules, List<Vector3> hqs, bool onDeposits, MatchRandom random)
    {
        float way = rules.ClearOfHq + ((rules.FarFromHq - rules.ClearOfHq) * (float)random.NextDouble());
        List<Vector3> places = [];
        foreach (Vector3 hq in hqs)
        {
            List<Vector3> offered = onDeposits
                ? [.. _deposits.Where(deposit => deposit.PlaceGood != null && !deposit.IsDepleted).Select(deposit => deposit.Position).OrderBy(place => SimMath.Abs(UnitMover.FlatDistance(place, hq) - way)).Take(MovingPlacesOffered)]
                : [.. Enumerable.Range(0, MovingPlacesOffered).Select(_ => hq + (SimMath.Direction(random.NextDouble() * 2.0 * SimMath.Pi) * way))];
            int found = offered.FindIndex(place => IsNearestTo(hq, SnapRing(MovingFill!, place)) && MayLie(rules, -1, SnapRing(MovingFill!, place), places));
            if (found < 0)
            {
                return null;
            }

            places.Add(SnapRing(MovingFill!, offered[found]));
        }

        return places;

        bool IsNearestTo(Vector3 hq, Vector3 place) => SimMath.Abs(UnitMover.FlatDistance(hq, place) - way) <= rules.Step
            && hqs.TrueForAll(other => other == hq || UnitMover.FlatDistance(other, place) >= UnitMover.FlatDistance(hq, place));
    }

    /// <summary>Chooses where each piece goes with the next Storm, a moment before the first Side can see its Omen.</summary>
    private void PlanMoves()
    {
        if (MovingRules is not MovingFillRecord rules || _movingPieces.Count == 0 || !IsTimeToPlan(_movedStorm))
        {
            return;
        }

        WeatherState weather = _weather!;
        _movedStorm = weather.Number;
        Burial?[] next = ChooseMoves(rules, MatchRandom.ForMovingFill(Settings.EventSeed, weather.Number));
        long first = TicksOf(WeatherPhase.Storm) * rules.FirstPercent / 100;
        long last = TicksOf(WeatherPhase.Storm) * rules.LastPercent / 100;
        for (int i = 0; i < next.Length; i++)
        {
            if (next[i] is Burial to)
            {
                // Those that bury a building of each Side go at once, and first: somebody may end the Storm before its time.
                long at = to.Building.IsNone ? first + ((last - first) * i / SimMath.Max(1, next.Length - 1)) : first;
                _coming.Add(new ComingDeposit(AllocateId(), 0, to.Place, weather.Number, at, Hits: to.Building, Moves: i + 1));
            }
        }
    }

    /// <summary>Where each piece goes; null for one that stays.</summary>
    private Burial?[] ChooseMoves(MovingFillRecord rules, MatchRandom random)
    {
        Burial?[] next = new Burial?[_movingPieces.Count];
        List<SideId> players = [.. _sides.Where(side => !IsOutOfPlay(side))];
        List<BuildingState> theirs = _buildings.FindAll(building => building.IsAlive && players.Contains(building.Side));
        HashSet<SideId> hit = [];
        for (int i = 0; i < next.Length; i++)
        {
            if (StepsOf(i).Select(place => (Vector3?)place).FirstOrDefault(place => MayLie(rules, i, place!.Value, [])) is Vector3 by)
            {
                hit.UnionWith(theirs.Where(building => IsUnderPiece(building, by)).Select(building => building.Side));
            }
        }

        if (EvenLoss.HitsEverybody(hit.Count, players.Count, random) && EvenLoss.OneEach(
                [.. players.Select(side => BurialsOf(rules, side, theirs))], burial => burial.Worth, (one, other) => one.Piece != other.Piece && !AreTouching(one.Place, other.Place), random) is { } burials)
        {
            burials.ForEach(burial => next[burial.Piece] = burial);
        }

        for (int i = 0; i < next.Length; i++)
        {
            List<Vector3> taken = [.. next.Where(other => other != null).Select(other => other!.Value.Place)];
            if (next[i] == null && StepsOf(i).Select(place => (Vector3?)place).FirstOrDefault(place => !theirs.Exists(building => IsUnderPiece(building, place!.Value)) && MayLie(rules, i, place!.Value, taken)) is Vector3 to)
            {
                next[i] = new Burial(i, to, EntityId.None, 0f);
            }
        }

        return next;
    }

    private List<Burial> BurialsOf(MovingFillRecord rules, SideId side, List<BuildingState> theirs)
    {
        List<Burial> found = [];
        for (int i = 0; i < _movingPieces.Count; i++)
        {
            foreach (Vector3 place in StepsOf(i))
            {
                List<BuildingState> under = theirs.FindAll(building => IsUnderPiece(building, place));
                if (under is [{ IsUnderConstruction: false } only] && only.Side == side && MayLie(rules, i, place, []))
                {
                    found.Add(new Burial(i, place, only.Id, WorthOf(only)));
                }
            }
        }

        return found;
    }

    /// <summary>Where piece number <paramref name="index"/> could go with the next Storm, the best first. One that was cleared may form again where it lay.</summary>
    private IEnumerable<Vector3> StepsOf(int index)
    {
        MovingPiece piece = _movingPieces[index];
        float yaw = ComingStorm.WindYaw;
        foreach ((float turn, float share) in _steps)
        {
            yield return SnapRing(MovingFill!, piece.Place + (new Vector3((float)SimMath.Sin(yaw + turn), 0f, (float)SimMath.Cos(yaw + turn)) * (MovingRules!.Step * share)));
        }

        if (StandingPiece(piece) == null)
        {
            yield return piece.Place;
        }
    }

    private bool IsUnderPiece(BuildingState building, Vector3 place) => IsUnderRing(building, new NavFootprint(place, MovingFill!.Footprint));

    private bool AreTouching(Vector3 one, Vector3 other)
    {
        Vector2 size = MovingFill!.Footprint;
        return PlacementPreview.FootprintsOverlap(one, (size.X * 0.5f) + FreeRoundRing, (size.Y * 0.5f) + FreeRoundRing, other, size);
    }

    /// <summary>True when piece number <paramref name="index"/>, or a new one for -1, may lie at <paramref name="place"/> while others come to <paramref name="taken"/>. Players' buildings don't count here.</summary>
    private bool MayLie(MovingFillRecord rules, int index, Vector3 place, List<Vector3> taken)
    {
        Vector2 half = MovingFill!.Footprint * 0.5f;
        NavFootprint ground = new(place, MovingFill.Footprint);
        if (!BuildGrid.TryCellAt(place - new Vector3(half.X, 0f, half.Y), out _, out _) || !BuildGrid.TryCellAt(place + new Vector3(half.X - 0.01f, 0f, half.Y - 0.01f), out _, out _)
            || !IsClearOfHqs(place, rules.ClearOfHq) || Map?.Terrain.IsLevelArea(place, half.X, half.Y) == false || IsOnWater(place, half.X, half.Y) || OverlapsStaticObstacle(place, half.X, half.Y)
            || OverlapsPlace(place, half.X, half.Y) || IsKeptClearByPlace(place) || _glades.Exists(glade => PlacementPreview.FootprintsOverlap(place, half.X, half.Y, glade.Screen.Position, new Vector2(glade.Screen.Cells * BuildGrid.CellSize)))
            || taken.Exists(other => AreTouching(other, place)) || _movingPieces.Where((other, i) => i != index && StandingPiece(other) != null).Any(other => AreTouching(other.Place, place))
            || _buildings.Exists(building => building.IsAlive && (building.Side == SideId.Neutral || IsHq(building)) && IsUnderRing(building, ground)))
        {
            return false;
        }

        foreach (DepositState deposit in DepositsTouching(place, half.X, half.Y))
        {
            if ((PlaceOf(deposit) != null || (deposit.PlaceGood is DefinitionId good && rules.Spares.Contains(good))) && IsOver(ground, deposit))
            {
                return false;
            }
        }

        return !ShutsInUnderPiece(ground, taken);
    }

    /// <summary>True when a piece on <paramref name="ground"/>, with others at <paramref name="taken"/>, would close somebody's last way out. Who or what it covers itself doesn't count: people leave before.</summary>
    private bool ShutsInUnderPiece(NavFootprint ground, List<Vector3> taken)
    {
        if (IsInTheOpen(ground))
        {
            return false;
        }

        WalkingGround walking = new(GroundCorners, [.. Pathfinder.Footprints.Values, .. taken.Select(other => new NavFootprint(other, MovingFill!.Footprint))]);
        Vector2 half = ground.Size * 0.5f;
        return walking.ShutsAnyIn(ground, [.. BuildingsAndUnits().Where(each => !Overlaps(each, ground.Center, half.X, half.Y))]);
    }
}

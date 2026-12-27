using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Glades;
using NexusClash.Simulation.Glades.Ruins;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.MapGeneration;
using NexusClash.Simulation.Navigation;
using NexusClash.Simulation.Units;

namespace NexusClash.Simulation.Matches;

/// <summary>
/// The Cover of Glades: it stands in the way of feet and eyes. For the Pathfinder it is as few footprints as cover its cells, under entity ids below any other; for the Fog it is the <see cref="CoverScreens"/>. Both change in the
/// tick a cell is cleared.
/// </summary>
public sealed partial class Match : IGladeHost
{
    /// <summary>The footprints of Glades have ids from here down. Those of Rail-bed are above.</summary>
    private const int FirstCoverId = -(1 << 24);

    /// <summary>How many ids each Glade has: one for each cell, and the last for what stands in the middle.</summary>
    private const int CoverIds = 4096;

    private readonly List<CoverScreen> _screens = [];

    /// <summary>Goes up whenever some Cover changes. It only tells what was worked out before from what holds still, so it is no state.</summary>
    private int _coverVersion;

    /// <summary>What still stands round each Glade, in entity-id order.</summary>
    internal List<CoverScreen> CoverScreens => _screens;

    internal int CoverVersion => _coverVersion;

    private static bool IsCoverId(EntityId id) => id.Value <= FirstCoverId;

    /// <summary>The cells of Glade number <paramref name="index"/> that nobody walks on, as few rectangles, each under the id of its first cell.</summary>
    private List<KeyValuePair<EntityId, NavFootprint>> CoverFootprints(int index)
    {
        GladeState glade = _glades[index];
        CoverScreen screen = glade.Screen;
        int first = FirstCoverId - (index * CoverIds);
        bool isInTheWay = !GladeRules!.GetCover(glade.Cover).CarriesPeople;
        List<KeyValuePair<EntityId, NavFootprint>> found = [.. RectanglesOf(screen, cell => (isInTheWay && screen[cell]) || IsShut(glade, cell)).Select(each => new KeyValuePair<EntityId, NavFootprint>(new EntityId(first - each.Cell), each.Ground))];
        if (CentreOf(glade) is NavFootprint centre)
        {
            found.Add(new(new EntityId(first - CoverIds + 1), centre));
        }

        return found;
    }

    /// <summary>The cells of <paramref name="screen"/> for which <paramref name="stands"/> is true, as few rectangles, each with its first cell.</summary>
    private static List<(int Cell, NavFootprint Ground)> RectanglesOf(CoverScreen screen, System.Func<int, bool> stands)
    {
        List<(int, NavFootprint)> found = [];
        bool[] isTaken = new bool[screen.Count];
        bool IsLeft(int x, int z) => !isTaken[(z * screen.Cells) + x] && stands((z * screen.Cells) + x);
        for (int cell = 0; cell < screen.Count; cell++)
        {
            (int x, int z) = (cell % screen.Cells, cell / screen.Cells);
            if (!IsLeft(x, z))
            {
                continue;
            }

            int width = 1;
            while (x + width < screen.Cells && IsLeft(x + width, z))
            {
                width++;
            }

            int depth = 1;
            while (z + depth < screen.Cells && Enumerable.Range(x, width).All(column => IsLeft(column, z + depth)))
            {
                depth++;
            }

            for (int row = z; row < z + depth; row++)
            {
                System.Array.Fill(isTaken, true, (row * screen.Cells) + x, width);
            }

            Vector2 size = new(width * BuildGrid.CellSize, depth * BuildGrid.CellSize);
            Vector3 center = new(screen.Corner.X + (x * BuildGrid.CellSize) + (size.X * 0.5f), screen.Position.Y, screen.Corner.Y + (z * BuildGrid.CellSize) + (size.Y * 0.5f));
            found.Add((cell, new NavFootprint(center, size)));
        }

        return found;
    }

    /// <summary>The ground under what stands in the middle of <paramref name="glade"/>; null when nothing does. From outside nobody could tell, as no way leads there.</summary>
    private NavFootprint? CentreOf(GladeState glade) =>
        glade is { HasCentre: true, HasWay: false } && ContentOf(glade) is { WidthCells: > 0, DepthCells: > 0 } content
            ? GladeSites.CentreOf(BuildGrid, glade.Position, content.WidthCells, content.DepthCells)
            : null;

    /// <summary>Tells the Pathfinder what stands round Glade number <paramref name="index"/> now.</summary>
    private void PushCover(int index)
    {
        _coverVersion++;
        List<KeyValuePair<EntityId, NavFootprint>> standing = CoverFootprints(index);
        HashSet<EntityId> kept = [.. standing.Where(each => Pathfinder.Footprints.TryGetValue(each.Key, out NavFootprint before) && before == each.Value).Select(each => each.Key)];
        int first = FirstCoverId - (index * CoverIds);
        foreach (EntityId id in Pathfinder.Footprints.Keys.Where(id => id.Value <= first && id.Value > first - CoverIds && !kept.Contains(id)).OrderByDescending(id => id.Value).ToArray())
        {
            Pathfinder.RemoveFootprint(id);
        }

        foreach ((EntityId id, NavFootprint footprint) in standing.Where(each => !kept.Contains(each.Key)))
        {
            Pathfinder.SetFootprint(id, footprint);
        }
    }

    /// <summary>All ground where nothing rolls because of Glades, for whatever plans round it: people may walk over some of it.</summary>
    private IEnumerable<NavFootprint> CoverSolids() => _glades.SelectMany(glade => RectanglesOf(glade.Screen, cell => glade.Screen[cell]).Select(each => each.Ground).Concat(CentreOf(glade) is NavFootprint centre ? [centre] : []));

    /// <summary>The same as far as <paramref name="side"/> knows: a lane it hasn't seen isn't there.</summary>
    private IEnumerable<NavFootprint> KnownCoverSolids(SideId side) => _glades.SelectMany(glade =>
    {
        bool[]? known = glade.KnownCuts[(int)side];
        IEnumerable<NavFootprint> solids = RectanglesOf(glade.Screen, cell => glade.Screen.IsOfRing(cell) && known?[cell] != true).Select(each => each.Ground);
        return KnowsContent(side, glade) && CentreOf(glade) is NavFootprint centre ? solids.Append(centre) : solids;
    });

    /// <summary>The whole of every Glade, with its Cover: nothing neutral stands there.</summary>
    private IEnumerable<NavFootprint> GladeGrounds() => _glades.Select(glade => GroundOf(glade));

    private static NavFootprint GroundOf(GladeState glade) => new(glade.Position, new Vector2(glade.Screen.Cells * BuildGrid.CellSize));

    private static NavFootprint GroundOf(GladeState glade, int cell) => new(glade.Screen.CenterOf(cell), new Vector2(BuildGrid.CellSize));

    /// <summary>
    /// The cells a lane from the edge nearest <paramref name="from"/> takes away, straight in along x or z, the middle row first and then one row to each side when it is three wide. Empty when nothing stands there any more.
    /// </summary>
    private static List<int> LaneFrom(CoverScreen screen, Vector3 from, int width)
    {
        float x = (from.X - screen.Corner.X) / BuildGrid.CellSize;
        float z = (from.Z - screen.Corner.Y) / BuildGrid.CellSize;
        float half = screen.Cells * 0.5f;
        bool isAlongX = SimMath.Abs(x - half) >= SimMath.Abs(z - half);
        bool fromFar = (isAlongX ? x : z) > half;

        // Nearer to the rim of the open space a lane would run along the Cover instead of through it.
        int margin = screen.Ring + 1 + (width / 2);
        int row = SimMath.Clamp((int)SimMath.Floor(isAlongX ? z : x), margin, screen.Cells - 1 - margin);
        List<int> cells = [];
        for (int side = 0; side < width; side++)
        {
            int across = row + (side == 0 ? 0 : side % 2 == 1 ? (side + 1) / 2 : -side / 2);
            for (int step = 0; step < screen.Cells / 2; step++)
            {
                int along = fromFar ? screen.Cells - 1 - step : step;
                int cell = isAlongX ? (across * screen.Cells) + along : (along * screen.Cells) + across;
                if (screen.IsInside(cell))
                {
                    break;
                }

                if (screen[cell])
                {
                    cells.Add(cell);
                }
            }
        }

        return cells;
    }

    /// <summary>One tick of every lane of <paramref name="glade"/>: those at its front work, or it goes on alone.</summary>
    private void TickLanes(GladeState glade)
    {
        GladeCoverRecord? cover = null;
        int before = glade.Cuts.Count;
        for (int i = 0; i < glade.Lanes.Count; i++)
        {
            GladeLane lane = glade.Lanes[i];
            while (lane.Front is int gone && !glade.Screen[gone])
            {
                // Somebody else took it away.
                lane.Next++;
                lane.Work = lane.GoesOnAlone ? lane.Work : 0;
            }

            if (lane.Front == null)
            {
                continue;
            }

            cover ??= GladeRules!.GetCover(glade.Cover);
            GladeOpening opening = cover.Find(lane.Opening)!;
            if (lane.GoesOnAlone)
            {
                opening.GoOn(this, glade, lane);
            }
            else if (CountAtLane(glade, i, lane) is > 0 and int workers)
            {
                opening.Work(this, glade, lane, SimMath.Min(workers, GladeRules!.MostAtLane));
            }
        }

        if (glade.Cuts.Count > before)
        {
            PushCover(_glades.IndexOf(glade));
            if (!glade.IsOpen && HasWayIn(glade.Screen, cell => glade.Screen[cell]))
            {
                OpenGlade(glade, glade.Lanes.Find(lane => lane.Next > 0)?.Side ?? SideId.Neutral);
            }
        }
    }

    private void OpenGlade(GladeState glade, SideId by)
    {
        glade.Open(_tick, by);
        NoteDeed(by, DeedKind.OpenGlade, what: glade.Id.Value);
        TellOfForbidden(glade);
        AddStrangeGlade(glade);
        BeginParts(glade);
        BeginInGlade(glade, by);
        _tickEvents.Add(new GladeOpened(_tick, by, glade.Position, glade.Id, IsLoud: GladeRules!.Survey != null || glade.Danger == GladeDanger.Forbidden));
    }

    /// <summary>True when one can walk from outside to a cell of the open space.</summary>
    private static bool HasWayIn(CoverScreen screen, System.Func<int, bool> stands)
    {
        bool[] isReached = new bool[screen.Count];
        Queue<int> next = new();
        void Reach(int cell)
        {
            if (!isReached[cell] && !stands(cell))
            {
                isReached[cell] = true;
                next.Enqueue(cell);
            }
        }

        for (int i = 0; i < screen.Cells; i++)
        {
            Reach(i);
            Reach(screen.Count - 1 - i);
            Reach(i * screen.Cells);
            Reach((i * screen.Cells) + screen.Cells - 1);
        }

        while (next.TryDequeue(out int cell))
        {
            if (screen.IsInside(cell))
            {
                return true;
            }

            int x = cell % screen.Cells;
            if (x > 0)
            {
                Reach(cell - 1);
            }

            if (x < screen.Cells - 1)
            {
                Reach(cell + 1);
            }

            if (cell >= screen.Cells)
            {
                Reach(cell - screen.Cells);
            }

            if (cell < screen.Count - screen.Cells)
            {
                Reach(cell + screen.Cells);
            }
        }

        return false;
    }

    int IGladeHost.MostAtLane => GladeRules!.MostAtLane;

    int IGladeHost.LeastTicksToOpen(GladeState glade) => (int)TicksOf(GladeRules!.LeastOpenSecondsOf(glade.Danger));

    void IGladeHost.Clear(GladeState glade, int cell)
    {
        glade.Screen.Set(cell, false);
        glade.Cuts.Add(cell);
        glade.IsGateBroken |= glade.Gate.Contains(cell);
    }

    void IGladeHost.GiveFromCover(SideId side, GoodAmount goods, Vector3 at)
    {
        if (_stores == null)
        {
            Goods.Deposit(side, GoodsContext.SideWide, goods.Good, goods.Amount);
        }
        else
        {
            _stores.Note(GoodsFlow.Gathered, [goods]);
            Spill([goods], at);
        }
    }

    void IGladeHost.SoundBlast(SideId side, Vector3 at) => _tickEvents.Add(new GladeBlasted(_tick, side, at));

    /// <summary>Why no <paramref name="building"/> of <paramref name="side"/> can stand here because of the Glades (<see cref="GladeSites.Check"/>).</summary>
    private PlacementRejection CheckGlades(SideId side, DefinitionId building, Vector3 center, float halfX, float halfZ)
    {
        bool isCamp = IsCamp(building);
        var rebuilt = Definitions.GetBuilding(building).Ruin as Rebuilt;
        foreach (GladeState glade in _glades)
        {
            if (GladeSites.Check(glade.Screen, isCamp, KnowsOpen(side, glade) && !glade.IsOver, CampOf(glade, side) != null, CentreOf(glade), center, halfX, halfZ, rebuilt == null ? null : CanWakeIn(side, glade, rebuilt)) is PlacementRejection answer)
            {
                return answer;
            }
        }

        return isCamp ? PlacementRejection.NeedsOpenGlade : rebuilt != null ? PlacementRejection.NeedsEmptiedGlade : PlacementRejection.None;
    }

    /// <summary>How many Workers stand near enough to the front of lane number <paramref name="number"/> to work there. In a narrow lane those behind hand on what the first takes away.</summary>
    private int CountAtLane(GladeState glade, int number, GladeLane lane)
    {
        if (!lane.IsPaid || lane.Front is not int front)
        {
            return 0;
        }

        int count = 0;
        foreach (GladeErrand errand in _gladeErrands)
        {
            if (errand.Glade == glade.Id && errand.Kind == GladeErrandKind.Open && errand.Lane == number && _unitsById.TryGetValue(errand.Unit, out UnitState? unit) && unit.IsAlive && IsAtGround(unit, GroundOf(glade, front), LaneReach))
            {
                count++;
            }
        }

        return count;
    }
}

using System.Collections.Generic;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Carts;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.MapGeneration;
using NexusClash.Simulation.Units;
using NexusClash.Simulation.Weather;

namespace NexusClash.Simulation.Matches;

/// <summary>
/// Islands that their own Deposits hold up (<see cref="KeelRecord"/>, ADR 0056). Who takes too much makes one lean, and nobody builds there any more. Who takes the last makes it fall with the first gust of the next Storm that still has its whole Omen
/// ahead: then its ground closes for good (<see cref="GroundClock"/>), and everything on it is gone. People get off as from any ground that closes.
/// </summary>
public sealed partial class Match
{
    /// <summary>How often the keels are counted, in ticks.</summary>
    private const int KeelLookTicks = 15;

    /// <summary>The islands that can fall, in the order of their marks. Filled in the first tick, when every Deposit is there.</summary>
    private readonly List<IslandState> _islands = [];

    private KeelRecord? Keel => HasTimedGround ? Environment.TimedGround!.Keel : null;

    /// <summary>The islands that can fall, in the order of their marks; empty in a match without any.</summary>
    internal IReadOnlyList<IslandState> Islands => _islands;

    /// <summary>The marks of the islands where nobody builds any more, as a mask.</summary>
    internal int LeaningIslands => Keel is KeelRecord keel ? IslandsWhere(island => island.Percent < keel.LeansBelowPercent) : 0;

    /// <summary>The marks of the islands that are gone once the <paramref name="phase"/> of Storm number <paramref name="storm"/> is there, as a mask.</summary>
    private int IslandsGoneBy(int storm, WeatherPhase phase) =>
        IslandsWhere(island => island.FallsInStorm > 0 && (island.FallsInStorm < storm || (island.FallsInStorm == storm && phase == WeatherPhase.Storm)));

    private int IslandsWhere(System.Predicate<IslandState> isIt)
    {
        int marks = 0;
        foreach (IslandState island in _islands)
        {
            marks |= isIt(island) ? 1 << (island.Mark - 1) : 0;
        }

        return marks;
    }

    private void TickIslands()
    {
        if (Keel is not KeelRecord keel || Map!.Terrain is not MapTerrain terrain)
        {
            return;
        }

        if (_islands.Count == 0)
        {
            FindIslands(terrain, keel);
        }

        if (_tick % KeelLookTicks != 0 || _weather == null)
        {
            return;
        }

        foreach (IslandState island in _islands)
        {
            if (island.Start == 0 || island.FallsInStorm > 0)
            {
                continue;
            }

            bool leaned = island.Percent < keel.LeansBelowPercent;
            island.Left = KeelOf(terrain, keel, island.Mark);
            if (island.Left == 0)
            {
                // Everybody has a whole Omen to get off.
                island.FallsInStorm = Weather!.Phase == WeatherPhase.Calm ? Weather.Number : Weather.Number + 1;
                _groundClock = null;
                _tickEvents.Add(new IslandWillFall(_tick, SideId.Neutral, island.Center, island.Mark));
            }
            else if (!leaned && island.Percent < keel.LeansBelowPercent)
            {
                _tickEvents.Add(new IslandLeans(_tick, SideId.Neutral, island.Center, island.Mark));
            }
        }
    }

    private void FindIslands(MapTerrain terrain, KeelRecord keel)
    {
        IslandsRecord islands = Environment.TimedGround!.Land!.Islands!;
        for (int mark = 1; mark < islands.BridgeMark; mark++)
        {
            Vector3 sum = Vector3.Zero;
            int cells = 0;
            for (int cell = 0; cell < terrain.CellCount; cell++)
            {
                if (terrain.MarkAt(cell) == mark)
                {
                    sum += terrain.CellCenter(cell);
                    cells++;
                }
            }

            if (cells > 0)
            {
                int start = KeelOf(terrain, keel, mark);
                _islands.Add(new IslandState(mark, sum / cells) { Start = start, Left = start });
            }
        }
    }

    /// <summary>How much of what holds it up the island with <paramref name="mark"/> has.</summary>
    private int KeelOf(MapTerrain terrain, KeelRecord keel, int mark)
    {
        int left = 0;
        foreach (DepositState deposit in _deposits)
        {
            left += deposit.Good == keel.Good && terrain.MarkAt(deposit.Position) == mark ? deposit.RemainingYield : 0;
        }

        return left;
    }

    /// <summary>The islands with a mark in <paramref name="marks"/> go, and with them everything but the people: those are brought to open ground.</summary>
    private void DropIslands(int marks)
    {
        MapTerrain terrain = Map!.Terrain;
        foreach (BuildingState building in _buildings.FindAll(building => building.IsAlive && terrain.IsAreaClosed(building.Position, building.Footprint.X * 0.5f, building.Footprint.Y * 0.5f, marks)))
        {
            foreach (UnitState unit in UnitsInsideOf(building.Id))
            {
                LeaveBuilding(unit, building);
            }

            HarmByStorm(building, building.Hp);
        }

        foreach (CartState cart in new List<CartState>(_fleet?.Carts ?? []))
        {
            if (cart.Place == CartPlace.Road && terrain.IsClosedAt(cart.Position, marks))
            {
                LoseCart(_fleet!, cart);
            }
        }

        foreach (GroundPile pile in _piles)
        {
            if (terrain.IsClosedAt(pile.Position, marks))
            {
                _stores?.Note(GoodsFlow.Flattened, [new GoodAmount(pile.Good, pile.Amount)]);
                pile.Take(pile.Amount);
            }
        }

        foreach (DepositState deposit in new List<DepositState>(_deposits))
        {
            if (!deposit.IsDepleted && terrain.IsClosedAt(deposit.Position, marks))
            {
                deposit.Extract(deposit.RemainingYield, null);
                deposit.TakeLoose();
                _leaving.Add(deposit.Id);
            }
        }

        foreach (IslandState island in _islands)
        {
            if ((marks & (1 << (island.Mark - 1))) != 0)
            {
                _tickEvents.Add(new IslandFell(_tick, SideId.Neutral, island.Center, island.Mark));
            }
        }
    }

    private void WalkIslands(IStateWalker walker) => WalkList<IslandState>(walker, _islands, island => IslandState.Walk(walker, island));
}

/// <summary>An island that can fall: with which mark, where its middle is and what holds it up.</summary>
internal sealed class IslandState(int mark, Vector3 center)
{
    public int Mark { get; } = mark;
    public Vector3 Center { get; } = center;

    /// <summary>How much of it there was at the start, and is left.</summary>
    public int Start { get; init; }
    public int Left { get; set; }

    /// <summary>The number of the Storm it falls in; 0 while it stays up.</summary>
    public int FallsInStorm { get; set; }

    /// <summary>How much of it is left, in percent; one that nothing holds up from the start never falls and counts as whole.</summary>
    public int Percent => Start == 0 ? 100 : (int)(((long)Left * 100) + Start - 1) / Start;

    internal static IslandState Walk(IStateWalker walker, IslandState? island)
    {
        int mark = island?.Mark ?? 0;
        Vector3 center = island?.Center ?? default;
        int start = island?.Start ?? 0;
        int left = island?.Left ?? 0;
        int falls = island?.FallsInStorm ?? 0;
        walker.Walk(ref mark);
        walker.Walk(ref center);
        walker.Walk(ref start);
        walker.Walk(ref left);
        walker.Walk(ref falls);
        return island ?? new IslandState(mark, center) { Start = start, Left = left, FallsInStorm = falls };
    }
}

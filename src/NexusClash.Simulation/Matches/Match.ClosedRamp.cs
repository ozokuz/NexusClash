using System.Collections.Generic;
using System.Linq;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Economy;
using NexusClash.Simulation.Events;
using NexusClash.Simulation.MapGeneration;
using NexusClash.Simulation.Navigation;
using NexusClash.Simulation.Views;

namespace NexusClash.Simulation.Matches;

/// <summary>
/// The Ramp that begins the match closed (<see cref="ClosedRampRules"/>) until a Map event opens it, and the toll that buildings on the High ground behind it pay from then on. Nobody walks over it before, and there is always
/// another way up.
/// </summary>
public sealed partial class Match
{
    /// <summary>Who gets how much of each toll, in thousandths. Empty before it is open.</summary>
    private readonly List<WorkShare> _tollShares = [];

    /// <summary>The cells of the High ground it leads up to. They follow from the Map, so they are no state.</summary>
    private readonly HashSet<int> _tolledCells = [];

    /// <summary>What stands in the way on it; none on a Map without one.</summary>
    private EntityId _rampBarrier;

    private bool _isRampOpen;
    private Credits _toll;

    /// <summary>The number of the Ramp among the <see cref="GroundsForEvents"/>; negative without one.</summary>
    private int ClosedRampGround => EventRules?.ClosedRamp is ClosedRampRules rules ? _eventGrounds.FindIndex(ground => ground.Use == rules.Use) : -1;

    /// <summary>The Ramp that was or is closed, as everybody sees it; null on a Map without one.</summary>
    internal ClosedRampView? ClosedRamp => _rampBarrier.IsNone ? null : new ClosedRampView(ClosedRampGround, _isRampOpen, _toll, [.. _tollShares]);

    /// <summary>True when a building at <paramref name="position"/> pays the toll, or will once the Ramp is open.</summary>
    internal bool IsTolled(System.Numerics.Vector3 position) =>
        _tolledCells.Count > 0 && Settings.Map!.Terrain.TryWorldToCell(position, out int x, out int z) && _tolledCells.Contains(Settings.Map.Terrain.Index(x, z));

    private void CloseRamp()
    {
        if (ClosedRampGround is not (>= 0 and int index) || Settings.Map is not GeneratedMap map)
        {
            return;
        }

        MapTerrain terrain = map.Terrain;
        ReservedPlace place = _eventGrounds[index];
        terrain.TryWorldToCell(place.Position, out int x, out int z);
        MapRamp ramp = terrain.Ramps.First(each => each.Contains(x, z));
        var areas = LevelAreas.Compute(terrain);
        terrain.TryWorldToCell(ramp.TopLanding(terrain), out x, out z);
        _tolledCells.UnionWith(areas.Cells(areas.AreaOf(terrain.Index(x, z))));
        _rampBarrier = AllocateId();
        Pathfinder.SetFootprint(_rampBarrier, place.Footprint);
    }

    void IEventHost.OpenRamp(Credits toll, IReadOnlyList<WorkShare> shares)
    {
        if (_rampBarrier.IsNone || _isRampOpen)
        {
            return;
        }

        _isRampOpen = true;
        _toll = toll;
        _tollShares.AddRange(shares);
        Pathfinder.RemoveFootprint(_rampBarrier);
    }

    private KeyValuePair<EntityId, NavFootprint>? RampBarrier => _rampBarrier.IsNone || _isRampOpen ? null : new(_rampBarrier, _eventGrounds[ClosedRampGround].Footprint);

    /// <summary>
    /// Has the owner of each finished building behind the Ramp pay, whether it can or not, and gives that to those who opened it. Who did pays too, and gets its share back. A share of a Side that is out of the match goes to the
    /// others by what they have, and without any of them nobody pays.
    /// </summary>
    private void PayTolls()
    {
        if (!_isRampOpen || _toll <= default(Credits))
        {
            return;
        }

        WorkShare[] takers = [.. _tollShares.Where(share => !IsOutOfPlay(share.Side))];
        long whole = takers.Sum(share => (long)share.PerMille);
        if (whole == 0)
        {
            return;
        }

        long paid = 0;
        foreach (BuildingState building in _buildings)
        {
            if (building.IsOperational && building.Side != SideId.Neutral && !IsOutOfPlay(building.Side) && IsTolled(building.Position))
            {
                BooksOf(building.Side)!.Owe(_toll);
                paid += _toll.Hundredths;
            }
        }

        long left = paid;
        for (int i = 0; i < takers.Length; i++)
        {
            long part = i == takers.Length - 1 ? left : paid * takers[i].PerMille / whole;
            left -= part;
            if (part > 0)
            {
                BooksOf(takers[i].Side)!.Receive(new Credits(part));
            }
        }
    }

    /// <summary>Nothing on a Map without one, so its hashes don't know of it.</summary>
    private void WalkClosedRamp(IStateWalker walker)
    {
        if (ClosedRampGround < 0)
        {
            return;
        }

        walker.Walk(ref _rampBarrier);
        walker.Walk(ref _isRampOpen);
        walker.Walk(ref _toll);
        WalkList<WorkShare>(walker, _tollShares, share =>
        {
            SideId side = share.Side;
            int perMille = share.PerMille;
            walker.Walk(ref side);
            walker.Walk(ref perMille);
            return new WorkShare(side, perMille);
        });
    }
}

using System.Linq;
using Godot;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.MapGeneration;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Views;
using NexusClash.Simulation.Weather;
using NexusClash.Ui.Screens.Title;
using NexusClash.World;

namespace NexusClash.Systems.Lan;

/// <summary>
/// The "tide" two-process scenario: Long Combined on a world whose ground closes, with an Omen staged at once. A Worker of the Guest's stands on ground that only the Storm closes, and leaves it in time. Host and Guest each write
/// down in every tick which ground is closed, what comes next and how the Guest's people are, and <c>tools/run_lan_loopback.py</c> compares the two.
/// </summary>
public sealed partial class LanLoopbackTestDriver
{
    private static readonly DefinitionId _drownedMoor = new("drowned_moor");

    private int _closedBefore;
    private int _closedInStorm;
    private int _onClosedGround;

    private static string TideAccountOf(MatchView view) =>
        $"{AccountOf(view)}; ground {view.Ground?.Closed}, then {string.Join(' ', view.Ground?.Ahead.Select(change => $"{change.InSeconds:0.0}:{change.Closed}") ?? [])}";

    private void TickTideHost()
    {
        TitleScreenController? title = FindInCurrentScene<TitleScreenController>();
        if (_step == 0 && title != null)
        {
            HostLongCombinedIn(title, _drownedMoor);
            AdvanceStep(1);
        }
        else if (_step == 1 && !TryStartFromMatchSetup() && RunningLongCombined() is { Simulation: { } simulation } match)
        {
            if (simulation.Environment is not { TimedGround: TimedGroundRecord timed } || LowGroundNearGuest(match, timed) is not Vector3 low)
            {
                Fail($"{simulation.Environment.Id} has no ground that only a Storm closes.");
                return;
            }

            MatchStaging.SpawnUnit(match, SideId.Orange, _worker, low);
            MatchStaging.SetWeather(match, WeatherPhase.Omen, OmenSeconds, StormNumber);
            match.TickCompleted += WriteTide;
            GD.Print($"[LanLoopback:Host] Staged an Omen, and a Worker of the Guest's on low ground at {low}.");
            AdvanceStep(2);
        }
        else if (_step == 2 && RunningLongCombined() is { LastView.Weather.Phase: WeatherPhase.Storm } struck)
        {
            MatchStaging.SetWeather(struck, WeatherPhase.Storm, StormSeconds, StormNumber);
            AdvanceStep(3);
        }
        else if (_step == 3 && RunningLongCombined() is { LastView.Weather.Phase: WeatherPhase.Calm } calm)
        {
            calm.TickCompleted -= WriteTide;
            AdvanceStep(4);
        }
        else if (_step == 4 && _stepElapsed > 5f)
        {
            Pass($"Host led the Guest through a Storm that closed ground, in {_accounts.Count} ticks.");
        }

        void WriteTide(MatchController running) =>
            _accounts[running.Simulation!.Tick] = TideAccountOf(Observer.Observe(running.Simulation, Viewer.Of(SideId.Orange)));
    }

    /// <summary>The cell nearest to the Guest's HQ on ground that its own clock never closes and that can close.</summary>
    private Vector3? LowGroundNearGuest(MatchController match, TimedGroundRecord timed)
    {
        if (GetTree()?.CurrentScene is not NavSceneRoot { Arena.Map.Terrain: MapTerrain terrain })
        {
            return null;
        }

        int byClock = timed.Turns.Aggregate(0, (closed, turn) => closed | turn.Closed);
        Vector3 hq = match.OrangeHq!.GlobalPosition;
        return Enumerable.Range(0, terrain.CellCount)
            .Where(cell => terrain.MarkAt(cell) > 0 && !terrain.IsClosed(cell, byClock))
            .Select(cell => (Vector3?)terrain.CellCenter(cell).ToGodot())
            .MinBy(at => at!.Value.DistanceSquaredTo(hq));
    }

    private int PeopleOnClosedGround(MatchView view, int closed) =>
        GetTree()?.CurrentScene is NavSceneRoot { Arena.Map.Terrain: MapTerrain terrain } ? view.Units.Count(unit => unit.Side == SideId.Orange && terrain.IsClosedAt(unit.Position, closed)) : 0;

    private void TickTideGuest()
    {
        if (_step == 0)
        {
            JoinHostFromTitle();
            return;
        }

        if (RunningLongCombined() is not { LanSync.SnapshotsReceived: > 0 } match || match.LastView is not { Weather: { } weather, Ground: { } ground } view)
        {
            return;
        }

        _accounts[view.Tick] = TideAccountOf(view);
        if (_step == 1 && weather is { Phase: WeatherPhase.Omen, Number: StormNumber })
        {
            _closedBefore = ground.Closed;
            AdvanceStep(2);
        }
        else if (_step == 2)
        {
            _closedBefore |= weather.Phase == WeatherPhase.Omen ? ground.Closed : 0;
            _closedInStorm |= weather.Phase == WeatherPhase.Storm ? ground.Closed : 0;
            _onClosedGround = weather.Phase == WeatherPhase.Storm ? PeopleOnClosedGround(view, ground.Closed) : _onClosedGround;
            if (weather.Phase != WeatherPhase.Calm)
            {
                return;
            }

            if ((_closedInStorm & ~_closedBefore) == 0 || _onClosedGround > 0)
            {
                Fail($"The Storm should have closed more ground than {_closedBefore} and the Guest's people should have left it (closed: {_closedInStorm}, still there: {_onClosedGround}).");
                return;
            }

            AdvanceStep(3);
        }
        else if (_step == 3 && (_closedInStorm & ~ground.Closed) != 0)
        {
            Pass("Guest saw the Storm close low ground, its Worker get away from there, and the ground open again.");
        }
    }
}

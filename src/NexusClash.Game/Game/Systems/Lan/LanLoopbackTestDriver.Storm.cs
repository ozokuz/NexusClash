using System.Collections.Generic;
using System.Linq;
using Godot;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Views;
using NexusClash.Simulation.Weather;
using NexusClash.Ui.Screens.Title;

namespace NexusClash.Systems.Lan;

/// <summary>
/// The "storm" two-process scenario: Long Combined on open ground, with the clock of the Weather staged shortly before a Storm. The Guest has
/// more people than places, rings the bell, and those left outside are hurt. Host and Guest each write down what every tick of it was like for
/// the Guest, and <c>tools/run_lan_loopback.py</c> compares the two.
/// </summary>
public sealed partial class LanLoopbackTestDriver
{
    private const float OmenSeconds = 20f;
    private const float StormSeconds = 15f;
    private const int StormNumber = 3;
    private const int PeopleTooMany = 9;

    /// <summary>What the Guest knew in each tick of the Storm and the Omen before it, by tick; empty in any other scenario.</summary>
    private readonly SortedDictionary<long, string> _accounts = [];

    private MatchController? _heard;
    private StormPassed? _passed;
    private bool _wasHurt;
    private int _outside;

    /// <summary>The Weather, the places and everyone the Guest sees of its own, in one line.</summary>
    private static string AccountOf(MatchView view)
    {
        SideShelterView? shelter = view.Sides.First(side => side.Side == SideId.Orange).Shelter;
        IEnumerable<string> people = view.Units.Where(unit => unit.Side == SideId.Orange).OrderBy(unit => unit.Id.Value).Select(unit => $"{unit.Id.Value}:{unit.Hp}");
        return $"{view.Weather?.Phase} {view.Weather?.Number}, bell {shelter?.IsBellOn}, {shelter?.FreePlaces} of {shelter?.Places} free, {shelter?.Outside} outside, HP {string.Join(' ', people)}";
    }

    private void TickStormHost()
    {
        TitleScreenController? title = FindInCurrentScene<TitleScreenController>();
        if (_step == 0 && title != null)
        {
            HostLongCombined(title);
            AdvanceStep(1);
        }
        else if (_step == 1 && !TryStartFromMatchSetup() && RunningLongCombined() is { } match)
        {
            // In the lee of a wood nobody would be hurt.
            ClearGuestGround(match);
            for (int i = 0; i < PeopleTooMany; i++)
            {
                MatchStaging.SpawnUnit(match, SideId.Orange, _worker, AtGuest(match, 14f + i, 14f));
            }

            MatchStaging.SetWeather(match, WeatherPhase.Omen, OmenSeconds, StormNumber);
            match.TickCompleted += WriteAccount;
            GD.Print("[LanLoopback:Host] Staged an Omen, and more people for the Guest than it has places for.");
            AdvanceStep(2);
        }
        else if (_step == 2 && RunningLongCombined() is { LastView.Weather.Phase: WeatherPhase.Storm } struck)
        {
            // A whole Storm would take minutes.
            MatchStaging.SetWeather(struck, WeatherPhase.Storm, StormSeconds, StormNumber);
            AdvanceStep(3);
        }
        else if (_step == 3 && RunningLongCombined() is { LastView.Weather.Phase: WeatherPhase.Calm } calm)
        {
            calm.TickCompleted -= WriteAccount;
            AdvanceStep(4);
        }
        else if (_step == 4 && _stepElapsed > 5f)
        {
            Pass($"Host led the Guest through Storm {StormNumber}, in {_accounts.Count} ticks.");
        }

        void WriteAccount(MatchController running) =>
            _accounts[running.Simulation!.Tick] = AccountOf(Observer.Observe(running.Simulation, Viewer.Of(SideId.Orange)));
    }

    private void TickStormGuest()
    {
        if (_step == 0)
        {
            JoinHostFromTitle();
            return;
        }

        if (RunningLongCombined() is not { LanSync.SnapshotsReceived: > 0 } match || match.LastView is not { Weather: { } weather } view)
        {
            return;
        }

        if (_heard != match)
        {
            _heard = match;
            match.WeatherNews += news => _passed = news as StormPassed ?? _passed;
        }

        SideShelterView? shelter = view.Sides.First(side => side.Side == SideId.Orange).Shelter;
        if (weather.Phase != WeatherPhase.Calm)
        {
            _accounts[view.Tick] = AccountOf(view);
        }

        if (_step == 1 && weather is { Phase: WeatherPhase.Omen, Number: StormNumber } && shelter is { Outside: >= PeopleTooMany })
        {
            GD.Print($"[LanLoopback:Guest] The Omen: {shelter.Outside} outside, {shelter.FreePlaces} places. Ringing the bell.");
            match.Submit(MatchOrder.Bell(SideId.Orange, rings: true), outcome =>
            {
                if (!outcome.Succeeded)
                {
                    Fail($"The Guest could not ring the bell: {outcome.Rejection}.");
                }
            });
            AdvanceStep(2);
        }
        else if (_step == 2 && weather.Phase == WeatherPhase.Storm)
        {
            if (shelter is not { IsBellOn: true, FreePlaces: 0, Outside: > 0 })
            {
                Fail($"The bell should have filled every place and left some outside: {AccountOf(view)}.");
                return;
            }

            _outside = shelter.Outside;
            AdvanceStep(3);
        }
        else if (_step == 3)
        {
            _wasHurt |= view.Units.Any(unit => unit.Side == SideId.Orange && unit.Hp < unit.MaxHp);
            if (_passed == null)
            {
                return;
            }

            if (!_wasHurt || _passed.Caught != _outside)
            {
                Fail($"The Storm caught {_passed.Caught} of the Guest's people, who saw {_outside} outside (hurt: {_wasHurt}).");
                return;
            }

            Pass($"Guest rang the bell, had {_outside} people outside in Storm {StormNumber}, saw them hurt and heard that it caught {_passed.Caught}.");
        }
    }
}

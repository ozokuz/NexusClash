using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Power;
using NexusClash.Simulation.Weather;

namespace NexusClash.Simulation.Matches;

/// <summary>
/// Weather Engines (<see cref="WeatherEngineRecord"/>): a Side brings the next Storm on, holds it back or makes it worse somewhere. The clock and the strength are the same for everybody, and a
/// Storm always has all of its Omen, so nobody is hit without a warning. Everybody hears who did what, and where the machine stands.
/// </summary>
public sealed partial class Match
{
    private WeatherEngineRecord? EngineOf(BuildingState building) => Definitions.GetBuilding(building.Definition).KnowHow?.Engine;

    /// <summary>The lever <paramref name="side"/> has pulled for the Storm that is on or comes next; null before.</summary>
    internal WeatherLever? LeverOf(SideId side) =>
        _weather is WeatherState weather && CustomsOf(side) is CustomsState customs && customs.LeverCycle == weather.Number ? customs.Lever : null;

    /// <summary>True for a machine with all the power it needs.</summary>
    internal bool CanPullAt(BuildingState building) => HasFullPower(building);

    private OrderRejection PullLever(SideId issuer, MatchOrder order)
    {
        OrderRejection rejection = ValidateOwnBuilding(issuer, order.Target, out BuildingState? building);
        if (rejection != OrderRejection.None)
        {
            return rejection;
        }

        if (_weather is not WeatherState weather || EngineOf(building!) is not WeatherEngineRecord engine || order.Value is < 0 or > (int)WeatherLever.WorseWest)
        {
            return OrderRejection.InvalidOrder;
        }

        var lever = (WeatherLever)order.Value;
        rejection = weather.Phase == WeatherPhase.Storm ? OrderRejection.StormIsOn
            : !building!.IsOperational ? OrderRejection.NotOperational
            : LeverOf(issuer) != null ? OrderRejection.LeverPulled
            : lever == WeatherLever.Now && weather.Phase != WeatherPhase.Calm ? OrderRejection.OnlyInTheCalm
            : lever == WeatherLever.Back && weather.IsHeldBack ? OrderRejection.HeldBackAlready
            : !CanPullAt(building!) ? OrderRejection.LacksPower
            : OrderRejection.None;
        if (rejection != OrderRejection.None)
        {
            return rejection;
        }

        switch (lever)
        {
            case WeatherLever.Now:
                weather.Turn(WeatherPhase.Omen, TicksOf(WeatherPhase.Omen));
                break;
            case WeatherLever.Back:
                HoldBack(weather, engine.DelaySeconds * TickRate.TicksPerSecond);
                break;
            default:
                weather.WorseHalves |= lever.HalfOf();
                weather.WorsePercent = SimMath.Max(weather.WorsePercent, engine.WorsePercent);
                break;
        }

        // Only the first two put the clock somewhere else.
        if (lever is WeatherLever.Now or WeatherLever.Back)
        {
            FollowWeather();
        }

        CustomsState customs = CustomsOf(issuer)!;
        (customs.LeverCycle, customs.Lever) = (weather.Number, lever);
        _tickEvents.Add(new LeverPulled(_tick, issuer, building!.Position, building.Id, lever));
        return OrderRejection.None;
    }

    /// <summary>The Storm comes <paramref name="ticks"/> later. Out of an Omen it is Calm again until a new one begins, so everybody comes out and goes back to work.</summary>
    private void HoldBack(WeatherState weather, int ticks)
    {
        weather.IsHeldBack = true;
        int left = weather.TicksLeft + ticks;
        int omen = TicksOf(WeatherPhase.Omen);
        if (weather.Phase == WeatherPhase.Calm || left <= omen)
        {
            weather.TicksLeft = left;
        }
        else
        {
            weather.Turn(WeatherPhase.Calm, left - omen);
        }

        // Whoever was warned early may have rung its bell in the Calm.
        foreach (SideId side in _sides)
        {
            if (PhaseFor(side) == WeatherPhase.Calm && weather.Sides[(int)side] is { IsBellOn: true } own)
            {
                SoundAllClear(side, own, isStormOver: false);
            }
        }
    }
}

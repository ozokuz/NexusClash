using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Research;
using NexusClash.Simulation.Units;
using NexusClash.Simulation.Weather;

namespace NexusClash.Simulation.Matches;

/// <summary>
/// The Observatory (<see cref="SkyRecord"/>): its crew watches each Omen, and each Storm that its player dares it to, with an open dome. What it learned of one comes all at once when that is over, by the
/// share of the time that a whole crew watched. A Storm may hit an open dome, once.
/// </summary>
public sealed partial class Match
{
    /// <summary>True while the crew of <paramref name="building"/> has something to see.</summary>
    private bool WatchesSky(BuildingState building) => building.Learning.IsDomeOpen && _weather is { Phase: WeatherPhase.Omen or WeatherPhase.Storm };

    private OrderRejection SetDome(BuildingState building, bool isOpen)
    {
        if (Definitions.GetBuilding(building.Definition).Sky == null)
        {
            return OrderRejection.HasNoDome;
        }

        if (building.Learning.IsDomeOpen == isOpen)
        {
            return OrderRejection.AlreadySet;
        }

        building.Learning.IsDomeOpen = isOpen;
        return OrderRejection.None;
    }

    private void TickSky(BuildingState building, SkyRecord sky, SideResearch research)
    {
        if (_weather is not WeatherState weather)
        {
            return;
        }

        LearningState state = building.Learning;
        if (state.Phase != (int)weather.Phase)
        {
            var over = (WeatherPhase)state.Phase;
            int worth = over switch
            {
                WeatherPhase.Omen => sky.OmenKnowledge,
                WeatherPhase.Storm => sky.StormKnowledge,
                _ => 0,
            };
            float learned = worth * SimMath.Min(1f, state.Watched / (TicksOf(over) / TickRate.TicksPerSecond));
            (state.Phase, state.Watched, state.IsHitDecided) = ((int)weather.Phase, 0f, false);
            if (learned >= 1f)
            {
                SpreadKnowledge(building.Side, research, learned);
                _tickEvents.Add(new KnowledgeGained(_tick, building.Side, building.Position, over == WeatherPhase.Omen ? KnowledgeSource.Omen : KnowledgeSource.Storm, null, (int)learned));
            }
        }

        if (WatchesSky(building))
        {
            state.Watched += SimMath.Min(1f, WorkSpeedOf(building));
            if (weather.Phase == WeatherPhase.Storm && !state.IsHitDecided && weather.TicksLeft * 2 <= TicksOf(WeatherPhase.Storm))
            {
                state.IsHitDecided = true;
                HitDome(building, sky, weather.Number);
            }
        }
    }

    /// <summary>Halfway through a Storm it is decided whether an open dome is hit: who shuts it before that is safe, and has seen half of it.</summary>
    private void HitDome(BuildingState building, SkyRecord sky, int storm)
    {
        var chance = MatchRandom.ForStorm(Settings.MapSeed, (storm * 1009) + building.Id.Value);
        if (chance.NextDouble() * 1000d >= sky.HitPerMille)
        {
            return;
        }

        if (StrikesOf(StormNow) != null)
        {
            _tickEvents.Add(new LightningStruck(_tick, building.Side, building.Position, building.Id, false));
        }

        foreach (UnitState unit in UnitsInsideOf(building.Id))
        {
            Hurt(unit, HurtCause.Storm);
            unit.TakeDamage((int)((long)unit.MaxHp * sky.HitHarm * StormStrengthAt(building.Position) / 10_000L));
        }

        HarmByStorm(building, (int)((long)building.MaxHp * sky.HitHarm * StormStrengthAt(building.Position) / 10_000L));
        if (building.IsAlive)
        {
            building.Conditions.Break();
        }
    }
}

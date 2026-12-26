using System.Collections.Generic;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.People;
using NexusClash.Simulation.Units;

namespace NexusClash.Simulation.Matches;

/// <summary>
/// What a low mood does to Units that don't walk out: all of them work and walk slower (<see cref="MoodStepRecord.WorkSpeed"/>), and after a whole cycle at the lowest step a
/// share of them (<see cref="MoodStepRecord.SeizePercent"/>) stops where it is. They stand there like flat ones, also on a road, until their Side is off that step again: then all
/// go on by themselves, so no Side gets stuck with them. No more than that share ever stands at once, and the rain does them no harm.
/// </summary>
public sealed partial class Match
{
    /// <summary>How fast <paramref name="unit"/> works and walks for the mood of its Side, as a share of its own speed. Heroes are above such things.</summary>
    private float MoodSpeedOf(UnitState unit) => _moods != null && unit.Hero == null ? MoodStepOf(unit.Side)?.WorkSpeed ?? 1f : 1f;

    private void BeginSeizing(SideId side, SideMood mood, MoodRecord rules)
    {
        int percent = rules[MoodStep.Worst].SeizePercent;
        if (percent == 0)
        {
            return;
        }

        NeedRecord? care = CareOf(side);
        List<UnitState> able = _units.FindAll(unit => unit.Side == side && unit.IsAlive && !unit.IsFlat && unit is { Hero: null, Hurt: null, Refuge: null, Muster: null, Retraining: null, Forced.IsActive: false } && !IsBusyWithBattery(unit));
        if (able.Count == 0)
        {
            return;
        }

        mood.Walkouts++;
        uint Chance(UnitState unit) => unchecked(((uint)Settings.MapSeed ^ ((uint)mood.Walkouts * 2246822519u) ^ (uint)unit.Id.Value) * 2654435769u);
        int Rank(UnitState unit) => care != null && LacksCare(unit, care) ? 0 : 1;
        able.Sort((a, b) => Rank(a) != Rank(b) ? Rank(a).CompareTo(Rank(b)) : Chance(a) != Chance(b) ? Chance(a).CompareTo(Chance(b)) : a.Id.CompareTo(b.Id));
        int count = SimMath.Clamp(UnitCountOf(side) * percent / 100, 1, able.Count);
        foreach (UnitState unit in able.GetRange(0, count))
        {
            RememberJob(unit, comesBack: false);
            unit.HasSeized = true;
        }

        mood.HasSeized = true;
        mood.Step = MoodStep.Worst;
        _tickEvents.Add(new UnitsSeized(_tick, side, able[0].Position, count));
    }

    /// <summary>Everybody who seized goes on with what they did: their Side is off the lowest step.</summary>
    private void EndSeizing(SideId side, SideMood mood)
    {
        int count = 0;
        System.Numerics.Vector3 at = HqPlaceOf(side);
        foreach (UnitState unit in _units)
        {
            if (unit.Side == side && unit.HasSeized)
            {
                unit.HasSeized = false;
                if (unit.Battery is { IsFlat: false } battery)
                {
                    battery.StandUp();
                    battery.Leave();
                }

                count++;
            }
        }

        mood.HasSeized = false;
        mood.LowSamples = 0;
        if (count > 0)
        {
            _tickEvents.Add(new UnitsGoOn(_tick, side, at, count));
        }
    }
}

using System.Collections.Generic;
using System.Numerics;

namespace NexusClash.Simulation.Weather;

/// <summary>
/// Everything about one Storm that is left to chance, worked out from the Map seed and its number alone: the same on the Host, for a Guest and in
/// a Replay, whatever anybody did before. It is no state, so nobody has to keep it.
/// </summary>
internal sealed class StormPlan
{
    private readonly MatchRandom _random;
    private readonly Vector2 _mapSize;
    private readonly List<Vector3> _strikes = [];

    public StormPlan(int mapSeed, int number, Vector2 mapSize)
    {
        Number = number;
        _random = MatchRandom.ForStorm(mapSeed, number);
        _mapSize = mapSize;
        WindYaw = (float)(_random.NextDouble() * 2.0 * SimMath.Pi);
    }

    public int Number { get; }

    /// <summary>Where its wind blows to, as a yaw in radians: 0 along +Z.</summary>
    public float WindYaw { get; }

    /// <summary>Where strike number <paramref name="index"/>, from 0, comes down, before anything draws it to itself.</summary>
    public Vector3 StrikeAt(int index)
    {
        while (_strikes.Count <= index)
        {
            double x = _random.NextDouble() - 0.5;
            double z = _random.NextDouble() - 0.5;
            _strikes.Add(new Vector3((float)(x * _mapSize.X), 0f, (float)(z * _mapSize.Y)));
        }

        return _strikes[index];
    }
}

namespace NexusClash.Simulation.Definitions;

/// <summary>
/// The frozen water of a world: ponds that lie where a clump of its fill would be (<see cref="FillGroupRecord"/> has the same numbers). So each is a shortcut, and no way is longer for it. Whoever walks there
/// without a road goes slower, and nothing stands on it.
/// </summary>
/// <param name="SpeedPercent">How fast a Unit walks there, in percent. From 64 on, going straight over a round pond is never slower than going round it, so paths need not avoid any.</param>
/// <param name="PerMille">How much of the pieces of the fill make room for it, in thousandths, with those near the HQs.</param>
/// <param name="Least">How many pieces' ground a pond has at least.</param>
/// <param name="Most">How many it has at most.</param>
/// <param name="NearHq">How many the one pond near each HQ has, as many at every HQ; 0 for none.</param>
/// <param name="HqFrom">From how many metres of its HQ that pond begins.</param>
/// <param name="HqReach">Within how many metres of its HQ it begins. No other lies within that of any HQ.</param>
public sealed record FrozenWaterRecord(int SpeedPercent, int PerMille, int Least, int Most, int NearHq, float HqFrom, float HqReach);

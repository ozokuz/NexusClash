using System.Collections.Generic;
using System.Numerics;
using NexusClash.Simulation.Cover;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Movement;

namespace NexusClash.Simulation.Matches;

/// <summary>
/// The ceiling of a world under the ground (<see cref="CeilingRecord"/>). Where nothing holds it up, a Storm brings some of it down as Deposits that come (ADR 0052): chosen before the Omen, shown in it, and
/// called off for each place that somebody props up in time.
/// </summary>
public sealed partial class Match
{
    /// <summary>How many places are tried for each piece that is to come down.</summary>
    private const int FallPlacesTried = 30;

    private CeilingRecord? Ceiling => ComingRules?.Ceiling;

    /// <summary>True where the ceiling stays up, whatever comes; always true where there is none.</summary>
    internal bool IsCeilingHeld(Vector3 place) => Ceiling is not CeilingRecord ceiling || _cover == null || _cover.IsCovered(ceiling.Kind, place, TeamId.Neutral);

    /// <summary>Where the ceiling comes down in Storm number <paramref name="storm"/>, in that order.</summary>
    private List<(int Kind, Vector3 Place)> ChooseFalls(ComingDepositsRecord rules, CeilingRecord ceiling, int storm)
    {
        CoverMap cover = _cover!;
        List<int> loose = [];
        for (int cell = 0; cell < cover.CellsX * cover.CellsZ; cell++)
        {
            if (cover.ShareAt(ceiling.Kind, cell, TeamId.Neutral) < CoverMap.Full)
            {
                loose.Add(cell);
            }
        }

        var random = MatchRandom.ForComingDeposits(Settings.EventSeed, storm);
        int weights = 0;
        foreach (ComingKindRecord kind in rules.Kinds)
        {
            weights += kind.Weight;
        }

        List<(int Kind, Vector3 Place)> falls = [];
        List<(int Kind, SideId Side, Vector3 Place)> taken = [];
        int count = SimMath.Min(ceiling.MostFalls, loose.Count / SimMath.Max(1, ceiling.CellsPerFall));
        for (int tried = 0; tried < count * FallPlacesTried && falls.Count < count && weights > 0; tried++)
        {
            int kind = DrawKind(rules, weights, random);
            Vector3 place = SnapRing(FillOf(kind), cover.CenterOf(loose[random.Next(0, loose.Count)]));
            if (!IsCeilingHeld(place) && HasRoomForRing(rules, kind, place, taken))
            {
                falls.Add((kind, place));
                taken.Add((kind, SideId.Neutral, place));
            }
        }

        return falls;
    }

    /// <summary>What was propped up since it was chosen stays up.</summary>
    private void CallOffHeldFalls()
    {
        if (Ceiling != null && _coming.Count > 0)
        {
            _coming.RemoveAll(coming => coming.Storm > 0 && IsCeilingHeld(coming.Place));
        }
    }
}

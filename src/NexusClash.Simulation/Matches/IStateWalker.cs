using System.Numerics;

namespace NexusClash.Simulation.Matches;

/// <summary>
/// One walk over a match's serializable state (ADR 0009). The same walk writes a keyframe, reads one
/// back and folds the state hash, so the keyframe and the hash can never cover different state.
/// Writers and the hasher read each value; a reader overwrites it.
/// </summary>
internal interface IStateWalker
{
    /// <summary>True when the walk restores state, so values are overwritten and lists rebuilt.</summary>
    bool IsReading { get; }

    void Walk(ref int value);

    void Walk(ref long value);

    void Walk(ref ulong value);

    void Walk(ref float value);

    void Walk(ref bool value);

    void Walk(ref Vector3 value);
}

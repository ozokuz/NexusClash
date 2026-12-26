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

    void Walk(ref string value);
}

/// <summary>Walks for values made of the primitives an <see cref="IStateWalker"/> knows.</summary>
internal static class StateWalkerExtensions
{
    public static void Walk(this IStateWalker walker, ref NexusClash.Simulation.Definitions.DefinitionId value)
    {
        string text = walker.IsReading ? string.Empty : value.Value;
        walker.Walk(ref text);
        if (walker.IsReading)
        {
            value = new NexusClash.Simulation.Definitions.DefinitionId(text);
        }
    }

    /// <summary>Walks an optional id: an empty string stands for none.</summary>
    public static void Walk(this IStateWalker walker, ref NexusClash.Simulation.Definitions.DefinitionId? value)
    {
        string text = walker.IsReading ? string.Empty : value?.Value ?? string.Empty;
        walker.Walk(ref text);
        if (walker.IsReading)
        {
            value = text.Length == 0 ? null : new NexusClash.Simulation.Definitions.DefinitionId(text);
        }
    }

    /// <summary>Walks an optional place: whether there is one, and then where.</summary>
    public static void Walk(this IStateWalker walker, ref Vector3? value)
    {
        bool isSet = value != null;
        Vector3 place = value ?? Vector3.Zero;
        walker.Walk(ref isSet);
        if (isSet)
        {
            walker.Walk(ref place);
        }

        value = isSet ? place : null;
    }
}

using Godot;
using NexusClash.Simulation.Definitions;

namespace NexusClash.World.Environments;

/// <summary>Editor-authored: what a piece of a <see cref="FillDefinition"/> gives to those who clear it instead of gathering from it. Its own Good is lost then.</summary>
[GlobalClass]
public sealed partial class RoughYieldDefinition : Resource
{
    /// <summary>The id of what lies there afterwards.</summary>
    [Export] public string Good { get; set; } = string.Empty;

    /// <summary>How much of it, in thousandths of what the piece still held.</summary>
    [Export] public int PerMille { get; set; }

    /// <summary>How long one Worker takes for a whole piece, in seconds.</summary>
    [Export] public float Seconds { get; set; }

    public RoughYieldRecord ToRecord() => new(new DefinitionId(Good), PerMille, Seconds);
}

using Godot;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Match;

/// <summary>Editor-authored pace of the fights in a Match mode: what the numbers of all Units are multiplied by. <see cref="PaceRecord"/> has the rules in full.</summary>
[GlobalClass]
public sealed partial class PaceDefinition : Resource
{
    [Export] public float Speed { get; set; } = 1f;
    [Export] public float Hp { get; set; } = 1f;
    [Export] public float Damage { get; set; } = 1f;
    [Export] public float Healing { get; set; } = 1f;

    public PaceRecord ToRecord() => new() { Speed = Speed, Hp = Hp, Damage = Damage, Healing = Healing };
}

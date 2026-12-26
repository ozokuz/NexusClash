using System.Reflection;
using Godot;
using NexusClash.Data;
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

    /// <summary>
    /// What the number <paramref name="name"/> of <paramref name="source"/>, a Unit or an ability, comes to at this pace, for the texts that name it: as
    /// <see cref="PaceRecord"/> works it into the match. One that isn't marked <see cref="PacedAttribute"/> stays as it is.
    /// </summary>
    public double AsPlayed(GodotObject source, string name, double number) => source.GetType().GetProperty(name)?.GetCustomAttribute<PacedAttribute>()?.By switch
    {
        PacedBy.Speed => number * Speed,
        PacedBy.Hp => ToRecord().HpOf((int)number),
        PacedBy.Damage => ToRecord().DamageOf((int)number),
        PacedBy.DamageRate => number * Damage,
        PacedBy.Healing => ToRecord().HealingOf((int)number),
        _ => number,
    };
}

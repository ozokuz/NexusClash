using System;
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

    /// <summary>What the number <paramref name="name"/> of a Unit or an ability comes to at this pace, for the texts that name it: as <see cref="PaceRecord"/> works it into the match.</summary>
    public double AsPlayed(string name, double number) => name switch
    {
        "DamagePerMetre" => number * Damage,
        "BonusPerHit" or "MaxBonus" => ToRecord().DamageOf((int)number),
        _ when name.EndsWith("Damage", StringComparison.Ordinal) || name.StartsWith("Damage", StringComparison.Ordinal) => ToRecord().DamageOf((int)number),
        "MaxHp" or "HpPerLevel" => ToRecord().HpOf((int)number),
        nameof(Speed) => number * Speed,
        _ => number,
    };
}

using Godot;
using NexusClash.Data;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Heroes.Effects;

/// <summary>Cast in a direction: a line hits every enemy on it, harder with a Good from the Side's Goods.</summary>
[GlobalClass]
public sealed partial class PiercingLineDefinition : AbilityEffectDefinition
{
    [Export] public float Width { get; set; }
    [Export, Paced(PacedBy.Damage)] public int Damage { get; set; }
    [Export] public float Length { get; set; }
    /// <summary>The id of the Good it takes.</summary>
    [Export] public string Good { get; set; } = string.Empty;
    [Export] public int MaxGoods { get; set; }
    [Export, Paced(PacedBy.DamageRate)] public float DamagePerGood { get; set; }
    [Export] public float LengthPerGood { get; set; }

    /// <summary>How long the line is for a Side that has <paramref name="goods"/> of the Good it takes, in metres.</summary>
    public float LengthWith(int goods) => Length + (LengthPerGood * Mathf.Min(MaxGoods, goods));

    public override AbilityEffect ToRecord() => new PiercingLine(Width, Damage, Length, new DefinitionId(Good), MaxGoods, DamagePerGood, LengthPerGood);
}

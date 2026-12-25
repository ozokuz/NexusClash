using System.Linq;
using Godot;
using NexusClash.Data;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Entities.Units;

/// <summary>Editor-authored aura of a Unit: which Units of its Team near it it strengthens, and how. <see cref="AuraRecord"/> has the rule in full.</summary>
[GlobalClass]
public sealed partial class AuraDefinition : Resource
{
    /// <summary>How far it reaches, in metres.</summary>
    [Export] public float Radius { get; set; }

    /// <summary>The ids of the Units it strengthens.</summary>
    [Export] public string[] Units { get; set; } = [];

    /// <summary>What their damage is multiplied by; 1 for no change.</summary>
    [Export] public float DamageFactor { get; set; } = 1f;

    /// <summary>What their movement speed is multiplied by; 1 for no change.</summary>
    [Export] public float SpeedFactor { get; set; } = 1f;

    /// <summary>What their attack speed is multiplied by; 1 for no change.</summary>
    [Export] public float AttackSpeedFactor { get; set; } = 1f;

    /// <summary>How far behind the foremost of them it stays on an Attack-move without a weapon, in metres.</summary>
    [Export] public float StandBehind { get; set; }

    /// <summary>How much further ahead the foremost of them must be before it walks on after a wait, in metres.</summary>
    [Export] public float EscortSlack { get; set; }

    /// <summary>How far round it it looks for one of them to follow on an Attack-move, in radii.</summary>
    [Export] public float EscortReach { get; set; }

    public AuraRecord ToRecord() => new()
    {
        Radius = Radius,
        Units = AuthoredIds.ToIds(Units),
        Effects =
        [
            .. new[]
            {
                new AuraEffect(UnitConditionKind.DamageDealt, DamageFactor),
                new AuraEffect(UnitConditionKind.MoveSpeed, SpeedFactor),
                new AuraEffect(UnitConditionKind.AttackSpeed, AttackSpeedFactor),
            }.Where(effect => effect.Strength != 1f),
        ],
        StandBehind = StandBehind,
        EscortSlack = EscortSlack,
        EscortReach = EscortReach,
    };
}

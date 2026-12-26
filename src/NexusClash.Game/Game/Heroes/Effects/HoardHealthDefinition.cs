using Godot;
using NexusClash.Data;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Heroes.Effects;

/// <summary>Passive: the Hero has more HP, and is drawn larger, for each level of its Side's Hoard.</summary>
[GlobalClass]
public sealed partial class HoardHealthDefinition : AbilityEffectDefinition
{
    [Export, Paced(PacedBy.Hp)] public int HpPerLevel { get; set; }

    /// <summary>How large it is drawn without a level, as a share of its model.</summary>
    [Export] public float DrawnAtFirst { get; set; } = 1f;

    /// <summary>How much larger it is drawn for each level, as a share of its model. It never gets larger than that, which is as wide as a Hero may be.</summary>
    [Export] public float DrawnLargerPerLevel { get; set; }

    /// <summary>How large a Hero with <paramref name="extraHp"/> more than its own maximum HP is drawn, as a share of its model.</summary>
    public float DrawnSize(int extraHp) => HpPerLevel <= 0 ? 1f : Mathf.Min(1f, DrawnAtFirst + (DrawnLargerPerLevel * extraHp / HpPerLevel));

    public override AbilityEffect ToRecord() => new HoardHealth(HpPerLevel);
}

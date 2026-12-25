using Godot;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Heroes.Effects;

/// <summary>Passive: the Side earns a Good for each enemy the Hero defeats itself.</summary>
[GlobalClass]
public sealed partial class DefeatRewardDefinition : AbilityEffectDefinition
{
    /// <summary>The id of the Good.</summary>
    [Export] public string Good { get; set; } = string.Empty;
    [Export] public int ForCombatUnit { get; set; }

    /// <summary>For any Unit that is neither a Combat unit nor a Hero.</summary>
    [Export] public int ForOtherUnit { get; set; }
    [Export] public int ForHero { get; set; }

    public override AbilityEffect ToRecord() => new DefeatReward(new DefinitionId(Good), ForCombatUnit, ForOtherUnit, ForHero);
}

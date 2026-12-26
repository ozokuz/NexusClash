using Godot;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Cards.Effects;

/// <summary>The Side may name one workshop of each type the Master's, which works slowly and makes more of the same Goods.</summary>
[GlobalClass]
public sealed partial class MasterWorksDefinition : CardEffectDefinition
{
    /// <summary>How fast it works, in percent.</summary>
    [Export] public int SpeedPercent { get; set; }

    /// <summary>How many pieces a master makes of what others make one of.</summary>
    [Export] public int Times { get; set; }

    /// <summary>How long somebody works there until they are the master.</summary>
    [Export] public int LearnSeconds { get; set; }

    /// <summary>For how long others can work there without the master before the skill is gone.</summary>
    [Export] public int AwaySeconds { get; set; }

    public override CardEffect ToRecord() => new MasterWorks(SpeedPercent * 10, Times, LearnSeconds, AwaySeconds);
}

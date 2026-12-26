using Godot;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Match;

/// <summary>Editor-authored rules of a Match mode where Units get hurt. <see cref="HurtRecord"/> has the rules in full.</summary>
[GlobalClass]
public sealed partial class HurtDefinition : Resource
{
    /// <summary>What hurts people in this mode, each a <see cref="HurtCause"/>: 1 a Storm, 2 a fight, 3 an event.</summary>
    [Export] public int[] Causes { get; set; } = [];

    /// <summary>What being hurt multiplies the speed of somebody's walk by.</summary>
    [Export] public float WalkSpeed { get; set; } = 1f;

    /// <summary>How long a rest in a bed at home takes, in seconds.</summary>
    [Export] public int RestSeconds { get; set; }

    /// <summary>What resting in the open multiplies the speed of that by.</summary>
    [Export] public float OpenSpeed { get; set; } = 1f;

    /// <summary>In a fight, a Unit is hurt once it has no more than this share of its HP, in percent.</summary>
    [Export(PropertyHint.Range, "0,100,1")] public int FightPercent { get; set; }

    /// <summary>For how long nobody may have hit a fighter before it leaves for a bed, in seconds.</summary>
    [Export] public float QuietSeconds { get; set; }

    /// <summary>How often one without a bed looks for one, in seconds.</summary>
    [Export] public float LookSeconds { get; set; }

    /// <summary>How many beds it then tries to find a way to, the best first.</summary>
    [Export] public int BedsTried { get; set; } = 1;

    public HurtRecord ToRecord() => new()
    {
        Causes = [.. System.Array.ConvertAll(Causes, cause => (HurtCause)cause)],
        WalkSpeed = WalkSpeed,
        RestSeconds = RestSeconds,
        OpenSpeed = OpenSpeed,
        FightPercent = FightPercent,
        QuietSeconds = QuietSeconds,
        LookSeconds = LookSeconds,
        BedsTried = BedsTried,
    };
}

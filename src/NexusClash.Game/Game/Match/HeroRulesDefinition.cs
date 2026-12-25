using Godot;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Match;

/// <summary>What Heroes are in a Match mode with an economy. <see cref="HeroRulesRecord"/> has the rules in full.</summary>
[GlobalClass]
public sealed partial class HeroRulesDefinition : Resource
{
    /// <summary>What a Hero building costs, in Credits.</summary>
    [Export] public int HomeCredits { get; set; }

    /// <summary>From when on it may be built, in seconds from the start of the match.</summary>
    [Export] public int FromSeconds { get; set; }

    /// <summary>The cooldown of every support ability that is cast, in seconds.</summary>
    [Export] public int SupportCooldownSeconds { get; set; }

    /// <summary>As how many Workers a Hero counts in a race and at a Trader.</summary>
    [Export(PropertyHint.Range, "1,10,1")] public int RaceWeight { get; set; }

    /// <summary>True when everyone sees where every Hero is.</summary>
    [Export] public bool AreSeenByAll { get; set; }

    public HeroRulesRecord ToRecord() => new()
    {
        HomeCredits = HomeCredits,
        FromSeconds = FromSeconds,
        SupportCooldownSeconds = SupportCooldownSeconds,
        RaceWeight = RaceWeight,
        AreSeenByAll = AreSeenByAll,
    };
}

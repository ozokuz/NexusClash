using System;
using System.Collections.Generic;
using Godot;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Factions.Rules;

/// <summary>Editor-authored rule of a Faction that swears public Oaths. <see cref="OathsRecord"/> has the rule in full.</summary>
[GlobalClass]
public sealed partial class OathsDefinition : RuleDefinition
{
    /// <summary>The id of the building a Side needs finished to be offered and to swear Oaths.</summary>
    [Export] public string SwornAt { get; set; } = string.Empty;

    /// <summary>The id of the Good a kept Oath pays.</summary>
    [Export] public string Good { get; set; } = string.Empty;

    /// <summary>Every Oath that can be offered.</summary>
    [Export] public OathDefinition[] Oaths { get; set; } = [];

    /// <summary>How many are offered at a time.</summary>
    [Export] public int Offers { get; set; } = 3;

    /// <summary>How long after an Oath ends new ones are offered.</summary>
    [Export] public float SecondsBetween { get; set; }

    /// <summary>What the damage of the Side's Units is multiplied by after a broken Oath.</summary>
    [Export] public float BrokenDamageFactor { get; set; } = 1f;

    /// <summary>For how long.</summary>
    [Export] public float BrokenSeconds { get; set; }

    public override DefinitionId Rule => OathsRecord.Rule;

    public override IReadOnlyList<RuleSubjectDefinition> Subjects => Oaths;

    public OathsRecord ToRecord() => new()
    {
        SwornAt = new DefinitionId(SwornAt),
        Good = new DefinitionId(Good),
        Oaths = [.. Array.ConvertAll(Oaths, oath => oath.ToRecord())],
        Offers = Offers,
        SecondsBetween = SecondsBetween,
        BrokenDamageFactor = BrokenDamageFactor,
        BrokenSeconds = BrokenSeconds,
    };
}

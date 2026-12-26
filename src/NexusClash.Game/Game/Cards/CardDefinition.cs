using System;
using Godot;
using NexusClash.Cards.Effects;
using NexusClash.Cards.Props;
using NexusClash.Data;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Cards;

/// <summary>Editor-authored card: what it is called, what stands at its target meanwhile, and what it does there. <see cref="CardRecord"/> has the rules in full.</summary>
[GlobalClass]
public sealed partial class CardDefinition : Resource
{
    /// <summary>The card's stable id in lowercase snake_case, unique among the cards of a Match mode.</summary>
    [Export] public string Id { get; set; } = string.Empty;
    [Export] public string DisplayName { get; set; } = string.Empty;

    /// <summary>What it does, in one sentence; its numbers go in as <see cref="DataText"/> says (<see cref="Describe"/>).</summary>
    [Export] public string Description { get; set; } = string.Empty;

    /// <summary>What the Info card of a building says while the card works on it, such as "On strike".</summary>
    [Export] public string StatusText { get; set; } = string.Empty;

    /// <summary>What it does, in one sentence to whoever has it on a building or a stake; empty when <see cref="Description"/> says it as well for them.</summary>
    [Export] public string VictimText { get; set; } = string.Empty;
    [Export] public Texture2D? Icon { get; set; }

    /// <summary>What stands by its target, a <see cref="CardProp"/>; null for nothing.</summary>
    [Export] public PackedScene? Prop { get; set; }
    [Export] public CardTargetKind Target { get; set; }
    [Export] public CardEffectDefinition[] Effects { get; set; } = [];

    /// <summary>How long after it was played it begins to work, in seconds.</summary>
    [Export] public int NoticeSeconds { get; set; }

    /// <summary>How long it works, in seconds; 0 for until something ends it.</summary>
    [Export] public int Seconds { get; set; }

    /// <summary>How long its aftermath lasts after that, in seconds.</summary>
    [Export] public int AfterSeconds { get; set; }

    /// <summary>The <see cref="Description"/> with its numbers.</summary>
    public string Describe() => DataText.Fill(Description, this);

    /// <summary>What it does for whoever has it on a building or a stake.</summary>
    public string DescribeToVictim() => VictimText.Length > 0 ? DataText.Fill(VictimText, this) : Describe();

    public CardRecord ToRecord() => new()
    {
        Id = new DefinitionId(Id),
        Target = Target,
        Effects = [.. Array.ConvertAll(Effects, effect => effect.ToRecord())],
        NoticeSeconds = NoticeSeconds,
        Seconds = Seconds,
        AfterSeconds = AfterSeconds,
    };
}

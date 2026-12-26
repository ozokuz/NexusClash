using System;
using Godot;
using NexusClash.Cards.Effects;
using NexusClash.Data;
using NexusClash.Simulation.Definitions;
using NexusClash.Systems.Goods;

namespace NexusClash.Research;

/// <summary>Editor-authored technology: how the tree shows it, what it takes to learn it and what it does. <see cref="TechnologyRecord"/> has the rules in full.</summary>
[GlobalClass]
public sealed partial class TechnologyDefinition : Resource
{
    /// <summary>The stable id in lowercase snake_case, unique among all technologies of a Match mode and its Factions.</summary>
    [Export] public string Id { get; set; } = string.Empty;

    [Export] public string DisplayName { get; set; } = string.Empty;

    /// <summary>What it does, in one or two sentences; its numbers go in as <see cref="DataText"/> says (<see cref="Describe"/>).</summary>
    [Export(PropertyHint.MultilineText)] public string Description { get; set; } = string.Empty;

    [Export] public Texture2D? Icon { get; set; }

    [Export] public ResearchBranch Branch { get; set; }

    /// <summary>The number of the Tier a Side needs for it, 0 for the first.</summary>
    [Export] public int Tier { get; set; }

    [Export] public int Knowledge { get; set; }

    /// <summary>What is used up when it is finished, by Good id.</summary>
    [Export] public Godot.Collections.Dictionary<string, int> Goods { get; set; } = new();

    /// <summary>The ids of those a Side needs to know first. The tree lists them before this one.</summary>
    [Export] public string[] Needs { get; set; } = [];

    /// <summary>The id of the other way at a fork, which names this one too; empty for none.</summary>
    [Export] public string ForkPartner { get; set; } = string.Empty;

    /// <summary>The deeds for its Breakthrough. The first that this world, Map and Faction allow counts, and the others are for where that one can't be done.</summary>
    [Export] public DeedDefinition[] Breakthrough { get; set; } = [];

    [Export] public CardEffectDefinition[] Effects { get; set; } = [];

    /// <summary>For a Faction's own technology, which of its places it fills.</summary>
    [Export] public FactionPlace Place { get; set; }

    /// <summary>For a Swap, the id of the shared technology it takes the place of.</summary>
    [Export] public string Swaps { get; set; } = string.Empty;

    /// <summary>The <see cref="Description"/> with its numbers.</summary>
    public string Describe() => DataText.Fill(Description, this);

    public TechnologyRecord ToRecord() => new()
    {
        Id = new DefinitionId(Id),
        Branch = Branch,
        Tier = Tier,
        Knowledge = Knowledge,
        Goods = AuthoredGoods.ToAmounts(Goods),
        Needs = AuthoredIds.ToIds(Needs),
        ForkPartner = AuthoredGoods.ToOptionalId(ForkPartner),
        Breakthrough = [.. Array.ConvertAll(Breakthrough, deed => deed.ToRecord())],
        Effects = [.. Array.ConvertAll(Effects, effect => effect.ToRecord())],
        Place = Place,
        Swaps = AuthoredGoods.ToOptionalId(Swaps),
    };
}

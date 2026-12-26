using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using NexusClash.Simulation.Definitions;
using NexusClash.World.Environments;

namespace NexusClash.Cards;

/// <summary>Editor-authored shock of a world: what the forecast says of it, how it looks on the Map, and the cards it plays. <see cref="ShockRecord"/> has the rules in full.</summary>
[GlobalClass]
public sealed partial class ShockDefinition : Resource
{
    /// <summary>The shock's stable id in lowercase snake_case, unique in its Environment.</summary>
    [Export] public string Id { get; set; } = string.Empty;
    [Export] public string DisplayName { get; set; } = string.Empty;

    /// <summary>What it does to whom, in one sentence that is true of a mild and a hard one.</summary>
    [Export] public string Description { get; set; } = string.Empty;
    [Export] public Texture2D? Icon { get; set; }

    /// <summary>What it does to the light and the air of the Map.</summary>
    [Export] public ShockLook? Look { get; set; }

    /// <summary>What it plays when it is mild.</summary>
    [Export] public ShockCardDefinition[] Mild { get; set; } = [];

    /// <summary>What it plays when it is hard.</summary>
    [Export] public ShockCardDefinition[] Hard { get; set; } = [];

    /// <summary>Every card of both strengths.</summary>
    public IEnumerable<CardDefinition> AllCards => Mild.Concat(Hard).Select(each => each.Card).OfType<CardDefinition>();

    /// <summary>What it does when it is as strong as that, a line for each card, with the numbers.</summary>
    public string DescribeStrength(bool isHard) => string.Join('\n', (isHard ? Hard : Mild).Select(each => each.Card?.Describe()));

    public ShockRecord ToRecord() => new()
    {
        Id = new DefinitionId(Id),
        Mild = [.. Array.ConvertAll(Mild, each => each.ToRecord())],
        Hard = [.. Array.ConvertAll(Hard, each => each.ToRecord())],
    };
}

using System;
using Godot;
using NexusClash.Data;
using NexusClash.Entities.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Systems.Goods;

namespace NexusClash.Peoples;

/// <summary>Editor-authored neutral people: what players read and see of it, and what it wants and gives. <see cref="NeutralPeopleRecord"/> has the rules in full.</summary>
[GlobalClass]
public sealed partial class NeutralPeopleDefinition : Resource
{
    /// <summary>Its stable id in lowercase snake_case.</summary>
    [Export] public string Id { get; set; } = string.Empty;
    [Export] public string DisplayName { get; set; } = string.Empty;

    /// <summary>Who they are, in a sentence or two.</summary>
    [Export] public string Description { get; set; } = string.Empty;
    [Export] public Texture2D? Icon { get; set; }

    /// <summary>Its flag, which takes the colour of the Side that flies it.</summary>
    [Export] public PackedScene? FlagScene { get; set; }

    /// <summary>Where the flag stands, from the middle of the settlement.</summary>
    [Export] public Vector3 FlagPlace { get; set; }

    /// <summary>The id of the building it lives in.</summary>
    [Export] public string Settlement { get; set; } = string.Empty;

    /// <summary>The id of the Unit that walks about there; empty for nobody.</summary>
    [Export] public string Folk { get; set; } = string.Empty;

    /// <summary>How many of them.</summary>
    [Export] public int FolkCount { get; set; }

    [Export] public PeopleWishDefinition[] Wishes { get; set; } = [];
    [Export] public PeopleGiftDefinition[] Gifts { get; set; } = [];

    /// <summary>True when a Side that did nothing for them in a cycle is liked less.</summary>
    [Export] public bool Forgets { get; set; }

    /// <summary>What falls out when the settlement is laid low.</summary>
    [Export] public Godot.Collections.Dictionary<string, int> Crates { get; set; } = [];

    /// <summary>Its dry river; null for none.</summary>
    [Export] public RiverDefinition? River { get; set; }

    /// <summary>The ids of the Environments it lives in; empty for all.</summary>
    [Export] public string[] Environments { get; set; } = [];

    /// <summary>What its settlement is, for texts that tell of it.</summary>
    public BuildingDefinition? Site => BuildingCatalog.Default.Find(new DefinitionId(Settlement));

    /// <summary><paramref name="text"/>, one of its texts or of its wishes and gifts, with its numbers.</summary>
    public string Fill(string text) => DataText.Fill(text, this);

    public NeutralPeopleRecord ToRecord() => new()
    {
        Id = new DefinitionId(Id),
        Settlement = new DefinitionId(Settlement),
        Folk = Folk.Length == 0 ? null : new DefinitionId(Folk),
        FolkCount = FolkCount,
        Wishes = [.. Array.ConvertAll(Wishes, wish => wish.ToRecord())],
        Gifts = [.. Array.ConvertAll(Gifts, gift => gift.ToRecord())],
        Forgets = Forgets,
        Crates = AuthoredGoods.ToAmounts(Crates),
        River = River?.ToRecord(),
        Environments = AuthoredIds.ToIds(Environments),
    };
}

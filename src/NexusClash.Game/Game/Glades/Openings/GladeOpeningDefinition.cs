using Godot;
using NexusClash.Data;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Glades;

namespace NexusClash.Glades.Openings;

/// <summary>Editor-authored way to open a Cover; one class for each <see cref="GladeOpening"/> of the simulation.</summary>
public abstract partial class GladeOpeningDefinition : Resource
{
    /// <summary>The stable id in lowercase snake_case, its own within the Cover.</summary>
    [Export] public string Id { get; set; } = string.Empty;
    [Export] public string DisplayName { get; set; } = string.Empty;

    /// <summary>What it does, with its numbers as <see cref="DataText"/> says.</summary>
    [Export] public string Description { get; set; } = string.Empty;
    [Export] public Texture2D? Icon { get; set; }

    /// <summary>The Good one Worker brings before anybody can begin; empty when hands are enough.</summary>
    [Export] public string PriceGood { get; set; } = string.Empty;
    [Export] public int PriceAmount { get; set; }

    /// <summary>True when what it opened stays open where a Storm closes the Cover again.</summary>
    [Export] public bool HoldsOpen { get; set; }

    protected DefinitionId OpeningId => new(Id);

    protected GoodAmount? Price => GladePriceDefinition.ToAmount(PriceGood, PriceAmount);

    /// <summary>The <see cref="Description"/> with its numbers.</summary>
    public string Describe() => DataText.Fill(Description, this);

    public abstract GladeOpening ToRecord();
}

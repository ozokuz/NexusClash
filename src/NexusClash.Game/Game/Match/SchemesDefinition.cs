using System;
using Godot;
using NexusClash.Cards;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Match;

/// <summary>Editor-authored Back Market of a Match mode and the Schemes it sells. <see cref="SchemesRecord"/> has the rules in full.</summary>
[GlobalClass]
public sealed partial class SchemesDefinition : Resource
{
    /// <summary>Every Scheme the stall may offer.</summary>
    [Export] public SchemeDefinition[] Catalogue { get; set; } = [];

    /// <summary>How many the stall shows at a time.</summary>
    [Export] public int Offers { get; set; }

    /// <summary>How many a Side can hold.</summary>
    [Export] public int MostHeld { get; set; }

    /// <summary>How long the place of one that was sold stays empty, in seconds.</summary>
    [Export] public int RefillSeconds { get; set; }

    /// <summary>What the Side with the highest Worth pays, in thousandths of the price.</summary>
    [Export] public int RichestPerMille { get; set; }

    /// <summary>What the Side with the lowest Worth pays, in thousandths of the price.</summary>
    [Export] public int PoorestPerMille { get; set; }

    /// <summary>How long a building that was hit can't be hit again, in seconds.</summary>
    [Export] public int BuildingRestSeconds { get; set; }

    /// <summary>How long a Side can't get the same Scheme again, in seconds.</summary>
    [Export] public int SameSchemeRestSeconds { get; set; }

    public SchemesRecord ToRecord() => new()
    {
        Catalogue = [.. Array.ConvertAll(Catalogue, scheme => scheme.ToRecord())],
        Offers = Offers,
        MostHeld = MostHeld,
        RefillSeconds = RefillSeconds,
        RichestPerMille = RichestPerMille,
        PoorestPerMille = PoorestPerMille,
        BuildingRestSeconds = BuildingRestSeconds,
        SameSchemeRestSeconds = SameSchemeRestSeconds,
    };
}

using System;
using System.Linq;
using Godot;
using NexusClash.Cards;
using NexusClash.Factions;
using NexusClash.Simulation.Definitions;
using NexusClash.World.MapGeneration;
using NexusClash.World.Places;
using NexusClash.World.Wildlife;

namespace NexusClash.World.Environments;

/// <summary>
/// Editor-authored Environment: how Match setup shows it, what its Maps hold and what it looks like. A new
/// one is a Resource of this kind listed in environment_catalog.tres (docs/environments.md).
/// </summary>
[GlobalClass]
public sealed partial class EnvironmentDefinition : Resource
{
    /// <summary>The stable id Match settings, presets and Replays name it by.</summary>
    [Export] public string Id { get; set; } = string.Empty;

    [Export] public string DisplayName { get; set; } = string.Empty;

    /// <summary>What playing there is like, in one sentence.</summary>
    [Export(PropertyHint.MultilineText)] public string Description { get; set; } = string.Empty;

    /// <summary>What is different there, in one sentence, and who or what it is good and hard for: a card in Match setup shows them. A Match mode among the <see cref="Modes"/> can have its own.</summary>
    [Export(PropertyHint.MultilineText)] public string Rule { get; set; } = string.Empty;
    [Export(PropertyHint.MultilineText)] public string GoodFor { get; set; } = string.Empty;
    [Export(PropertyHint.MultilineText)] public string HardFor { get; set; } = string.Empty;

    /// <summary>A 16:9 picture of it; null shows a placeholder.</summary>
    [Export] public Texture2D? Picture { get; set; }

    /// <summary>Its page in the Field Guide, with numbers of this Resource; null for none. Its picture is the <see cref="Picture"/> when it has none of its own.</summary>
    [Export] public FieldGuidePageDefinition? GuidePage { get; set; }

    /// <summary>
    /// The Raw resources its Maps have Clusters of, in the order Match setup lists them. Reordering
    /// them changes the Map a Map seed generates. A Match mode among the <see cref="Modes"/> has its own instead.
    /// </summary>
    [Export] public RawResourceDefinition[] RawResources { get; set; } = [];

    /// <summary>What covers its Maps between the Clusters, such as a forest; empty for open country. A Match mode among the <see cref="Modes"/> has its own instead.</summary>
    [Export] public FillDefinition[] Fills { get; set; } = [];

    /// <summary>How far apart the centres of two Clusters stay on its Maps, in metres; 0 for the Map generator's own distance. Closer Clusters leave room for more of them.</summary>
    [Export] public float ClusterSpacing { get; set; }

    /// <summary>What is different in some Match modes, such as the Raw resources their longer chains need.</summary>
    [Export] public EnvironmentModeDefinition[] Modes { get; set; } = [];

    /// <summary>The most Elevation levels Match setup offers for its Maps; 0 allows only Flat ones.</summary>
    [Export(PropertyHint.Range, "0,3")] public int MaxElevationLevels { get; set; }

    /// <summary>What can happen to its Market, in a Match mode with shocks.</summary>
    [Export] public ShockDefinition[] Shocks { get; set; } = [];

    /// <summary>What its Storms do in a Match mode with a Weather cycle; null when it has none.</summary>
    [Export] public StormDefinition? Storm { get; set; }

    /// <summary>The kinds of cover that count there, such as the lee of its Storms; empty when none does.</summary>
    [Export] public CoverKindDefinition[] Covers { get; set; } = [];

    /// <summary>Where a Field Laboratory finds samples there, in a Match mode with research.</summary>
    [Export] public StrangePlaceDefinition[] StrangePlaces { get; set; } = [];

    /// <summary>The animals of its Maps; empty for none. A Match mode among the <see cref="Modes"/> has its own instead.</summary>
    [Export] public WildlifeDefinition[] Wildlife { get; set; } = [];

    /// <summary>The places worth moving for on its Maps; empty for none. A Match mode among the <see cref="Modes"/> has its own instead.</summary>
    [Export] public SpecialPlaceDefinition[] Places { get; set; } = [];

    /// <summary>The frozen water on its Maps; null for none.</summary>
    [Export] public FrozenWaterDefinition? Water { get; set; }

    [Export] public EnvironmentLook? Look { get; set; }

    /// <summary>The ids of the Factions that have a hard time in it, as its words say: a Host can have a world drawn that is hard for nobody who plays.</summary>
    [Export] public string[] HardForFactions { get; set; } = [];

    /// <summary>The kind of cover that helps against Storm number <paramref name="number"/> here; null when only being inside does.</summary>
    public CoverKindDefinition? CoverIn(int number) => Storm?.HazardsOf(number).Select(hazard => System.Array.Find(Covers, kind => kind.Id == hazard.CoveredBy)).FirstOrDefault(kind => kind != null);

    /// <summary>The Raw resources its Maps have in <paramref name="mode"/>.</summary>
    public RawResourceDefinition[] RawResourcesIn(DefinitionId mode) => FindMode(mode)?.RawResources ?? RawResources;

    /// <summary>What covers its Maps in <paramref name="mode"/>.</summary>
    public FillDefinition[] FillsIn(DefinitionId mode) => FindMode(mode)?.Fills ?? Fills;

    /// <summary>The places worth moving for on its Maps in <paramref name="mode"/>.</summary>
    public SpecialPlaceDefinition[] PlacesIn(DefinitionId mode) => FindMode(mode)?.Places ?? Places;

    /// <summary>Its own Weather cycle in <paramref name="mode"/>; null for the mode's.</summary>
    public Match.WeatherDefinition? WeatherIn(DefinitionId mode) => FindMode(mode)?.Weather;

    /// <summary>What playing there is like in <paramref name="mode"/>.</summary>
    public string DescriptionIn(DefinitionId mode) => FindMode(mode) is { Description.Length: > 0 } own ? own.Description : Description;

    /// <summary>What is different there in <paramref name="mode"/>.</summary>
    public string RuleIn(DefinitionId mode) => FindMode(mode) is { Rule.Length: > 0 } own ? own.Rule : Rule;

    /// <summary>Who or what it is good for in <paramref name="mode"/>.</summary>
    public string GoodForIn(DefinitionId mode) => FindMode(mode) is { GoodFor.Length: > 0 } own ? own.GoodFor : GoodFor;

    /// <summary>Who or what it is hard for in <paramref name="mode"/>.</summary>
    public string HardForIn(DefinitionId mode) => FindMode(mode) is { HardFor.Length: > 0 } own ? own.HardFor : HardFor;

    /// <summary>The ground that opens and closes in Match mode <paramref name="mode"/>; null where none does.</summary>
    public TimedGroundDefinition? TimedGroundIn(DefinitionId mode) => FindMode(mode)?.TimedGround;

    /// <summary>The air of this world in Match mode <paramref name="mode"/>; null when there is some everywhere.</summary>
    public AirDefinition? AirIn(DefinitionId mode) => FindMode(mode)?.Air;

    private EnvironmentModeDefinition? FindMode(DefinitionId mode) => Array.Find(Modes, own => own.Mode == mode.Value);

    public EnvironmentRecord ToRecord() => new()
    {
        Id = new DefinitionId(Id),
        RawResources = [.. RawResources.Select(raw => raw.ToRecord())],
        Fills = FillDefinition.ToRecords(Fills),
        MaxElevationLevels = MaxElevationLevels,
        ClusterSpacing = ClusterSpacing,
        Water = Water?.ToRecord(),
        Storm = Storm?.ToRecord(),
        Covers = [.. Covers.Select(kind => kind.ToRecord())],
        StrangePlaces = [.. StrangePlaces.Select(place => place.ToRecord())],
        Wildlife = [.. Wildlife.Select(animal => animal.ToRecord())],
        Places = [.. Places.Select(place => place.ToRecord())],
        Modes = [.. Modes.Select(own => own.ToRecord())],
        Shocks = [.. Shocks.Select(shock => shock.ToRecord())],
    };
}

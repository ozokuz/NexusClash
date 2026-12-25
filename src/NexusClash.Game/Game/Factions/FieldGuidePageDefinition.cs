using Godot;

namespace NexusClash.Factions;

/// <summary>
/// A Faction's page in the Field Guide: its Rule, Goods, fighters, weakness and Heroes for someone who has never
/// played it. The Field Guide shows one for each Faction that has it, in the order of the catalog.
/// </summary>
[GlobalClass]
public sealed partial class FieldGuidePageDefinition : Resource
{
    [Export] public string Title { get; set; } = string.Empty;

    /// <summary>The text, in short paragraphs with an empty line between them. Numbers of the Faction go in as <see cref="NexusClash.Data.DataText"/> says. The page has to fit a 720 px high screen.</summary>
    [Export(PropertyHint.MultilineText)] public string Body { get; set; } = string.Empty;

    /// <summary>A 16:9 picture of the Faction, which tools/capture_screenshots.gd takes.</summary>
    [Export] public Texture2D? Picture { get; set; }
}

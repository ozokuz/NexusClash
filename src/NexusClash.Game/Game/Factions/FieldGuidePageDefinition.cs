using Godot;

namespace NexusClash.Factions;

/// <summary>
/// A page in the Field Guide about a Faction or a world, for someone who has never played it: the Rule, Goods, fighters, weakness and Heroes of a Faction, or what is different in a world.
/// The Field Guide shows one for each that has it, in the order of its catalog.
/// </summary>
[GlobalClass]
public sealed partial class FieldGuidePageDefinition : Resource
{
    [Export] public string Title { get; set; } = string.Empty;

    /// <summary>The text, in short paragraphs with an empty line between them. Numbers of the Faction or world go in as <see cref="NexusClash.Data.DataText"/> says. The page has to fit a 720 px high screen.</summary>
    [Export(PropertyHint.MultilineText)] public string Body { get; set; } = string.Empty;

    /// <summary>A 16:9 picture, which tools/capture_screenshots.gd takes.</summary>
    [Export] public Texture2D? Picture { get; set; }
}

using Godot;
using NexusClash.Data;

namespace NexusClash.Match;

/// <summary>How the build bar shows something one does with roads.</summary>
[GlobalClass]
public abstract partial class RoadToolDefinition : Resource
{
    [Export] public string DisplayName { get; set; } = string.Empty;

    /// <summary>What it is good for and its catch. A name in braces, such as "{FootSpeed:%}", stands for a number of this Resource (<see cref="DataText"/>).</summary>
    [Export(PropertyHint.MultilineText)] public string Description { get; set; } = string.Empty;

    /// <summary>The picture on its card.</summary>
    [Export] public Texture2D? Picture { get; set; }

    /// <summary>The <see cref="Description"/> with its numbers.</summary>
    public string Describe() => DataText.Fill(Description, this);
}

using Godot;

namespace NexusClash.World.Environments;

/// <summary>
/// Things that lie or grow together in one place on the Map, such as a thicket or a field of scree, with open ground between it and the next (<see cref="LandLook.Groups"/>).
/// </summary>
[GlobalClass]
public sealed partial class LandGroupDefinition : Resource
{
    /// <summary>Where its groups lie follows from this name and the Map seed.</summary>
    [Export] public string Name { get; set; } = string.Empty;

    /// <summary>How many there are on 1000 square metres, where there is room for them.</summary>
    [Export] public float PerThousand { get; set; } = 1f;

    /// <summary>Goods with one of these groups round each of their Clusters, besides those of <see cref="PerThousand"/>. <see cref="Radius"/> is then how far it goes on past the Deposits.</summary>
    [Export] public string[] AroundGoods { get; set; } = [];

    /// <summary>How far it reaches from its middle at least and at most, in metres.</summary>
    [Export] public Vector2 Radius { get; set; } = new(2.5f, 5f);

    /// <summary>How much longer than wide it is at most: 1 for always round.</summary>
    [Export] public float Stretch { get; set; } = 1.6f;

    /// <summary>How much open ground is left at least between it and every group listed before it, in metres.</summary>
    [Export] public float Apart { get; set; } = 3f;

    /// <summary>How much it keeps close to Deposits, Obstacles, Cliffs and the edge: 0 for not at all, 1 for nowhere else.</summary>
    [Export(PropertyHint.Range, "0,1")] public float Sheltered { get; set; }

    /// <summary>The colours of the ground under it, from dark to light; none to leave the ground as it is.</summary>
    [Export] public Color[] Ground { get; set; } = [];

    /// <summary>What it is made of. <see cref="LandPieceDefinition.PerHundred"/> counts on the ground of the group alone.</summary>
    [Export] public LandPieceDefinition[] Pieces { get; set; } = [];
}

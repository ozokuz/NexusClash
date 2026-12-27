using Godot;

namespace NexusClash.World.Environments;

/// <summary>One kind of thing that lies or grows on the land of an Environment (<see cref="LandLook"/>), and where.</summary>
[GlobalClass]
public sealed partial class LandPieceDefinition : Resource
{
    /// <summary>The child of <see cref="LandLook.Pieces"/> it is drawn as. Where it stands follows from this name and the Map seed, so that adding a kind moves no other.</summary>
    [Export] public string Piece { get; set; } = string.Empty;

    /// <summary>What the colours of the model are multiplied by, so that one model serves in more than one light or world.</summary>
    [Export] public Color Tint { get; set; } = Colors.White;

    /// <summary>How many there are on 100 square metres where it grows best.</summary>
    [Export] public float PerHundred { get; set; } = 1f;

    [Export] public Vector2 Scale { get; set; } = new(0.8f, 1.2f);

    /// <summary>How far from its middle it reaches at scale 1, in metres. That much stays clear of what stands on the Map.</summary>
    [Export] public float Reach { get; set; } = 0.4f;

    /// <summary>How much it keeps to patches: 0 for everywhere alike, 1 for thick ones with nothing between them.</summary>
    [Export(PropertyHint.Range, "0,1")] public float Clump { get; set; } = 0.5f;

    /// <summary>How wide those patches are, in metres. Kinds with the same width share them.</summary>
    [Export] public float ClumpSize { get; set; } = 9f;

    /// <summary>How much it keeps close to Deposits, Obstacles, Cliffs and the edge: 0 for not at all, 1 for nowhere else.</summary>
    [Export(PropertyHint.Range, "0,1")] public float Sheltered { get; set; }

    /// <summary>True for what also lies on the worn earth round an HQ, where people come and go.</summary>
    [Export] public bool OnWornEarth { get; set; }

    /// <summary>From where to where in its group it lies: 0 for the middle and 1 for the rim. Only for the pieces of a <see cref="LandGroupDefinition"/>.</summary>
    [Export] public Vector2 Within { get; set; } = new(0f, 1f);

    /// <summary>From how far beyond the edge to how far it stands, in metres. Only for scenery.</summary>
    [Export] public Vector2 Beyond { get; set; } = new(0f, 60f);

    /// <summary>How far it is lit like the ground it stands on, not by its own faces: for blades of grass, whose sides would flicker.</summary>
    [Export(PropertyHint.Range, "0,1")] public float LitAsGround { get; set; }

    [Export] public bool CastsShadow { get; set; }

    /// <summary>How strongly what glows in it does, for how much its material would. Its tips glow most.</summary>
    [Export] public float Glow { get; set; } = 1f;

    /// <summary>The colour, energy and reach in metres of the light that scenery casts on the rocks round it. Those that stand together share one. No energy means none.</summary>
    [Export] public Color LightColor { get; set; } = Colors.White;
    [Export] public float LightEnergy { get; set; }
    [Export] public float LightReach { get; set; } = 8f;
}

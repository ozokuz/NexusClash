using Godot;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Entities.Buildings;

/// <summary>Editor-authored form of what makes a building work in a way of its own; <see cref="KnowHowRecord"/> has the rules in full.</summary>
[GlobalClass]
public sealed partial class KnowHowDefinition : Resource
{
    /// <summary>For a pit, the id of the Good that holds its roof up; empty for any other building.</summary>
    [Export] public string PitProps { get; set; } = string.Empty;

    /// <summary>How long a pit stands without any.</summary>
    [Export] public int FallsInAfterSeconds { get; set; }

    /// <summary>What a catcher keeps of a Storm; null for any other building.</summary>
    [Export] public CatcherDefinition? Catcher { get; set; }

    /// <summary>How its crew hears what lies under the ground; null for any other building.</summary>
    [Export] public SounderDefinition? Sounder { get; set; }

    /// <summary>What a machine does to the next Storm; null for any other building.</summary>
    [Export] public WeatherEngineDefinition? Engine { get; set; }

    /// <summary>For a roof of glass on posts, how many of its HP it needs for whole glass, in percent; 0 for any other building.</summary>
    [Export] public int GlassWholeFromPercent { get; set; }

    /// <summary>For a field of what grows in a Storm, the id of the Good it bears, how much of that after a whole Storm, and how long it lies there before it rots; empty for any other building.</summary>
    [Export] public string CropGood { get; set; } = string.Empty;
    [Export] public int CropYield { get; set; }
    [Export] public int CropKeepsSeconds { get; set; }

    /// <summary>For a stone that marks a border, how far apart two can stand with a line between them, in metres, and for how long after a warning the same rival causes no other; 0 for any other building.</summary>
    [Export] public float BorderReach { get; set; }
    [Export] public int BorderQuietSeconds { get; set; }

    /// <summary>How many fighters can have a post there; 0 for any other building.</summary>
    [Export] public int PostPlaces { get; set; }

    /// <summary>On for what gives back all it cost when it is taken apart.</summary>
    [Export] public bool PacksUp { get; set; }

    /// <summary>On for a table where all Sides are called to a vote.</summary>
    [Export] public bool HoldsAssembly { get; set; }

    /// <summary>For a charge that blows up rocks; null for any other building.</summary>
    [Export] public RockChargeDefinition? RockCharge { get; set; }

    /// <summary>For a furnace that may never go cold, how long it stays warm without fuel; 0 for any other building.</summary>
    [Export] public int CracksAfterSeconds { get; set; }

    /// <summary>For an end of a hoist, a balloon or a pipe; null for any other building.</summary>
    [Export] public LinkDefinition? Link { get; set; }

    public KnowHowRecord ToRecord() => new()
    {
        RockCharge = RockCharge?.ToRecord(),
        Link = Link?.ToRecord(),
        Furnace = CracksAfterSeconds > 0 ? new FurnaceRecord(CracksAfterSeconds) : null,
        Pit = PitProps.Length > 0 ? new PitRecord(new DefinitionId(PitProps), FallsInAfterSeconds) : null,
        Catcher = Catcher?.ToRecord(),
        Sounder = Sounder?.ToRecord(),
        Border = BorderReach > 0f ? new BorderRecord(BorderReach, BorderQuietSeconds) : null,
        Engine = Engine?.ToRecord(),
        Roof = GlassWholeFromPercent > 0 ? new RoofRecord(GlassWholeFromPercent) : null,
        Crop = CropGood.Length > 0 ? new CropRecord(new DefinitionId(CropGood), CropYield, CropKeepsSeconds) : null,
        PostPlaces = PostPlaces,
        PacksUp = PacksUp,
        HoldsAssembly = HoldsAssembly,
    };
}

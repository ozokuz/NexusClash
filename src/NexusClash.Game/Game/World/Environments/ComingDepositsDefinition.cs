using System.Linq;
using Godot;
using NexusClash.Simulation.Definitions;

namespace NexusClash.World.Environments;

/// <summary>Editor-authored: the Deposits that come to a world while a match runs, as <see cref="ComingDepositsRecord"/> says.</summary>
[GlobalClass]
public sealed partial class ComingDepositsDefinition : Resource
{
    [Export] public ComingKindDefinition[] Kinds { get; set; } = [];

    /// <summary>About how many a Storm brings to the whole Map; every Side gets the same kinds. 0 for none.</summary>
    [ExportGroup("With a Storm")]
    [Export] public int PerStorm { get; set; }

    /// <summary>When the first and the last of them come down, in percent of the Storm.</summary>
    [Export(PropertyHint.Range, "0,100,1")] public int FirstPercent { get; set; }
    [Export(PropertyHint.Range, "0,100,1")] public int LastPercent { get; set; }

    /// <summary>How long the way from an HQ to those meant for its Side is, in metres.</summary>
    [Export] public float NearHq { get; set; }
    [Export] public float FarFromHq { get; set; }

    /// <summary>At which seconds of the match one comes down that is as far for everybody, and how long before everybody is told.</summary>
    [ExportGroup("At fixed times")]
    [Export] public int[] AtSeconds { get; set; } = [];
    [Export] public int NoticeSeconds { get; set; }

    /// <summary>The least way from any HQ as the crow flies, in metres.</summary>
    [ExportGroup("")]
    [Export] public float ClearOfHq { get; set; }

    /// <summary>What a Unit and a building under it lose, in percent of their full health, and how long before people step out of the ring by themselves. 0 for both harms: it harms nothing and comes only where there is room.</summary>
    [ExportGroup("Impact")]
    [Export] public int UnitHarm { get; set; }
    [Export] public int BuildingHarm { get; set; }
    [Export] public int StepOffSeconds { get; set; }

    /// <summary>The ceiling they come out of, where nothing holds it; null for what comes out of the sky. What a Storm brings is then up to it alone.</summary>
    [ExportGroup("")]
    [Export] public CeilingDefinition? Ceiling { get; set; }

    public ComingDepositsRecord ToRecord() => new()
    {
        Kinds = [.. Kinds.Select(kind => kind.ToRecord())],
        PerStorm = PerStorm,
        FirstPercent = FirstPercent,
        LastPercent = LastPercent,
        NearHq = NearHq,
        FarFromHq = FarFromHq,
        AtSeconds = [.. AtSeconds],
        NoticeSeconds = NoticeSeconds,
        ClearOfHq = ClearOfHq,
        Impact = UnitHarm > 0 || BuildingHarm > 0 ? new ImpactRecord(UnitHarm, BuildingHarm, StepOffSeconds) : null,
        Ceiling = Ceiling?.ToRecord(),
    };
}

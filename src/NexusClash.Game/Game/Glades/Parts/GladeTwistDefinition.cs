using System.Collections.Generic;
using System.Linq;
using Godot;
using NexusClash.Data;
using NexusClash.MapEvents.Effects;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Glades;

namespace NexusClash.Glades.Parts;

/// <summary>Editor-authored changed rule of a Glade. <see cref="GladeTwistRecord"/> has the rules in full.</summary>
[GlobalClass]
public sealed partial class GladeTwistDefinition : GladePartDefinition
{
    /// <summary>What one Choice still takes, in hundredths, as somebody began it; 100 when nobody did.</summary>
    [Export] public int BegunPercent { get; set; } = 100;

    /// <summary>On when the Glade is one with that of a rival.</summary>
    [Export] public bool IsTwin { get; set; }

    /// <summary>How long after it was opened the Cover closes again, in seconds; 0 for never.</summary>
    [Export] public int ClosesAfterSeconds { get; set; }

    /// <summary>For how long after a Storm began crews can work there, in seconds; 0 for always.</summary>
    [Export] public int StormSeconds { get; set; }

    /// <summary>On when one of its white stones lies in the grass.</summary>
    [Export] public bool HasFallenStone { get; set; }

    /// <summary>On when something else lives there too.</summary>
    [Export] public bool HasTenant { get; set; }

    /// <summary>What a gentle Choice brings as well.</summary>
    [Export] public EventEffectDefinition[] ForGentle { get; set; } = [];

    /// <summary>What a rude Choice brings as well.</summary>
    [Export] public EventEffectDefinition[] ForRude { get; set; } = [];

    /// <summary>What a gentle Choice says of that.</summary>
    [Export] public string GentleText { get; set; } = string.Empty;

    /// <summary>What a rude Choice says of that.</summary>
    [Export] public string RudeText { get; set; } = string.Empty;

    public override IEnumerable<EventEffectDefinition> Effects => ForGentle.Concat(ForRude).SelectMany(effect => effect.WithParts());

    public GladeTwistRecord ToRecord() => new()
    {
        Id = new DefinitionId(Id),
        Tags = AuthoredIds.ToIds(Tags),
        Value = Value,
        Weight = Weight,
        Environments = AuthoredIds.ToIds(Environments),
        BegunPercent = BegunPercent,
        IsTwin = IsTwin,
        ClosesAfterSeconds = ClosesAfterSeconds,
        StormSeconds = StormSeconds,
        HasFallenStone = HasFallenStone,
        HasTenant = HasTenant,
        ForGentle = ToEffects(ForGentle),
        ForRude = ToEffects(ForRude),
    };
}

using System.Collections.Generic;
using Godot;
using NexusClash.Data;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Heroes.Effects;

/// <summary>Cast in a direction: blades fly in a fan through every enemy on their ways, and several hit one close by.</summary>
[GlobalClass]
public sealed partial class BladeFanDefinition : AbilityEffectDefinition
{
    [Export] public int Blades { get; set; }
    [Export] public float SpreadDegrees { get; set; }
    [Export] public float Length { get; set; }

    /// <summary>How wide the way of one blade is, in metres.</summary>
    [Export] public float Width { get; set; }
    [Export, Paced(PacedBy.Damage)] public int Damage { get; set; }

    /// <summary>How near the edge of an enemy must be for more than one blade to hit it, in metres.</summary>
    [Export] public float CloseRange { get; set; }
    [Export] public int MostHitsClose { get; set; }

    public override AbilityEffect ToRecord() => ToFan();

    /// <summary>Where each blade ends that is thrown from <paramref name="from"/> towards <paramref name="point"/>.</summary>
    public IEnumerable<Vector3> EndsOf(Vector3 from, Vector3 point)
    {
        Vector3 middle = ((point - from) with { Y = 0f }).Normalized() * Length;
        BladeFan fan = ToFan();
        for (int i = 0; i < Blades; i++)
        {
            yield return from + middle.Rotated(Vector3.Up, fan.AngleOf(i));
        }
    }

    private BladeFan ToFan() => new(Blades, SpreadDegrees, Length, Width, Damage, CloseRange, MostHitsClose);
}

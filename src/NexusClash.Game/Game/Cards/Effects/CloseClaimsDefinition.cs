using Godot;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Cards.Effects;

/// <summary>Closes one building of every owner for a while, all of about the same worth, and puts more Claims up for auction.</summary>
[GlobalClass]
public sealed partial class CloseClaimsDefinition : CardEffectDefinition
{
    [Export] public int Seconds { get; set; } = 90;

    /// <summary>How many Claims are sold meanwhile.</summary>
    [Export] public int Claims { get; set; }

    /// <summary>On when the owner who took the most out of the land since the last time loses one more, in a world with a shared patience.</summary>
    [Export] public bool MostForWhoTookMost { get; set; }

    public override CardEffect ToRecord() => new CloseClaims(Seconds, Claims, MostForWhoTookMost);
}

using Godot;
using NexusClash.Simulation.Views;

namespace NexusClash.Heroes.Visuals;

/// <summary>The ring on the ground round a Unit that a Hero's ability works on, in that ability's colour; authored in unit_condition_ring.tscn.</summary>
public sealed partial class UnitConditionRing : MeshInstance3D
{
    [Export] private Material _overclocked = null!;
    [Export] private Material _tired = null!;
    [Export] private Material _blocking = null!;
    [Export] private Material _mustered = null!;
    [Export] private Material _pulled = null!;

    /// <summary>Shows the ring for <paramref name="conditions"/>, or hides it when none has a colour. With several, the one that matters most in a fight shows.</summary>
    public void Show(UnitConditionFlags conditions)
    {
        Material? material = conditions.HasFlag(UnitConditionFlags.Pulled) ? _pulled
            : conditions.HasFlag(UnitConditionFlags.Blocking) ? _blocking
            : conditions.HasFlag(UnitConditionFlags.MovesFaster | UnitConditionFlags.AttacksFaster) ? _overclocked
            : conditions.HasFlag(UnitConditionFlags.MovesSlower | UnitConditionFlags.AttacksSlower) ? _tired
            : conditions.HasFlag(UnitConditionFlags.Mustered) ? _mustered
            : null;
        Visible = material != null;
        if (material != null)
        {
            MaterialOverride = material;
        }
    }
}

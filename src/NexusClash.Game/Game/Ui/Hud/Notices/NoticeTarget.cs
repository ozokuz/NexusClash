using Godot;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;

namespace NexusClash.Ui.Hud.Notices;

/// <summary>What exactly a <see cref="Notice"/> is about, which a click on it goes to: a place on the Map, or one thing in its panel.</summary>
public abstract record NoticeTarget
{
    private NoticeTarget()
    {
    }

    /// <summary>The camera goes there and no panel opens. A click also selects the <paramref name="Building"/> there, if it is one.</summary>
    public sealed record Place(Vector3 Position, EntityId Building = default) : NoticeTarget;

    public sealed record Glade(EntityId Id) : NoticeTarget;

    /// <summary>A Patent whose licence is offered.</summary>
    public sealed record Licence(DefinitionId Patent) : NoticeTarget;

    /// <summary>A Side that the reader trades with, or of whose trade a Spectator reads.</summary>
    public sealed record Partner(SideId Side) : NoticeTarget;
}

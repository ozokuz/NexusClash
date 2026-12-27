using Godot;
using NexusClash.Glades;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Cards.Effects;

/// <summary>Crews of the Side have one more way to deal with a Glade.</summary>
[GlobalClass]
public sealed partial class AddGladeWayDefinition : CardEffectDefinition
{
    /// <summary>How long the work takes, in percent of the usual time.</summary>
    [Export] public int TimePercent { get; set; } = 100;

    /// <summary>How many Choices of the Glade they may take.</summary>
    [Export] public int Choices { get; set; } = 1;

    /// <summary>How much they get for each, in percent of all of it.</summary>
    [Export] public int RewardPercent { get; set; } = 100;

    /// <summary>On when they pay none of the Goods a Choice asks for.</summary>
    [Export] public bool IsFree { get; set; }

    /// <summary>On when everything that lives there wakes up.</summary>
    [Export] public bool Wakes { get; set; }

    /// <summary>What the creatures it wakes do from then on; none for one that wakes none.</summary>
    [Export] public CreatureTaskDefinition? Woken { get; set; }

    /// <summary>The kinds of people and creatures, by id, that never talk to a Side again that did this once.</summary>
    [Export] public string[] TurnsAway { get; set; } = [];

    /// <summary>What the button says that picks it for a Choice.</summary>
    [Export] public string ButtonText { get; set; } = string.Empty;

    public override CardEffect ToRecord() => new AddGladeWay(TimePercent, Choices, RewardPercent, IsFree, Wakes)
    {
        Woken = Woken?.ToRecord(),
        TurnsAway = [.. System.Array.ConvertAll(TurnsAway, people => new DefinitionId(people))],
    };
}

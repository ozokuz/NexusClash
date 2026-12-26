using Godot;
using NexusClash.Simulation.Definitions;
using NexusClash.Systems.Goods;

namespace NexusClash.Entities.Buildings;

/// <summary>
/// Editor-authored change of job a building offers: the Unit that goes in, the Unit that comes out,
/// what it costs and how long it takes. A change that undoes another in the same building refunds a
/// share of that one's cost, so a change back needs no cost of its own.
/// </summary>
[GlobalClass]
public sealed partial class RetrainDefinition : Resource
{
    /// <summary>The id of the Unit that can take this change.</summary>
    [Export] public string From { get; set; } = string.Empty;

    /// <summary>The id of the Unit it becomes.</summary>
    [Export] public string To { get; set; } = string.Empty;

    /// <summary>The amount of each Good, by Good id, spent when the training starts; empty for a free change.</summary>
    [Export] public Godot.Collections.Dictionary<string, int> Cost { get; set; } = new();

    /// <summary>The amount of each Good, by Good id, given back when it is done, for a Unit trained in another building; empty for none.</summary>
    [Export] public Godot.Collections.Dictionary<string, int> Refund { get; set; } = new();
    [Export] public float Seconds { get; set; }

    public RetrainRecord ToRecord() => new()
    {
        From = new DefinitionId(From),
        To = new DefinitionId(To),
        Cost = AuthoredGoods.ToAmounts(Cost),
        Refund = AuthoredGoods.ToAmounts(Refund),
        Seconds = Seconds,
    };
}

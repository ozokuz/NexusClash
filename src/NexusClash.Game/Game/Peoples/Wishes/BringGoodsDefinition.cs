using Godot;
using NexusClash.Data;
using NexusClash.Simulation.Peoples;
using NexusClash.Simulation.Peoples.Wishes;

namespace NexusClash.Peoples.Wishes;

/// <summary>Goods in every Weather cycle. <see cref="BringGoods"/> has the rules in full.</summary>
[GlobalClass]
public sealed partial class BringGoodsDefinition : PeopleWishDefinition
{
    /// <summary>The ids of the Goods that will do.</summary>
    [Export] public string[] AnyOf { get; set; } = [];
    [Export] public int Amount { get; set; }

    /// <summary>The most a Worker carries there at once.</summary>
    [Export] public int PerTrip { get; set; }

    public override PeopleWish ToRecord() => new BringGoods(AuthoredIds.ToIds(AnyOf), Amount, PerTrip);
}

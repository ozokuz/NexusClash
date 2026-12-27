using Godot;
using NexusClash.Simulation.Glades;
using NexusClash.Simulation.Glades.Ruins;

namespace NexusClash.Glades.Ruins;

/// <summary>Editor-authored <see cref="ShareGoods"/>, which has the rules in full.</summary>
[GlobalClass]
public sealed partial class ShareGoodsDefinition : RuinDefinition
{
    [Export] public int Cells { get; set; } = 15;
    [Export] public int EverySeconds { get; set; } = 3;
    [Export] public int GonePerMille { get; set; } = 100;

    public override RuinRecord ToRecord() => new ShareGoods(Cells, EverySeconds, GonePerMille);
}

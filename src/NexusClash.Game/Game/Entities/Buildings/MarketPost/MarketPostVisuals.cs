using Godot;
using NexusClash.Data;
using NexusClash.Entities.Parcels;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Views;

namespace NexusClash.Entities.Buildings.MarketPost;

/// <summary>
/// What goes on at a Market Post, authored in its scene: the flag of each guest on the pole, a parcel of what its own Side set out and one of what lies there for guests on the two sides of the
/// counter, and a lamp that is lit while anybody has a deal there.
/// </summary>
public sealed partial class MarketPostVisuals : Node
{
    [Export] private Node3D _model = null!;
    [Export] private Material _darkLamp = null!;

    /// <summary>One for each guest, with a mesh SideColor.</summary>
    [Export] private Node3D[] _flags = [];
    [Export] private CarriedLoad _ours = null!;
    [Export] private CarriedLoad _theirs = null!;

    private ValueList<SideId>? _shown;

    public DefinitionId? OurGood => _ours.Good;
    public DefinitionId? TheirGood => _theirs.Good;
    public int Flags => _shown?.Count ?? 0;

    /// <summary>Shows the flags of <paramref name="guests"/> and what lies in <paramref name="stores"/>.</summary>
    public void Show(ValueList<SideId> guests, ValueList<StoreView> stores, MatchGoods goods)
    {
        _ours.Show(MostOf(stores, StoreRole.Counter), goods);
        _theirs.Show(MostOf(stores, StoreRole.Guests), goods);
        if (guests.Equals(_shown))
        {
            return;
        }

        _shown = guests;
        foreach (Node lamp in _model.FindChildren("Lamp", nameof(MeshInstance3D), owned: false))
        {
            ((MeshInstance3D)lamp).MaterialOverride = guests.Count > 0 ? null : _darkLamp;
        }

        for (int i = 0; i < _flags.Length; i++)
        {
            _flags[i].Visible = i < guests.Count;
            if (i < guests.Count && _flags[i].FindChild("SideColor", owned: false) is MeshInstance3D cloth)
            {
                cloth.MaterialOverride = SidePaletteResource.Default.Of(guests[i]).BuildingMaterial;
            }
        }
    }

    private static DefinitionId? MostOf(ValueList<StoreView> stores, StoreRole role)
    {
        (DefinitionId? most, int amount) = (null, 0);
        foreach (StoreView store in stores)
        {
            foreach (GoodAmount held in store.Role == role ? store.Held : [])
            {
                (most, amount) = held.Amount > amount ? (held.Good, held.Amount) : (most, amount);
            }
        }

        return most;
    }
}

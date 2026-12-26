using System.Collections.Generic;
using Godot;
using NexusClash.Data;
using NexusClash.Entities.Parcels;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Views;
using NexusClash.Systems.Goods;

namespace NexusClash.Entities.Buildings.Waystation;

/// <summary>What lies on the shelves of a Waystation, one Good on each: one parcel for a few, a second behind it once the shelf is half full.</summary>
public sealed partial class WaystationVisuals : Node
{
    /// <summary>The shelves from left to right, each with the places on it as children.</summary>
    [Export] private Node3D[] _shelves = [];
    [Export] private float _parcelScale = 1.3f;

    private readonly Dictionary<Node3D, CarriedLoad> _parcels = [];
    private ValueList<StoreView> _shown = [];

    /// <summary>How many parcels lie there.</summary>
    public int Parcels { get; private set; }

    public void Show(ValueList<StoreView> stores, MatchGoods goods)
    {
        if (stores.Equals(_shown))
        {
            return;
        }

        _shown = stores;
        Parcels = 0;
        List<GoodAmount> lying = [];
        StoreView? store = null;
        foreach (StoreView each in stores)
        {
            if (each.Role == StoreRole.Shelf)
            {
                store = each;
                lying.AddRange(each.Held);
            }
        }

        for (int i = 0; i < _shelves.Length; i++)
        {
            GoodAmount? on = i < lying.Count ? lying[i] : null;
            int places = _shelves[i].GetChildCount();
            for (int k = 0; k < places; k++)
            {
                bool isFilled = on is GoodAmount held && held.Amount * places > store!.Limits[held.Good] * k;
                Node3D place = _shelves[i].GetChild<Node3D>(k);
                if (!_parcels.TryGetValue(place, out CarriedLoad? parcel))
                {
                    parcel = CarriedLoad.Create(place);
                    parcel.Transform = new Transform3D(Basis.Identity.Scaled(Vector3.One * _parcelScale), Vector3.Zero);
                    _parcels.Add(place, parcel);
                }

                parcel.Show(isFilled ? on!.Value.Good : null, goods);
                Parcels += isFilled ? 1 : 0;
            }
        }
    }
}

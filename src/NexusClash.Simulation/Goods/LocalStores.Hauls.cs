using System.Collections.Generic;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;

namespace NexusClash.Simulation.Goods;

/// <summary>
/// How Goods get from one store to another: whoever carries them reserves them where they lie and room for them where they go before it
/// takes a step, so two never walk for the same Goods or the same room. Whoever plans the trips asks here and holds nothing of its own.
/// </summary>
public sealed partial class LocalStores
{
    private readonly SortedDictionary<EntityId, Haul> _hauls = [];
    private readonly SortedDictionary<EntityId, CarryAsk> _asks = [];

    /// <summary>Every load under way, in the order of its carriers.</summary>
    internal IReadOnlyCollection<Haul> Hauls => _hauls.Values;

    internal Haul? HaulOf(EntityId carrier) => _hauls.TryGetValue(carrier, out Haul haul) ? haul : null;

    /// <summary>The Carry Order of <paramref name="unit"/>; null when it has none.</summary>
    internal CarryAsk? AskOf(EntityId unit) => _asks.TryGetValue(unit, out CarryAsk ask) ? ask : null;

    internal void Ask(EntityId unit, CarryAsk ask) => _asks[unit] = ask;

    /// <summary>How much of <paramref name="good"/> somebody could be sent to fetch at <paramref name="building"/>.</summary>
    internal int FetchableAt(EntityId building, DefinitionId good) => FetchStore(building, IndexOf(good)) is GoodsStore store ? store.Fetchable(IndexOf(good)) : 0;

    /// <summary>The same with what lies in an In-tray for its building to use.</summary>
    internal int UsableIn(EntityId building, DefinitionId good) => FetchStore(building, IndexOf(good)) is { IsSpokenFor: false } store ? store.Usable(IndexOf(good)) : 0;

    /// <summary>How much more of <paramref name="good"/> <paramref name="building"/> takes. Only a Worker from a Deposit puts something into the Out-tray of a Station (<paramref name="gathered"/>).</summary>
    internal int RoomAt(EntityId building, DefinitionId good, bool gathered = false) =>
        ReceivingStore(building, IndexOf(good), gathered) is GoodsStore store ? store.RoomFor(IndexOf(good)) : 0;

    /// <summary>
    /// Reserves up to <paramref name="most"/> of <paramref name="good"/> for <paramref name="carrier"/> at <paramref name="from"/> and at
    /// <paramref name="to"/>, in place of what it had reserved; returns how much, 0 when one of the two has none. From none it has the Goods in hand already.
    /// <paramref name="fromGround"/> says that <paramref name="from"/> is a crate, of which the caller knows how much there is (<see cref="PromisedOf"/>).
    /// <paramref name="outOf"/> and <paramref name="into"/> name one store there, for the Goods of a deal, which nobody else may touch.
    /// <paramref name="evenNeeded"/> takes from an In-tray what its building wants to use itself.
    /// </summary>
    internal int Reserve(EntityId carrier, DefinitionId good, EntityId from, EntityId to, int most, bool gathered = false, bool fromGround = false,
        StoreRole? outOf = null, StoreRole? into = null, bool evenNeeded = false)
    {
        Cancel(carrier);
        int index = IndexOf(good);
        if (At(to) is not BuildingStores taker || (into is StoreRole place ? taker[place] : ReceivingStore(to, index, gathered)) is not GoodsStore receiver)
        {
            return 0;
        }

        BuildingStores? giver = from.IsNone || fromGround ? null : At(from);
        GoodsStore? source = giver == null ? null : outOf is StoreRole shelf ? giver[shelf] : FetchStore(from, index);
        int amount = SimMath.Min(most, receiver.RoomFor(index));
        amount = from.IsNone || fromGround ? amount : SimMath.Min(amount, (evenNeeded ? source?.Usable(index) : source?.Fetchable(index)) ?? 0);
        if (amount <= 0)
        {
            return 0;
        }

        if (giver != null && source != null)
        {
            Change(giver, source, index, leaving: amount);
        }

        Change(taker, receiver, index, coming: amount);
        _hauls.Add(carrier, new Haul(carrier, good, amount, from, fromGround ? StoreRole.Ground : source?.Role ?? default, to, receiver.Role));
        return amount;
    }

    /// <summary>Takes what <paramref name="carrier"/> reserved out of the store it stands at; the caller puts it into its hands.</summary>
    internal void PickUp(EntityId carrier)
    {
        Haul haul = _hauls[carrier];
        Change(EndOf(haul.From, haul.FromRole), IndexOf(haul.Good), held: -haul.Amount, leaving: -haul.Amount);
        _hauls[carrier] = haul with { From = EntityId.None };
    }

    /// <summary>Puts what <paramref name="carrier"/> brought into the store it reserved room in; the caller takes it out of its hands.</summary>
    internal void PutDown(EntityId carrier)
    {
        Haul haul = _hauls[carrier];
        Change(EndOf(haul.To, haul.ToRole), IndexOf(haul.Good), held: haul.Amount, coming: -haul.Amount);
        _hauls.Remove(carrier);
    }

    /// <summary>Lets go of what <paramref name="carrier"/> reserved. What it holds stays in its hands.</summary>
    internal void Cancel(EntityId carrier)
    {
        if (!_hauls.Remove(carrier, out Haul haul))
        {
            return;
        }

        int good = IndexOf(haul.Good);
        if (!haul.IsPickedUp && !haul.IsFromGround)
        {
            Change(EndOf(haul.From, haul.FromRole), good, leaving: -haul.Amount);
        }

        Change(EndOf(haul.To, haul.ToRole), good, coming: -haul.Amount);
    }

    /// <summary><paramref name="unit"/> has another Order: it lets go of its load and its Carry Order, and hauls for no Depot any more.</summary>
    internal void Release(EntityId unit)
    {
        Cancel(unit);
        _asks.Remove(unit);
        _haulers.Remove(unit);
    }

    private void CancelHaulsAt(EntityId building)
    {
        List<EntityId> carriers = [];
        foreach (Haul haul in _hauls.Values)
        {
            if (haul.From == building || haul.To == building)
            {
                carriers.Add(haul.Carrier);
            }
        }

        foreach (EntityId carrier in carriers)
        {
            Cancel(carrier);
        }
    }

    private GoodsStore? FetchStore(EntityId building, int good)
    {
        BuildingStores? stores = At(building);
        return stores?.OutTray is GoodsStore tray && tray.Fetchable(good) > 0 ? tray
            : stores?.Table ?? stores?.Heap ?? stores?.InTray;
    }

    private GoodsStore? ReceivingStore(EntityId building, int good, bool gathered)
    {
        BuildingStores? stores = At(building);
        return gathered && stores is { IsStation: true, OutTray: GoodsStore tray } && tray.LimitOf(good) > 0 ? tray
            : stores?.Bill is GoodsStore bill && bill.RoomFor(good) > 0 ? bill
            : stores is { Site: null, Larder: GoodsStore larder, InTray: GoodsStore needs } && larder.LimitOf(good) == 0 && needs.LimitOf(good) > 0 ? needs // A camp keeps food, and Medicine for the wounded.
            : stores?.Site ?? stores?.Table ?? stores?.Heap ?? stores?.Counter ?? stores?.InTray;
    }

    private void WalkHauls(IStateWalker walker)
    {
        List<Haul> hauls = [.. _hauls.Values];
        List<KeyValuePair<EntityId, CarryAsk>> asks = [.. _asks];
        int haulCount = hauls.Count;
        int askCount = asks.Count;
        walker.Walk(ref haulCount);
        walker.Walk(ref askCount);
        if (walker.IsReading)
        {
            _hauls.Clear();
            _asks.Clear();
        }

        for (int i = 0; i < haulCount; i++)
        {
            Haul haul = walker.IsReading ? default : hauls[i];
            DefinitionId good = haul.Good;
            int amount = haul.Amount;
            int fromRole = (int)haul.FromRole;
            int toRole = (int)haul.ToRole;
            EntityId carrier = WalkId(walker, haul.Carrier);
            walker.Walk(ref good);
            walker.Walk(ref amount);
            EntityId from = WalkId(walker, haul.From);
            walker.Walk(ref fromRole);
            EntityId to = WalkId(walker, haul.To);
            walker.Walk(ref toRole);
            if (walker.IsReading)
            {
                _hauls.Add(carrier, new Haul(carrier, good, amount, from, (StoreRole)fromRole, to, (StoreRole)toRole));
            }
        }

        for (int i = 0; i < askCount; i++)
        {
            (EntityId unit, CarryAsk ask) = walker.IsReading ? default : asks[i];
            DefinitionId? good = ask.Good;
            unit = WalkId(walker, unit);
            EntityId from = WalkId(walker, ask.From);
            EntityId to = WalkId(walker, ask.To);
            walker.Walk(ref good);
            if (walker.IsReading)
            {
                _asks.Add(unit, new CarryAsk(from, to, good));
            }
        }
    }

    private static EntityId WalkId(IStateWalker walker, EntityId id)
    {
        int value = id.Value;
        walker.Walk(ref value);
        return new EntityId(value);
    }
}

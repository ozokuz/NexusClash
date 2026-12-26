using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Views;

namespace NexusClash.Simulation.Net;

/// <summary>What lies at a building.</summary>
public static partial class MatchViewCodec
{
    private static void WriteStores(PacketWriter writer, ValueList<StoreView> stores)
    {
        writer.WriteCount(stores.Count);
        foreach (StoreView store in stores)
        {
            writer.Write((byte)store.Role);
            WriteGoods(writer, store.Held);
            WriteGoods(writer, store.Limits);
            writer.Write(store.Room);
            WriteGoods(writer, store.Coming);
            WriteGoods(writer, store.Keeps);
        }
    }

    private static ValueList<StoreView> ReadStores(PacketReader reader)
    {
        var stores = new StoreView[reader.ReadCount()];
        for (int i = 0; i < stores.Length; i++)
        {
            stores[i] = new StoreView(reader.ReadEnum<StoreRole>(), ReadGoods(reader), ReadGoods(reader), reader.ReadInt32()) { Coming = ReadGoods(reader), Keeps = ReadGoods(reader) };
        }

        return [.. stores];
    }

    private static void WriteStoresDetail(PacketWriter writer, BuildingDetail detail)
    {
        WriteOptional(writer, (int?)detail.TraySize);
        writer.Write(detail.Haulers != null);
        if (detail.Haulers is HaulersView haulers)
        {
            writer.Write(haulers.Wanted);
            writer.Write(haulers.Count);
            writer.Write(haulers.Busy);
        }

        writer.Write(detail.Hauling != null);
        if (detail.Hauling is HaulingView hauling)
        {
            writer.Write(hauling.Depot);
            writer.Write((byte)hauling.State);
        }

        writer.Write(detail.HasFirstCall);
        WriteOptional(writer, detail.IsFront is bool front ? (front ? 1 : 0) : null);
        WriteCartYard(writer, detail.CartYard);
        WriteHome(writer, detail.Home);
        WriteStandstill(writer, detail.Standstill);
    }

    private static void WriteSupply(PacketWriter writer, UnitDetail detail)
    {
        writer.Write(detail.CanRearm);
        writer.Write(detail.Supply != null);
        if (detail.Supply is SupplyView supply)
        {
            writer.Write(supply.SecondsLeft);
            writer.Write(supply.Meals);
            writer.Write(supply.IsHungry);
        }
    }

    private static (bool CanRearm, SupplyView? Supply) ReadSupply(PacketReader reader) =>
        (reader.ReadBool(), reader.ReadBool() ? new SupplyView(reader.ReadInt32(), reader.ReadInt32(), reader.ReadBool()) : null);

    private static void WriteLoad(PacketWriter writer, GoodAmount? load)
    {
        writer.Write(load != null);
        if (load is GoodAmount carried)
        {
            writer.Write(carried.Good);
            writer.Write(carried.Amount);
        }
    }

    private static GoodAmount? ReadLoad(PacketReader reader) => reader.ReadBool() ? new GoodAmount(reader.ReadDefinitionId(), reader.ReadInt32()) : null;

    private static TraySize? ReadTraySize(PacketReader reader)
    {
        if (ReadOptionalInt(reader) is not int size)
        {
            return null;
        }

        return System.Enum.IsDefined((TraySize)size) ? (TraySize)size : throw new System.IO.InvalidDataException($"{size} is no size of trays.");
    }

    private static BuildingDetail ReadStoresDetail(PacketReader reader, BuildingDetail detail) => detail with
    {
        TraySize = ReadTraySize(reader),
        Haulers = reader.ReadBool() ? new HaulersView(reader.ReadInt32(), reader.ReadInt32(), reader.ReadInt32()) : null,
        Hauling = reader.ReadBool() ? new HaulingView(reader.ReadEntityId(), reader.ReadEnum<HaulingState>()) : null,
        HasFirstCall = reader.ReadBool(),
        IsFront = ReadOptionalInt(reader) is int front ? front != 0 : null,
        CartYard = ReadCartYard(reader),
        Home = ReadHome(reader),
        Standstill = ReadStandstill(reader),
    };

    private static void WriteGoods(PacketWriter writer, GoodAmounts goods)
    {
        writer.WriteCount(goods.Count);
        foreach (GoodAmount amount in goods)
        {
            writer.Write(amount.Good);
            writer.Write(amount.Amount);
        }
    }

    private static GoodAmounts ReadGoods(PacketReader reader)
    {
        var goods = new GoodAmount[reader.ReadCount()];
        for (int i = 0; i < goods.Length; i++)
        {
            goods[i] = new GoodAmount(reader.ReadDefinitionId(), reader.ReadInt32());
        }

        return [.. goods];
    }
}

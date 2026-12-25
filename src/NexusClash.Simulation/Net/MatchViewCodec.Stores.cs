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
        }
    }

    private static ValueList<StoreView> ReadStores(PacketReader reader)
    {
        var stores = new StoreView[reader.ReadCount()];
        for (int i = 0; i < stores.Length; i++)
        {
            stores[i] = new StoreView(reader.ReadEnum<StoreRole>(), ReadGoods(reader), ReadGoods(reader), reader.ReadInt32());
        }

        return [.. stores];
    }

    private static TraySize? ReadTraySize(PacketReader reader)
    {
        if (ReadOptionalInt(reader) is not int size)
        {
            return null;
        }

        return System.Enum.IsDefined((TraySize)size) ? (TraySize)size : throw new System.IO.InvalidDataException($"{size} is no size of trays.");
    }
}

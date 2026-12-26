using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Views;

namespace NexusClash.Simulation.Net;

/// <summary>What people need on the wire. One byte stands for a Side whose people need nothing.</summary>
public static partial class MatchViewCodec
{
    private static void WriteFood(PacketWriter writer, FoodState? food)
    {
        writer.Write(food.HasValue);
        if (food is FoodState state)
        {
            writer.Write(state.Meals);
            writer.Write(state.Eaters);
            writer.Write(state.Seconds);
            writer.Write(state.Hungry);
        }
    }

    private static FoodState? ReadFood(PacketReader reader) =>
        reader.ReadBool() ? new FoodState(reader.ReadInt32(), reader.ReadInt32(), reader.ReadInt32(), reader.ReadInt32()) : null;

    private static void WriteHome(PacketWriter writer, HomeView? home)
    {
        writer.Write(home != null);
        if (home != null)
        {
            writer.Write(home.Housing);
            writer.Write((byte)home.Planned);
        }
    }

    private static HomeView? ReadHome(PacketReader reader) => reader.ReadBool() ? new HomeView(reader.ReadInt32(), reader.ReadEnum<UpgradeKind>()) : null;
}

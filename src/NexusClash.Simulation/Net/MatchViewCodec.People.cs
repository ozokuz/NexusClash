using NexusClash.Simulation.Matches;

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
}

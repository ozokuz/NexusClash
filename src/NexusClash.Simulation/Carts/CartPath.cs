using System.Numerics;
using NexusClash.Simulation.Roads;

namespace NexusClash.Simulation.Carts;

/// <summary>Where on the ground a Cart on the road is: in the file to the right of the middle, round a turn in one curve.</summary>
internal static class CartPath
{
    /// <summary>How far to the right of the middle of the road a Cart drives, in metres.</summary>
    private const float File = 0.25f;

    /// <summary>How far behind the front of its place the middle of the bed is.</summary>
    private const float BedBehindFront = 1f;

    /// <summary>How far ahead of the middle of the bed the puller walks.</summary>
    public const float PullerAhead = 0.72f;

    /// <summary>Puts <paramref name="cart"/> where it is on its route and says where its puller walks. Heights are left at 0.</summary>
    public static (Vector3 Bed, float BedYaw, Vector3 Puller, float PullerYaw) Place(RoadNetwork roads, CartState cart)
    {
        float half = Buildings.BuildGrid.CellSize * 0.5f;
        float front = (cart.Front + 1 + (cart.Front < cart.Reserved ? cart.Progress : 0f)) * half;
        (Vector3 bed, float bedYaw) = At(roads, cart, front - BedBehindFront);
        (Vector3 puller, float pullerYaw) = At(roads, cart, front - BedBehindFront + PullerAhead);
        return (bed, bedYaw, puller, pullerYaw);
    }

    /// <summary>Where the puller of a Cart stands that isn't on the road.</summary>
    public static Vector3 PullerBeside(Vector3 bed, float yaw) =>
        bed + (new Vector3((float)SimMath.Sin(yaw), 0f, (float)SimMath.Cos(yaw)) * PullerAhead);

    /// <summary>The point <paramref name="along"/> metres from where the route begins, and which way it leads there. Before it lies the way from where the Cart stood.</summary>
    private static (Vector3 Point, float Yaw) At(RoadNetwork roads, CartState cart, float along)
    {
        if (along < 0f)
        {
            (Vector3 start, float yaw) = At(roads, cart, 0f);
            float back = SimMath.Clamp(-along / BedBehindFront, 0f, 1f);
            Vector3 way = start - cart.Spot;
            bool isShort = (way.X * way.X) + (way.Z * way.Z) < 0.04f;
            return (Vector3.Lerp(start, cart.Spot, back), isShort ? yaw : YawOf(way));
        }

        int index = SimMath.Min((int)along, cart.Route.Count - 1);
        float t = SimMath.Clamp(along - index, 0f, 1f);
        int cell = cart.Route[index];
        Vector3 center = roads.CenterOf(cell);
        RoadSides into = index > 0 ? SideTowards(cart.Route[index - 1], cell) : cart.Route.Count > 1 ? SideTowards(cell, cart.Route[1]) : RoadSides.None;
        RoadSides outOf = index + 1 < cart.Route.Count ? SideTowards(cell, cart.Route[index + 1]) : into;
        if (into == RoadSides.None)
        {
            return (center, cart.SpotYaw);
        }

        Vector3 begin = center - (Step(into) * 0.5f) + RoadNetwork.FileOffset(into, File);
        Vector3 end = center + (Step(outOf) * 0.5f) + RoadNetwork.FileOffset(outOf, File);
        if (into == outOf)
        {
            return (Vector3.Lerp(begin, end, t), YawOf(Step(into)));
        }

        // Where the two files meet: a turn to the right is tight, one to the left wide.
        Vector3 corner = center + RoadNetwork.FileOffset(into, File) + RoadNetwork.FileOffset(outOf, File);
        var first = Vector3.Lerp(begin, corner, t);
        var second = Vector3.Lerp(corner, end, t);
        return (Vector3.Lerp(first, second, t), YawOf(second - first));
    }

    /// <summary>Which way it is from one cell to the one next to it.</summary>
    public static RoadSides SideTowards(int from, int to) => (to - from) switch
    {
        1 => RoadSides.East,
        -1 => RoadSides.West,
        > 1 => RoadSides.South,
        _ => RoadSides.North,
    };

    private static Vector3 Step(RoadSides side) => side switch
    {
        RoadSides.North => -Vector3.UnitZ,
        RoadSides.South => Vector3.UnitZ,
        RoadSides.East => Vector3.UnitX,
        _ => -Vector3.UnitX,
    };

    private static float YawOf(Vector3 way) => (float)SimMath.Atan2(way.X, way.Z);
}

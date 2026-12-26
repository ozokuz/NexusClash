using System.Linq;
using Godot;
using NexusClash.App;
using NexusClash.Entities.Units;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.World;

namespace NexusClash.Tools;

/// <summary>Stages a raid of Long Combined for the parity screenshot set: a Sawmill of the player's while it is robbed, and one of the player's own raiders on its way home past the crates of a Depot that fell.</summary>
internal static class RaidStaging
{
    public const string RobbedShot = "hud_long_raid_robbed";
    public const string RaiderShot = "hud_long_raid_loaded";

    public static readonly string[] Shots = [RobbedShot, RaiderShot];

    private static readonly DefinitionId _sawmill = new("sawmill");

    /// <summary>Stages <paramref name="shotId"/> beside the HQ of <paramref name="arena"/> and returns the point to look at.</summary>
    public static Vector3 Stage(ArenaBuildResult arena, string shotId)
    {
        MatchController match = arena.MatchController;
        Vector3 hq = arena.PlayerHq.GlobalPosition;
        Vector3 inward = new(hq.X < 0f ? 1f : -1f, 0f, hq.Z < 0f ? 1f : -1f);
        Vector3 At(float x, float z) => match.OnGround(hq + (inward * new Vector3(x, 0f, z)));

        bool isRobbed = shotId == RobbedShot;
        (SideId owner, SideId raiders) = isRobbed ? (SideId.Cyan, SideId.Orange) : (SideId.Orange, SideId.Cyan);
        match.Submit(MatchOrder.SetHaulers(SideId.Cyan, match.PlayerHq!.Id, 0));

        // The crates of a Depot that fell a moment ago.
        EntityId depot = MatchStaging.AddFinished(match, owner, new DefinitionId("depot"), At(12f, -3f));
        MatchStaging.AddGoods(match, depot, StoreRole.Depot, [Of("planks", 20), Of("ore", 14), Of("bricks", 10), Of("stone", 6), Of("tools", 4)]);
        match.RunTicks(1);
        match.Simulation!.Submit(owner, MatchOrder.DebugDestroy(owner, depot));

        EntityId mill = MatchStaging.AddFinished(match, owner, _sawmill, At(16f, 5f));
        MatchStaging.AddGoods(match, mill, StoreRole.OutTray, [Of("planks", 20)]);
        EntityId[] gang = [.. new[] { At(12f, 3f), At(13f, 6f), At(12.5f, 4.5f) }.Select(at => MatchStaging.SpawnUnit(match, raiders, UnitIds.CombatRobot, at))];
        foreach (EntityId raider in gang)
        {
            MatchStaging.SetAmmo(match, raider, 0);
        }

        match.RunTicks(1);
        match.Simulation.Submit(raiders, MatchOrder.ForUnits(MatchOrderKind.Steal, raiders, isRobbed ? gang[..2] : gang, mill));
        for (int tick = 0; tick < 20 * TickRate.TicksPerSecond && match.Simulation.GetUnit(gang[0]).Stolen == null; tick++)
        {
            match.RunTicks(1);
        }

        if (isRobbed)
        {
            // The last one starts when the first two are on their way.
            match.Simulation.Submit(raiders, MatchOrder.ForUnits(MatchOrderKind.Steal, raiders, [gang[2]], mill));
        }

        match.RunTicks((isRobbed ? 1 : 2) * TickRate.TicksPerSecond);
        if (!isRobbed && match.TryGetUnit(gang[0], out Unit? shown))
        {
            arena.PlayerInput.Selection.SelectSingleUnit(shown);
        }

        return At(11f, 2f);
    }

    private static GoodAmount Of(string good, int amount) => new(new DefinitionId(good), amount);
}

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

/// <summary>Stages fighters far from home in Long Combined for the parity screenshot set: a group that runs out of supply, one hungry fighter with a stick, and a Front Depot with fighters at its trays.</summary>
internal static class SupplyStaging
{
    public const string GroupShot = "hud_long_supply_group";
    public const string HungryShot = "hud_long_supply_hungry";
    public const string FrontShot = "hud_long_supply_front";

    public static readonly string[] Shots = [GroupShot, HungryShot, FrontShot];

    private static readonly DefinitionId _mage = new("mage");
    private static readonly DefinitionId _guard = new("guard");

    /// <summary>The match of the Carts, with Elarans: they eat.</summary>
    public static void ChooseMatch()
    {
        CartStaging.ChooseMatch();
        SceneRoutes.UseMatchSettings(SceneRoutes.CurrentMatchSettings with { Factions = [ElaranStaging.Elarans, ElaranStaging.Elarans] });
    }

    /// <summary>Stages <paramref name="shotId"/> beside the HQ of <paramref name="arena"/> and returns the point to look at.</summary>
    public static Vector3 Stage(ArenaBuildResult arena, string shotId)
    {
        MatchController match = arena.MatchController;
        Vector3 hq = arena.PlayerHq.GlobalPosition;
        Vector3 inward = new(hq.X < 0f ? 1f : -1f, 0f, hq.Z < 0f ? 1f : -1f);
        Vector3 At(float x, float z) => match.OnGround(hq + (inward * new Vector3(x, 0f, z)));

        EntityId front = MatchStaging.AddFinished(match, SideId.Cyan, new DefinitionId("front_depot"), At(12f, 4f));
        EntityId[] squad = [.. Enumerable.Range(0, 7).Select(i => MatchStaging.SpawnUnit(match, SideId.Cyan, i < 3 ? _guard : _mage, At(9f + (i % 4 * 1.6f), 7f + (i / 4 * 1.6f))))];
        match.Submit(MatchOrder.SetAutoRearm(SideId.Cyan, squad, shotId == FrontShot));
        for (int i = 0; i < squad.Length; i++)
        {
            match.Simulation!.SetFed(squad[i], i == 6 ? 0f : 200f + (20f * i));
            MatchStaging.SetAmmo(match, squad[i], i % 3);
        }

        if (shotId == FrontShot)
        {
            MatchStaging.AddGoods(match, front, StoreRole.Depot, [Of("mana", 30), Of("rations", 24), Of("planks", 6)]);
            match.RunTicks(3 * TickRate.TicksPerSecond);
            arena.PlayerInput.Selection.SelectSingleBuilding(match.TryGetBuilding(front, out Entities.Buildings.Building? depot) ? depot : null);
            return At(11f, 5f);
        }

        match.RunTicks(1);
        EntityId[] shown = shotId == HungryShot ? squad[^1..] : squad;
        arena.PlayerInput.Selection.ReplaceWithUnits([.. shown.Select(id => match.TryGetUnit(id, out Unit? unit) ? unit : null).OfType<Unit>()]);
        return At(11f, 6f);
    }

    private static GoodAmount Of(string good, int amount) => new(new DefinitionId(good), amount);
}

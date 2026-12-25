using System.Collections.Generic;
using Godot;
using NexusClash.App;
using NexusClash.Entities.Buildings;
using NexusClash.Entities.Units;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.World;

namespace NexusClash.Tools;

/// <summary>Stages matches where Cyan plays the Combhold, for the parity screenshot set (see <see cref="ParityShotStaging"/>).</summary>
internal static class CombholdStaging
{
    public const string BaseShot = "hud_combhold_base";
    public const string FightShot = "hud_combhold_fight";

    private static readonly DefinitionId _hive = new("hex_hive");
    private static readonly DefinitionId _press = new("honey_press");
    private static readonly DefinitionId _yard = new("royal_yard");
    private static readonly DefinitionId _smelter = new("wax_smelter");
    private static readonly DefinitionId _post = new("sting_post");
    private static readonly DefinitionId _stinger = new("stinger");
    private static readonly DefinitionId _droneGuard = new("drone_guard");

    private static GoodAmounts Plenty =>
        [new GoodAmount(StagedGoods.Wood, 240), new GoodAmount(StagedGoods.Ore, 160), new GoodAmount(StagedGoods.Crystal, 8), new GoodAmount(new DefinitionId("metal"), 24), new GoodAmount(new DefinitionId("honey"), 48)];

    public static bool IsCombholdShot(string shotId) => shotId is BaseShot or FightShot || AmberlynStaging.IsAmberlynShot(shotId) || BumbleStaging.IsBumbleShot(shotId);

    /// <summary>Has the next match scene pit the Combhold, as Cyan, against the Clankers.</summary>
    public static void ChooseFactions() =>
        SceneRoutes.UseMatchSettings(MatchSettings.Default with { Factions = [new DefinitionId("combhold"), new DefinitionId("clankers")] });

    /// <summary>Stages <paramref name="shotId"/> in <paramref name="arena"/> and returns the point to look at.</summary>
    public static Vector3 Stage(ArenaBuildResult arena, string shotId)
    {
        MatchController match = arena.MatchController;
        Vector3 hq = arena.PlayerHq.GlobalPosition;

        // A block that touches: the Yard by the HQ, the Smelter and a Hive by the Yard, the Press between the Hives.
        Building? yard = Place(match, _yard, hq + new Vector3(3.5f, 0f, 0.5f));
        Place(match, _smelter, hq + new Vector3(6.5f, 0f, 0.5f));
        Place(match, _press, hq + new Vector3(3.5f, 0f, 3.5f));
        Place(match, _hive, hq + new Vector3(6.5f, 0f, 3.5f));
        Place(match, _hive, hq + new Vector3(3.5f, 0f, 6.5f));
        Place(match, _post, hq + new Vector3(6f, 0f, 6f));
        MatchStaging.SetGoods(match, SideId.Cyan, Plenty);
        if (AmberlynStaging.IsAmberlynShot(shotId) && yard != null)
        {
            return AmberlynStaging.Stage(arena, shotId, hq, yard, Plenty);
        }

        if (BumbleStaging.IsBumbleShot(shotId))
        {
            return BumbleStaging.Stage(arena, shotId, hq, Plenty);
        }

        if (shotId == FightShot)
        {
            return StageFight(arena, hq + new Vector3(6f, 0f, 7.5f));
        }

        match.SpawnUnit(SideId.Cyan, _droneGuard, hq + new Vector3(-0.6f, 0f, 3.6f));
        match.SpawnUnit(SideId.Cyan, _stinger, hq + new Vector3(0.6f, 0f, 4.4f));
        match.RunTicks(2 * TickRate.TicksPerSecond);
        if (yard != null)
        {
            arena.PlayerInput.Selection.SelectSingleBuilding(yard);
        }

        return hq + new Vector3(3f, 0f, 4f);
    }

    /// <summary>Drone Guards near their buildings and a Sting Post hold Combat robots while Stingers come in.</summary>
    private static Vector3 StageFight(ArenaBuildResult arena, Vector3 front)
    {
        MatchController match = arena.MatchController;
        List<Unit> guards = [];
        for (int i = 0; i < 4; i++)
        {
            guards.Add(match.SpawnUnit(SideId.Cyan, _droneGuard, front + new Vector3(i * 1.3f, 0f, 1.5f)));
            match.SpawnUnit(SideId.Cyan, _stinger, front + new Vector3((i * 1.3f) - 4f, 0f, 0.5f));
            Unit enemy = match.SpawnUnit(SideId.Orange, UnitIds.CombatRobot, front + new Vector3(i * 1.4f, 0f, 7f));
            MatchStaging.SetAmmo(enemy, enemy.MagazineCapacity);
        }

        arena.PlayerInput.Selection.SelectSingleUnit(guards[0]);
        match.RunTicks(TickRate.TicksPerSecond);
        return front + new Vector3(0f, 0f, -0.5f);
    }

    private static Building? Place(MatchController match, DefinitionId building, Vector3 at)
    {
        MatchStaging.SetGoods(match, SideId.Cyan, Plenty);
        return ParityUiStaging.PlaceCompleted(match, building, at);
    }
}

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

/// <summary>Stages matches where Cyan plays the Cinderhoard, for the parity screenshot set (see <see cref="ParityShotStaging"/>).</summary>
internal static class CinderhoardStaging
{
    public const string BaseShot = "hud_cinderhoard_base";
    public const string FightShot = "hud_cinderhoard_fight";

    private static readonly DefinitionId _warrenHole = new("warren_hole");
    private static readonly DefinitionId _drillCave = new("drill_cave");
    private static readonly DefinitionId _meltingPit = new("melting_pit");
    private static readonly DefinitionId _emberShrine = new("ember_shrine");
    private static readonly DefinitionId _emberSpitter = new("ember_spitter");
    private static readonly DefinitionId _spearling = new("spearling");
    private static readonly DefinitionId _emberPriest = new("ember_priest");

    /// <summary>Enough for level 5 of the Hoard.</summary>
    private static GoodAmounts Treasure =>
        [new GoodAmount(StagedGoods.Wood, 60), new GoodAmount(StagedGoods.Ore, 50), new GoodAmount(StagedGoods.Crystal, 14), new GoodAmount(new DefinitionId("metal"), 12), new GoodAmount(new DefinitionId("embers"), 30)];

    public static bool IsCinderhoardShot(string shotId) => shotId is BaseShot or FightShot || VexarraStaging.IsVexarraShot(shotId) || SkitchStaging.IsSkitchShot(shotId);

    /// <summary>Has the next match scene pit the Cinderhoard, as Cyan, against the Clankers.</summary>
    public static void ChooseFactions() =>
        SceneRoutes.UseMatchSettings(MatchSettings.Default with { Factions = [new DefinitionId("cinderhoard"), new DefinitionId("clankers")] });

    /// <summary>Stages <paramref name="shotId"/> in <paramref name="arena"/> and returns the point to look at.</summary>
    public static Vector3 Stage(ArenaBuildResult arena, string shotId)
    {
        MatchController match = arena.MatchController;
        Vector3 hq = arena.PlayerHq.GlobalPosition;
        GoodAmounts plenty = [new GoodAmount(StagedGoods.Wood, 400), new GoodAmount(StagedGoods.Ore, 300)];
        MatchStaging.SetGoods(match, SideId.Cyan, plenty);
        ParityUiStaging.PlaceCompleted(match, _drillCave, hq + new Vector3(1.5f, 0f, 8.5f));
        ParityUiStaging.PlaceCompleted(match, _warrenHole, hq + new Vector3(7f, 0f, 0.5f));
        Building? shrine = ParityUiStaging.PlaceCompleted(match, _emberShrine, hq + new Vector3(8f, 0f, 6f));
        if (VexarraStaging.IsVexarraShot(shotId))
        {
            MatchStaging.SetGoods(match, SideId.Cyan, Treasure);
            return VexarraStaging.Stage(arena, shotId, hq);
        }

        if (shotId == FightShot)
        {
            return StageFight(arena, hq + new Vector3(9f, 0f, 13f));
        }

        if (SkitchStaging.IsSkitchShot(shotId))
        {
            return SkitchStaging.Stage(arena, shotId, hq, Treasure);
        }

        Unit[] workers = [.. match.GetUnits(SideId.Cyan)];
        ParityUiStaging.PlaceCompleted(match, _meltingPit, hq + new Vector3(-7f, 0f, 5f));
        match.SpawnUnit(SideId.Cyan, _spearling, hq + new Vector3(5f, 0f, 4f));
        match.SpawnUnit(SideId.Cyan, _spearling, hq + new Vector3(4f, 0f, 5f));
        match.SpawnUnit(SideId.Cyan, _emberPriest, hq + new Vector3(3f, 0f, 4.2f));
        MatchStaging.SetGoods(match, SideId.Cyan, Treasure);
        if (shrine != null)
        {
            arena.PlayerInput.IssueCrewOrderForLocalPlayer([workers[0], workers[1]], shrine);
            match.RunTicks(4 * TickRate.TicksPerSecond);
        }

        arena.PlayerInput.Selection.ReplaceWithUnits([workers[2], workers[3]]);
        return hq + new Vector3(3f, 0f, 4f);
    }

    /// <summary>Spearlings and Ember Priests hold an Ember Spitter against Combat robots, on a rich Hoard.</summary>
    private static Vector3 StageFight(ArenaBuildResult arena, Vector3 front)
    {
        MatchController match = arena.MatchController;
        ParityUiStaging.PlaceCompleted(match, _emberSpitter, front + new Vector3(-3f, 0f, 1f));
        MatchStaging.SetGoods(match, SideId.Cyan, Treasure);
        List<Unit> group = [];
        for (int i = 0; i < 4; i++)
        {
            group.Add(match.SpawnUnit(SideId.Cyan, _spearling, front + new Vector3(i * 1.2f, 0f, 3f)));
            Unit priest = match.SpawnUnit(SideId.Cyan, _emberPriest, front + new Vector3(i * 1.3f, 0f, 0f));
            MatchStaging.SetAmmo(priest, priest.MagazineCapacity);
            group.Add(priest);
            Unit enemy = match.SpawnUnit(SideId.Orange, UnitIds.CombatRobot, front + new Vector3(i * 1.4f, 0f, 8f));
            MatchStaging.SetAmmo(enemy, enemy.MagazineCapacity);
        }

        arena.PlayerInput.Selection.AddUnits(group);
        match.RunTicks(2 * TickRate.TicksPerSecond);
        return front + new Vector3(1f, 0f, 3f);
    }
}

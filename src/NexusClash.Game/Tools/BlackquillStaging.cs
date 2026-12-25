using System.Collections.Generic;
using System.Linq;
using Godot;
using NexusClash.App;
using NexusClash.Entities.Buildings;
using NexusClash.Entities.Units;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.World;

namespace NexusClash.Tools;

/// <summary>Stages matches where Cyan plays the Blackquill, for the parity screenshot set (see <see cref="ParityShotStaging"/>).</summary>
internal static class BlackquillStaging
{
    public const string BaseShot = "hud_blackquill_base";
    public const string RobberyShot = "hud_blackquill_robbery";

    private static readonly DefinitionId _nest = new("crows_nest");
    private static readonly DefinitionId _school = new("boarding_school");
    private static readonly DefinitionId _smithy = new("smithy");
    private static readonly DefinitionId _stall = new("fences_stall");
    private static readonly DefinitionId _tower = new("hook_tower");
    private static readonly DefinitionId _pilferer = new("pilferer");
    private static readonly DefinitionId _hookblade = new("hookblade");

    /// <summary>True when <paramref name="shotId"/> needs a match set up with <see cref="ChooseFactions"/>.</summary>
    public static bool IsBlackquillShot(string shotId) => shotId is BaseShot or RobberyShot || JackdawStaging.IsJackdawShot(shotId) || CorvinaStaging.IsCorvinaShot(shotId);

    /// <summary>Has the next match scene pit the Blackquill, as Cyan, against the Clankers.</summary>
    public static void ChooseFactions() =>
        SceneRoutes.UseMatchSettings(MatchSettings.Default with { Factions = [new DefinitionId("blackquill"), new DefinitionId("clankers")] });

    /// <summary>Stages <paramref name="shotId"/> in <paramref name="arena"/> and returns the point to look at.</summary>
    public static Vector3 Stage(ArenaBuildResult arena, string shotId)
    {
        MatchController match = arena.MatchController;
        Vector3 hq = arena.PlayerHq.GlobalPosition;
        GoodAmounts plenty =
        [
            new GoodAmount(StagedGoods.Wood, 240), new GoodAmount(StagedGoods.Ore, 160), new GoodAmount(StagedGoods.Crystal, 24),
            new GoodAmount(new DefinitionId("metal"), 36), new GoodAmount(new DefinitionId("shinies"), 42),
        ];
        MatchStaging.SetGoods(match, SideId.Cyan, plenty);
        MatchStaging.SetGoods(match, SideId.Orange, plenty);
        if (shotId == RobberyShot)
        {
            return StageRobbery(arena, hq + new Vector3(12f, 0f, 12f));
        }

        if (JackdawStaging.IsJackdawShot(shotId))
        {
            return JackdawStaging.Stage(arena, shotId, hq);
        }

        if (CorvinaStaging.IsCorvinaShot(shotId))
        {
            return CorvinaStaging.Stage(arena, shotId, hq, plenty);
        }

        ParityUiStaging.PlaceCompleted(match, _school, hq + new Vector3(1.5f, 0f, 8.5f));
        ParityUiStaging.PlaceCompleted(match, _nest, hq + new Vector3(7f, 0f, 0.5f));
        ParityUiStaging.PlaceCompleted(match, _smithy, hq + new Vector3(-7f, 0f, 5f));
        ParityUiStaging.PlaceCompleted(match, _tower, hq + new Vector3(6f, 0f, 9.5f));
        Building? stall = ParityUiStaging.PlaceCompleted(match, _stall, hq + new Vector3(8f, 0f, 5.5f));
        MatchStaging.SetGoods(match, SideId.Cyan, plenty);
        match.SpawnUnit(SideId.Cyan, _hookblade, hq + new Vector3(4.4f, 0f, 3.6f));
        match.SpawnUnit(SideId.Cyan, _pilferer, hq + new Vector3(3.2f, 0f, 4.4f));
        if (stall != null)
        {
            arena.PlayerInput.IssueCrewOrderForLocalPlayer([.. match.GetUnits(SideId.Cyan).Take(2)], stall);
            match.RunTicks(5 * TickRate.TicksPerSecond);
            arena.PlayerInput.Selection.SelectSingleBuilding(stall);
        }

        return hq + new Vector3(3f, 0f, 4f);
    }

    /// <summary>Pilferers rob a Metal Factory, one of them already on its way with a full sack, while Hookblades keep Combat robots off.</summary>
    private static Vector3 StageRobbery(ArenaBuildResult arena, Vector3 front)
    {
        MatchController match = arena.MatchController;
        EntityId factory = match.Simulation!.AddBuilding(SideId.Orange, BuildingIds.MetalFactory, match.OnGround(front).ToNumerics());
        match.RunTicks(1);
        List<Unit> thieves = [];
        for (int i = 0; i < 3; i++)
        {
            thieves.Add(match.SpawnUnit(SideId.Cyan, _pilferer, front + new Vector3(-4f - (i == 0 ? 0f : 5f), 0f, i * 1.4f)));
            match.SpawnUnit(SideId.Cyan, _hookblade, front + new Vector3(5f, 0f, (i * 1.4f) - 1f));
            Unit enemy = match.SpawnUnit(SideId.Orange, UnitIds.CombatRobot, front + new Vector3(10f, 0f, (i * 1.5f) - 1f));
            MatchStaging.SetAmmo(enemy, enemy.MagazineCapacity);
        }

        match.RunTicks(1);
        match.Submit(MatchOrder.ForUnits(MatchOrderKind.Steal, SideId.Cyan, [.. thieves.Select(thief => thief.Id)], factory));
        match.RunTicks(4 * TickRate.TicksPerSecond);
        arena.PlayerInput.Selection.AddUnits(thieves);
        return front;
    }
}

using System.Collections.Generic;
using System.Linq;
using Godot;
using NexusClash.App;
using NexusClash.Entities.Buildings;
using NexusClash.Entities.Units;
using NexusClash.Match;
using NexusClash.Player;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Orders;
using NexusClash.World;

namespace NexusClash.Tools;

/// <summary>Stages matches where Cyan plays the Snaggletooths, for the parity screenshot set (see <see cref="ParityShotStaging"/>).</summary>
internal static class SnaggletoothStaging
{
    public const string BaseShot = "hud_snaggletooth_base";
    public const string FightShot = "hud_snaggletooth_fight";

    private static readonly DefinitionId _hovel = new("hovel");
    private static readonly DefinitionId _fightPit = new("fight_pit");
    private static readonly DefinitionId _scrapWorkshop = new("scrap_workshop");
    private static readonly DefinitionId _rocketPost = new("rocket_post");
    private static readonly DefinitionId _stabber = new("stabber");
    private static readonly DefinitionId _boomer = new("boomer");

    /// <summary>True when <paramref name="shotId"/> needs a match set up with <see cref="ChooseFactions"/>.</summary>
    public static bool IsSnaggletoothShot(string shotId) => shotId is BaseShot or FightShot || GrizzikStaging.IsGrizzikShot(shotId) || FizzStaging.IsFizzShot(shotId);

    /// <summary>Has the next match scene pit the Snaggletooths, as Cyan, against the Clankers.</summary>
    public static void ChooseFactions() =>
        SceneRoutes.UseMatchSettings(MatchSettings.Default with { Factions = [new DefinitionId("snaggletooths"), new DefinitionId("clankers")] });

    /// <summary>Stages <paramref name="shotId"/> in <paramref name="arena"/> and returns the point to look at.</summary>
    public static Vector3 Stage(ArenaBuildResult arena, string shotId)
    {
        MatchController match = arena.MatchController;
        Vector3 hq = arena.PlayerHq.GlobalPosition;
        GoodAmounts plenty = [new GoodAmount(StagedGoods.Wood, 240), new GoodAmount(StagedGoods.Ore, 160), new GoodAmount(StagedGoods.Crystal, 40), new GoodAmount(new DefinitionId("scrap"), 120)];
        MatchStaging.SetGoods(match, SideId.Cyan, plenty);
        ParityUiStaging.PlaceCompleted(match, _fightPit, hq + new Vector3(1.5f, 0f, 8.5f));
        ParityUiStaging.PlaceCompleted(match, _hovel, hq + new Vector3(7f, 0f, 0.5f));
        Building? workshop = ParityUiStaging.PlaceCompleted(match, _scrapWorkshop, hq + new Vector3(8f, 0f, 6f));
        MatchStaging.SetGoods(match, SideId.Cyan, plenty);
        if (shotId == FightShot)
        {
            return StageFight(arena, hq + new Vector3(9f, 0f, 13f));
        }

        // A Combat robot fell near the base: one goblin carries its Scrap off while two crew the Cranked Workshop.
        MatchStaging.Destroy(match.SpawnUnit(SideId.Orange, UnitIds.CombatRobot, hq + new Vector3(4.5f, 0f, 4f)));
        IReadOnlyList<Unit> workers = match.GetUnits(SideId.Cyan);
        if (match.Simulation!.Piles.FirstOrDefault() is { } pile)
        {
            match.Submit(MatchOrder.ForUnits(MatchOrderKind.GatherPile, SideId.Cyan, [workers[0].Id], pile.Id));
        }

        if (workshop != null)
        {
            arena.PlayerInput.IssueCrewOrderForLocalPlayer([workers[1], workers[2]], workshop);
            match.RunTicks(6 * TickRate.TicksPerSecond);
            match.Submit(MatchOrder.SetCranked(SideId.Cyan, workshop.Id, true));
            match.RunTicks(2 * TickRate.TicksPerSecond);
            arena.PlayerInput.Selection.SelectSingleBuilding(workshop);
        }

        return hq + new Vector3(4f, 0f, 4f);
    }

    /// <summary>Stabbers and Boomers hold a Rocket Post against Combat robots, some of which lie in Piles of Scrap already.</summary>
    private static Vector3 StageFight(ArenaBuildResult arena, Vector3 front)
    {
        MatchController match = arena.MatchController;
        ParityUiStaging.PlaceCompleted(match, _rocketPost, front + new Vector3(-3f, 0f, 1f));
        List<Unit> group = [];
        for (int i = 0; i < 4; i++)
        {
            group.Add(match.SpawnUnit(SideId.Cyan, _stabber, front + new Vector3(i * 1.1f, 0f, 2f)));
            Unit boomer = match.SpawnUnit(SideId.Cyan, _boomer, front + new Vector3(i * 1.3f, 0f, 0f));
            MatchStaging.SetAmmo(boomer, boomer.MagazineCapacity);
            group.Add(boomer);
            Unit enemy = match.SpawnUnit(SideId.Orange, UnitIds.CombatRobot, front + new Vector3(i * 1.4f, 0f, 8f));
            MatchStaging.SetAmmo(enemy, enemy.MagazineCapacity);
        }

        arena.PlayerInput.Selection.AddUnits(group);
        match.RunTicks(2 * TickRate.TicksPerSecond);
        return front + new Vector3(1f, 0f, 3f);
    }
}

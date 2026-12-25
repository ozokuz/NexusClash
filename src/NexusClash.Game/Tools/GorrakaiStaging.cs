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
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Oaths;
using NexusClash.Simulation.Orders;
using NexusClash.Systems.Construction;
using NexusClash.World;

namespace NexusClash.Tools;

/// <summary>Stages matches where Cyan plays the Gorrakai, for the parity screenshot set (see <see cref="ParityShotStaging"/>).</summary>
internal static class GorrakaiStaging
{
    public const string BaseShot = "hud_gorrakai_base";
    public const string FightShot = "hud_gorrakai_fight";
    public const string FourSidesShot = "hud_gorrakai_four_sides";
    public const string LargeFourSidesShot = "hud_gorrakai_four_sides_150";

    private static readonly DefinitionId _gorrakai = new("gorrakai");
    private static readonly DefinitionId _hideTent = new("hide_tent");
    private static readonly DefinitionId _fightingRing = new("fighting_ring");
    private static readonly DefinitionId _forge = new("forge");
    private static readonly DefinitionId _mootStone = new("moot_stone");
    private static readonly DefinitionId _boulderTower = new("boulder_tower");
    private static readonly DefinitionId _cleaver = new("cleaver");
    private static readonly DefinitionId _drummer = new("drummer");
    private static readonly DefinitionId _eliteCleaver = new("elite_cleaver");
    private static readonly DefinitionId _eliteDrummer = new("elite_drummer");

    private static GoodAmounts Plenty =>
        [new GoodAmount(StagedGoods.Wood, 240), new GoodAmount(StagedGoods.Ore, 160), new GoodAmount(new DefinitionId("metal"), 20), new GoodAmount(new DefinitionId("glory"), 14)];

    public static bool IsGorrakaiShot(string shotId) => shotId is BaseShot or FightShot or FourSidesShot or LargeFourSidesShot || UrshaStaging.IsUrshaShot(shotId) || SkarnStaging.IsSkarnShot(shotId);

    public static float UiScaleOf(string shotId) => shotId == LargeFourSidesShot ? 1.5f : 1f;

    /// <summary>Has the next match scene pit the Gorrakai, as Cyan, against the Clankers, or four Sides of them against each other.</summary>
    public static void ChooseFactions(string shotId = BaseShot) => SceneRoutes.UseMatchSettings(shotId is FourSidesShot or LargeFourSidesShot
        ? MatchSettings.Default with { Format = MatchFormat.FreeForAllFour, Seats = MatchSeats.DefaultFor(MatchFormat.FreeForAllFour), Factions = [.. Enumerable.Repeat(_gorrakai, 4)] }
        : MatchSettings.Default with { Factions = [_gorrakai, new DefinitionId("clankers")] });

    /// <summary>Stages <paramref name="shotId"/> in <paramref name="arena"/> and returns the point to look at.</summary>
    public static Vector3 Stage(ArenaBuildResult arena, string shotId)
    {
        MatchController match = arena.MatchController;
        Vector3 hq = arena.PlayerHq.GlobalPosition;
        MatchStaging.SetGoods(match, SideId.Cyan, Plenty);
        ParityUiStaging.PlaceCompleted(match, _fightingRing, hq + new Vector3(1.5f, 0f, 8.5f));
        ParityUiStaging.PlaceCompleted(match, _hideTent, hq + new Vector3(7f, 0f, 0.5f));
        Building? stone = ParityUiStaging.PlaceCompleted(match, _mootStone, hq + new Vector3(7.5f, 0f, 5.5f));
        MatchStaging.SetGoods(match, SideId.Cyan, Plenty);
        match.RunTicks(1);
        if (UrshaStaging.IsUrshaShot(shotId))
        {
            return UrshaStaging.Stage(arena, shotId, hq);
        }

        if (SkarnStaging.IsSkarnShot(shotId))
        {
            return SkarnStaging.Stage(arena, shotId, hq);
        }

        switch (shotId)
        {
            case FightShot:
                return StageFight(arena, hq + new Vector3(9f, 0f, 13f));

            case FourSidesShot:
            case LargeFourSidesShot:
                StageOathsOfAll(match);
                return hq + new Vector3(3f, 0f, 3f);
        }

        // Two fighters become elites at the Stone while the player may still swear.
        ParityUiStaging.PlaceCompleted(match, _forge, hq + new Vector3(-7f, 0f, 5f));
        Unit cleaver = match.SpawnUnit(SideId.Cyan, _cleaver, hq + new Vector3(5f, 0f, 4f));
        match.SpawnUnit(SideId.Cyan, _drummer, hq + new Vector3(4f, 0f, 5f));
        match.SpawnUnit(SideId.Cyan, _eliteCleaver, hq + new Vector3(3f, 0f, 4.2f));
        match.SpawnUnit(SideId.Cyan, _eliteDrummer, hq + new Vector3(4.2f, 0f, 3f));
        if (stone != null)
        {
            arena.PlayerInput.IssueRetrainOrderForLocalPlayer([cleaver], stone, _eliteCleaver);
            match.RunTicks(4 * TickRate.TicksPerSecond);
            arena.PlayerInput.Selection.SelectSingleBuilding(stone);
        }

        return hq + new Vector3(3f, 0f, 4f);
    }

    /// <summary>Cleavers and elites with their Drummers and a Boulder Tower fight Combat robots, with an Oath sworn.</summary>
    private static Vector3 StageFight(ArenaBuildResult arena, Vector3 front)
    {
        MatchController match = arena.MatchController;
        ParityUiStaging.PlaceCompleted(match, _boulderTower, front + new Vector3(-3f, 0f, 1f));
        Swear(match, SideId.Cyan);
        List<Unit> group = [];
        for (int i = 0; i < 4; i++)
        {
            group.Add(match.SpawnUnit(SideId.Cyan, i % 2 == 0 ? _cleaver : _eliteCleaver, front + new Vector3(i * 1.3f, 0f, 3f)));
            Unit enemy = match.SpawnUnit(SideId.Orange, UnitIds.CombatRobot, front + new Vector3(i * 1.4f, 0f, 8f));
            MatchStaging.SetAmmo(enemy, enemy.MagazineCapacity);
        }

        group.Add(match.SpawnUnit(SideId.Cyan, _drummer, front + new Vector3(1f, 0f, 0.5f)));
        group.Add(match.SpawnUnit(SideId.Cyan, _eliteDrummer, front + new Vector3(3f, 0f, 0.5f)));
        arena.PlayerInput.Selection.AddUnits(group);
        match.RunTicks(2 * TickRate.TicksPerSecond);
        return front + new Vector3(1f, 0f, 3f);
    }

    /// <summary>Every Side has a Moot Stone and has sworn an Oath.</summary>
    private static void StageOathsOfAll(MatchController match)
    {
        foreach (SideId side in match.Sides.Where(side => side != SideId.Cyan))
        {
            MatchStaging.SetGoods(match, side, Plenty);
            Vector3 hq = match.GetHq(side)!.GlobalPosition;
            for (int step = 0; step < 24 && !match.GetBuildings(side).Any(building => building.Type == _mootStone); step++)
            {
                float angle = step * Mathf.Tau / 12f;
                EntityId placed = EntityId.None;
                Vector3 spot = hq + (new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * (8f + (step / 12 * 2f)));
                BuildingPlacementService.TryPlaceBuilding(side, side, _mootStone, spot, out _, match, outcome => placed = outcome.Created);
                match.RunTicks(1);
                if (!placed.IsNone)
                {
                    MatchStaging.FinishConstruction(match, placed);
                }
            }
        }

        match.RunTicks(1);
        foreach (SideId side in match.Sides)
        {
            Swear(match, side);
        }
    }

    /// <summary>Has <paramref name="side"/> swear to hold ground if it is offered that, which has most to show, or else its first offer.</summary>
    internal static void Swear(MatchController match, SideId side)
    {
        if (match.Simulation?.OathsOf(side) is SideOaths { Offers.Count: > 0 } oaths)
        {
            DefinitionId ground = new("hold_the_ground");
            match.Submit(MatchOrder.Choose(side, oaths.Offers.Contains(ground) ? ground : oaths.Offers[0]));
            match.RunTicks(1);
        }
    }
}

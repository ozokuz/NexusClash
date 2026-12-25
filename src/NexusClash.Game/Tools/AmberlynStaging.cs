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
using NexusClash.Simulation.Orders;
using NexusClash.World;

namespace NexusClash.Tools;

/// <summary>Stages Queen Amberlyn IV at work for the parity screenshot set, in a match of <see cref="CombholdStaging"/>.</summary>
internal static class AmberlynStaging
{
    private const string ShotPrefix = "hud_combhold_amberlyn_";

    public const string FightShot = ShotPrefix + "fight";
    public const string AimShot = ShotPrefix + "aim";
    public const string DecreeShot = ShotPrefix + "decree";
    public const string HomeShot = ShotPrefix + "home";

    public static bool IsAmberlynShot(string shotId) => shotId.StartsWith(ShotPrefix);

    /// <summary>Stages <paramref name="shotId"/> on the base <see cref="CombholdStaging"/> made round <paramref name="hq"/> with its <paramref name="yard"/>, with <paramref name="plenty"/> in store, and returns the point to look at.</summary>
    public static Vector3 Stage(ArenaBuildResult arena, string shotId, Vector3 hq, Building yard, GoodAmounts plenty)
    {
        MatchController match = arena.MatchController;
        HumanPlayerInput input = arena.PlayerInput;
        MatchStaging.SetGoods(match, SideId.Cyan, StagedGoods.Of(100, 100, 50, 50, 0));
        Building? home = ParityUiStaging.PlaceCompleted(match, new DefinitionId("queen_cell"), hq + new Vector3(-7f, 0f, 5f));
        match.RunTicks(2);
        Unit? hero = match.GetUnits(SideId.Cyan).FirstOrDefault(unit => unit.Definition is { IsHero: true });
        if (hero == null || home == null)
        {
            GD.PushError($"No Hero came for {shotId}.");
            return hq;
        }

        MatchStaging.SetGoods(match, SideId.Cyan, plenty);
        if (shotId is HomeShot)
        {
            input.Selection.SelectSingleBuilding(home);
            match.RunTicks(2);
            return hq + new Vector3(-3f, 0f, 4f);
        }

        if (shotId is DecreeShot)
        {
            MatchStaging.WalkUnit(hero, hq + new Vector3(0.5f, 0f, 5f));
            Cast(match, hero, AbilitySlot.Support, yard.Id);
            input.Selection.SelectSingleBuilding(yard);
            match.RunTicks(TickRate.TicksPerSecond / 2);
            return hq + new Vector3(3f, 0f, 4f);
        }

        Vector3 front = hq + new Vector3(9f, 0f, 13f);
        MatchStaging.WalkUnit(hero, front);
        Unit stinger = match.SpawnUnit(SideId.Cyan, new DefinitionId("stinger"), front + new Vector3(-1.6f, 0f, 0f));
        match.SpawnUnit(SideId.Cyan, new DefinitionId("stinger"), front + new Vector3(-3f, 0f, 0f));
        match.SpawnUnit(SideId.Cyan, new DefinitionId("drone_guard"), front + new Vector3(1.6f, 0f, 0f));
        Unit enemy = match.SpawnUnit(SideId.Orange, UnitIds.CombatRobot, front + new Vector3(1f, 0f, 6f));
        input.Selection.SelectSingleUnit(hero);
        match.RunTicks(1);
        if (shotId is AimShot)
        {
            input.UseAbility(AbilitySlot.FirstCombat);
            return front + new Vector3(0f, 0f, 2f);
        }

        Cast(match, hero, AbilitySlot.FirstCombat, stinger.Id);
        Cast(match, hero, AbilitySlot.SecondCombat, enemy.Id);
        match.RunTicks(TickRate.TicksPerSecond / 2);
        return front + new Vector3(0f, 0f, 2f);
    }

    private static void Cast(MatchController match, Unit hero, AbilitySlot slot, EntityId target)
    {
        match.Submit(MatchOrder.CastAbility(SideId.Cyan, hero.Id, slot, target: target));
        match.RunTicks(1);
    }
}

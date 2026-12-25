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

/// <summary>Stages Sir Bumble of the Wax Gate at work for the parity screenshot set, in a match of <see cref="CombholdStaging"/>.</summary>
internal static class BumbleStaging
{
    private const string ShotPrefix = "hud_combhold_bumble_";

    public const string AimShot = ShotPrefix + "aim";
    public const string LanceShot = ShotPrefix + "lance";
    public const string GateShot = ShotPrefix + "gate";
    public const string HomeShot = ShotPrefix + "home";

    private static readonly DefinitionId _droneGuard = new("drone_guard");

    public static bool IsBumbleShot(string shotId) => shotId.StartsWith(ShotPrefix);

    /// <summary>Stages <paramref name="shotId"/> near <paramref name="hq"/>, with <paramref name="goods"/> in store, and returns the point to look at.</summary>
    public static Vector3 Stage(ArenaBuildResult arena, string shotId, Vector3 hq, GoodAmounts goods)
    {
        MatchController match = arena.MatchController;
        HumanPlayerInput input = arena.PlayerInput;
        MatchStaging.SetGoods(match, SideId.Cyan, StagedGoods.Of(100, 100, 50, 50, 0));
        Building? home = ParityUiStaging.PlaceCompleted(match, new DefinitionId("wax_gate"), hq + new Vector3(-7f, 0f, 5f));
        match.RunTicks(2);
        Unit? hero = match.GetUnits(SideId.Cyan).FirstOrDefault(unit => unit.Definition is { IsHero: true });
        if (hero == null || home == null)
        {
            GD.PushError($"No Hero came for {shotId}.");
            return hq;
        }

        MatchStaging.SetGoods(match, SideId.Cyan, goods);
        if (shotId is HomeShot)
        {
            // By now his plate is ready.
            match.RunTicks(7 * TickRate.TicksPerSecond);
            input.Selection.SelectSingleBuilding(home);
            match.RunTicks(2);
            return hq + new Vector3(-3f, 0f, 4f);
        }

        Vector3 front = hq + new Vector3(9f, 0f, 13f);
        MatchStaging.WalkUnit(hero, front);
        match.SpawnUnit(SideId.Cyan, _droneGuard, front + new Vector3(-2f, 0f, -1f));
        match.SpawnUnit(SideId.Cyan, _droneGuard, front + new Vector3(2f, 0f, -1f));
        input.Selection.SelectSingleUnit(hero);
        float distance = shotId is GateShot ? 3.5f : 7.5f;
        Unit[] enemies = [.. Enumerable.Range(0, 4).Select(i => match.SpawnUnit(SideId.Orange, i % 2 == 0 ? _droneGuard : UnitIds.CombatRobot, front + new Vector3((i * 1.5f) - 2.2f, 0f, distance)))];
        foreach (Unit enemy in enemies)
        {
            MatchStaging.SetAmmo(enemy, enemy.MagazineCapacity);
        }

        match.RunTicks(1);
        switch (shotId)
        {
            case AimShot:
                input.UseAbility(AbilitySlot.FirstCombat);
                break;
            case LanceShot:
                match.Submit(MatchOrder.CastAbility(SideId.Cyan, hero.Id, AbilitySlot.FirstCombat, target: enemies[1].Id));
                match.RunTicks(TickRate.TicksPerSecond / 2);
                break;
            case GateShot:
                input.UseAbility(AbilitySlot.SecondCombat);
                match.RunTicks(TickRate.TicksPerSecond);
                break;
        }

        return front + new Vector3(0f, 0f, 2f);
    }
}

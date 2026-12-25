using System.Linq;
using Godot;
using NexusClash.App;
using NexusClash.Entities.Buildings;
using NexusClash.Entities.Deposits;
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

/// <summary>Stages Vexarra, the Waking Dream at work for the parity screenshot set, in a match of <see cref="CinderhoardStaging"/>.</summary>
internal static class VexarraStaging
{
    private const string ShotPrefix = "hud_cinderhoard_vexarra_";

    public const string FireShot = ShotPrefix + "fire";
    public const string AimShot = ShotPrefix + "aim";
    public const string FlightShot = ShotPrefix + "flight";
    public const string NoseShot = ShotPrefix + "nose";
    public const string AirliftShot = ShotPrefix + "airlift";

    public static bool IsVexarraShot(string shotId) => shotId.StartsWith(ShotPrefix);

    /// <summary>Stages <paramref name="shotId"/> on the base <see cref="CinderhoardStaging"/> made round <paramref name="hq"/>, with <paramref name="treasure"/> in store, and returns the point to look at.</summary>
    public static Vector3 Stage(ArenaBuildResult arena, string shotId, Vector3 hq, GoodAmounts treasure)
    {
        MatchController match = arena.MatchController;
        HumanPlayerInput input = arena.PlayerInput;
        MatchStaging.SetGoods(match, SideId.Cyan, StagedGoods.Of(100, 100, 50, 50, 0));
        Building? home = ParityUiStaging.PlaceCompleted(match, new DefinitionId("volcano_nest"), hq + new Vector3(-7f, 0f, 5f));
        match.RunTicks(2);
        Unit? hero = match.GetUnits(SideId.Cyan).FirstOrDefault(unit => unit.Definition is { IsHero: true });
        if (hero == null || home == null)
        {
            GD.PushError($"No Hero came for {shotId}.");
            return hq;
        }

        MatchStaging.SetGoods(match, SideId.Cyan, treasure);
        Vector3 front = hq + new Vector3(9f, 0f, 12f);
        MatchStaging.WalkUnit(hero, front);
        if (shotId is FireShot or AimShot or FlightShot)
        {
            for (int i = 0; i < 4; i++)
            {
                Unit enemy = match.SpawnUnit(SideId.Orange, UnitIds.CombatRobot, front + new Vector3((i % 2) * 0.8f, 0f, 4f + (i * 1.1f)));
                MatchStaging.SetAmmo(enemy, enemy.MagazineCapacity);
            }
        }

        match.RunTicks(1);
        input.Selection.SelectSingleUnit(hero);
        switch (shotId)
        {
            case AimShot:
                input.UseAbility(AbilitySlot.FirstCombat);
                break;
            case FireShot:
                input.UseAbility(AbilitySlot.FirstCombat);
                input.ConfirmAim(null, front + new Vector3(0f, 0f, 6f), Vector2.Zero);
                match.RunTicks(TickRate.TicksPerSecond);
                break;
            case FlightShot:
                input.UseAbility(AbilitySlot.SecondCombat);
                input.ConfirmAim(null, front + new Vector3(2f, 0f, 11f), Vector2.Zero);
                match.RunTicks(1);
                break;
            case NoseShot:
                StageDelivery(match, SideId.Orange, front + new Vector3(3f, 0f, 7f));
                break;
            case AirliftShot when match.Deposits.OrderBy(deposit => deposit.GlobalPosition.DistanceTo(hq)).FirstOrDefault() is Deposit deposit:
                input.UseAbility(AbilitySlot.Support);
                input.ConfirmAim(deposit, deposit.GlobalPosition, Vector2.Zero);
                match.RunTicks(TickRate.TicksPerSecond);
                input.Selection.SelectSingleBuilding(home);
                match.RunTicks(1);
                return hq + new Vector3(-3f, 0f, 4f);
        }

        return front + new Vector3(0f, 0f, 3f);
    }

    /// <summary>Has a Worker of the Clankers of <paramref name="side"/> bring Ore to a Station of theirs at <paramref name="place"/>, and runs the match until a Hero smelled it.</summary>
    public static void StageDelivery(MatchController match, SideId side, Vector3 place)
    {
        EntityId station = match.Simulation!.AddBuilding(side, BuildingIds.OreStation, match.OnGround(place).ToNumerics());
        Unit worker = match.SpawnUnit(side, UnitIds.Worker, place + new Vector3(0f, 0f, 3f));
        MatchStaging.SetCargo(worker, StagedGoods.Ore, 5);
        match.Submit(MatchOrder.ForUnits(MatchOrderKind.DeliverCargo, side, [worker.Id], station));
        match.RunTicks(11 * TickRate.TicksPerSecond);
    }
}

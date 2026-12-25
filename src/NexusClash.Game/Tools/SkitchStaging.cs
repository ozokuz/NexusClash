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

/// <summary>Stages Skitch the Taxman at work for the parity screenshot set, in a match of <see cref="CinderhoardStaging"/>.</summary>
internal static class SkitchStaging
{
    private const string ShotPrefix = "hud_cinderhoard_skitch_";

    public const string TrapShot = ShotPrefix + "trap";
    public const string ChoiceShot = ShotPrefix + "choice";
    public const string ArmourShot = ShotPrefix + "armour";
    public const string HomeShot = ShotPrefix + "home";

    private static readonly DefinitionId _spearling = new("spearling");

    public static bool IsSkitchShot(string shotId) => shotId.StartsWith(ShotPrefix);

    /// <summary>Stages <paramref name="shotId"/> on the base <see cref="CinderhoardStaging"/> made round <paramref name="hq"/>, with <paramref name="treasure"/> in store, and returns the point to look at.</summary>
    public static Vector3 Stage(ArenaBuildResult arena, string shotId, Vector3 hq, GoodAmounts treasure)
    {
        MatchController match = arena.MatchController;
        HumanPlayerInput input = arena.PlayerInput;
        MatchStaging.SetGoods(match, SideId.Cyan, StagedGoods.Of(100, 100, 50, 50, 0));
        Building? home = ParityUiStaging.PlaceCompleted(match, new DefinitionId("tax_vault"), hq + new Vector3(-7f, 0f, 5f));
        match.RunTicks(2);
        Unit? hero = match.GetUnits(SideId.Cyan).FirstOrDefault(unit => unit.Definition is { IsHero: true });
        if (hero == null || home == null)
        {
            GD.PushError($"No Hero came for {shotId}.");
            return hq;
        }

        MatchStaging.SetGoods(match, SideId.Cyan, treasure);
        if (shotId is HomeShot)
        {
            input.Selection.SelectSingleBuilding(home);
            match.RunTicks(2);
            return hq + new Vector3(-3f, 0f, 4f);
        }

        Vector3 front = hq + new Vector3(9f, 0f, 13f);
        MatchStaging.WalkUnit(hero, front);
        for (int i = 0; i < 3; i++)
        {
            match.SpawnUnit(SideId.Cyan, _spearling, front + new Vector3((i * 1.6f) - 1.6f, 0f, -1.5f));
        }

        input.Selection.SelectSingleUnit(hero);
        match.RunTicks(1);
        if (shotId is TrapShot)
        {
            // One is ready, the other still arms.
            LayTrap(match, hero, front + new Vector3(1.5f, 0f, 4f));
            match.RunTicks(13 * TickRate.TicksPerSecond);
            LayTrap(match, hero, front + new Vector3(4.5f, 0f, 2.5f));
            match.RunTicks(TickRate.TicksPerSecond / 2);
            return front + new Vector3(0f, 0f, 2f);
        }

        Unit enemy = match.SpawnUnit(SideId.Orange, _spearling, front + new Vector3(0f, 0f, 1.3f));
        match.RunTicks(TickRate.TicksPerSecond * 2);
        input.UseAbility(AbilitySlot.SecondCombat);
        if (shotId is ArmourShot)
        {
            input.Choose(1);
            match.RunTicks(TickRate.TicksPerSecond / 3);
        }

        return enemy.GlobalPosition;
    }

    private static void LayTrap(MatchController match, Unit hero, Vector3 at) =>
        match.Submit(MatchOrder.CastAbility(SideId.Cyan, hero.Id, AbilitySlot.FirstCombat, at.ToNumerics()));
}

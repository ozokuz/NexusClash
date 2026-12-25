using System.Linq;
using Godot;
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

/// <summary>Stages Madam Corvina at work for the parity screenshot set, in a match of <see cref="BlackquillStaging"/>.</summary>
internal static class CorvinaStaging
{
    private const string ShotPrefix = "hud_blackquill_corvina_";

    public const string KnivesAimShot = ShotPrefix + "aim";
    public const string FightShot = ShotPrefix + "fight";
    public const string SpyShot = ShotPrefix + "spy";
    public const string FactoryShot = ShotPrefix + "factory";
    public const string VictimShot = ShotPrefix + "victim";
    public const string HomeShot = ShotPrefix + "home";

    public static bool IsCorvinaShot(string shotId) => shotId.StartsWith(ShotPrefix);

    /// <summary>Stages <paramref name="shotId"/> near the HQ at <paramref name="hq"/>, with <paramref name="plenty"/> in store, and returns the point to look at.</summary>
    public static Vector3 Stage(ArenaBuildResult arena, string shotId, Vector3 hq, GoodAmounts plenty)
    {
        MatchController match = arena.MatchController;
        HumanPlayerInput input = arena.PlayerInput;
        Building? home = ParityUiStaging.PlaceCompleted(match, new DefinitionId("back_room"), hq + new Vector3(-7f, 0f, 5f));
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

        Vector3 front = hq + new Vector3(9f, 0f, 13f);
        MatchStaging.WalkUnit(hero, front);
        return shotId switch
        {
            VictimShot => StageVictim(match, hero, front),
            SpyShot or FactoryShot => StageSpying(match, input, hero, front, shotId is FactoryShot),
            _ => StageFight(match, input, hero, front, shotId is KnivesAimShot),
        };
    }

    private static Vector3 StageFight(MatchController match, HumanPlayerInput input, Unit hero, Vector3 front, bool isAiming)
    {
        foreach ((float x, float z) in new[] { (0.4f, 2.2f), (-1.4f, 4.6f), (1.5f, 5.2f) })
        {
            match.SpawnUnit(SideId.Orange, UnitIds.CombatRobot, front + new Vector3(x, 0f, z));
        }

        input.Selection.SelectSingleUnit(hero);
        match.RunTicks(1);
        if (isAiming)
        {
            input.UseAbility(AbilitySlot.FirstCombat);
            return front + new Vector3(0f, 0f, 2f);
        }

        Cast(match, hero, AbilitySlot.SecondCombat, front + new Vector3(0f, 0f, 5f));
        match.RunTicks(TickRate.TicksPerSecond / 2);
        Cast(match, hero, AbilitySlot.FirstCombat, front + new Vector3(0f, 0f, 5f));
        return front + new Vector3(0f, 0f, 2f);
    }

    private static Vector3 StageSpying(MatchController match, HumanPlayerInput input, Unit hero, Vector3 front, bool showsFactory)
    {
        EntityId factory = match.Simulation!.AddBuilding(SideId.Orange, BuildingIds.MetalFactory, match.OnGround(front + new Vector3(0f, 0f, 6f)).ToNumerics());
        match.RunTicks(1);
        Cast(match, hero, AbilitySlot.Support, default, factory);
        match.RunTicks(TickRate.TicksPerSecond);
        if (showsFactory && match.TryGetBuilding(factory, out Building? spoiled))
        {
            input.Selection.SelectSingleBuilding(spoiled);
        }
        else
        {
            input.Selection.SelectSingleUnit(hero);
        }

        return front + new Vector3(0f, 0f, 3f);
    }

    /// <summary>The player's own Metal Factory made a batch an enemy Corvina had spoiled.</summary>
    private static Vector3 StageVictim(MatchController match, Unit hero, Vector3 front)
    {
        EntityId factory = match.Simulation!.AddBuilding(SideId.Cyan, BuildingIds.MetalFactory, match.OnGround(front + new Vector3(0f, 0f, 6f)).ToNumerics());
        Unit rival = match.SpawnUnit(SideId.Orange, hero.Definition!.DefinitionId, front + new Vector3(3f, 0f, 3f));
        match.RunTicks(1);
        match.Simulation.Submit(SideId.Orange, MatchOrder.CastAbility(SideId.Orange, rival.Id, AbilitySlot.Support, default, factory));
        for (int tick = 0; tick < 30 * TickRate.TicksPerSecond && !match.LastTick!.Events.OfType<BatchSpoiled>().Any(); tick++)
        {
            match.RunTicks(1);
        }

        return front + new Vector3(0f, 0f, 3f);
    }

    private static void Cast(MatchController match, Unit hero, AbilitySlot slot, Vector3 point, EntityId target = default)
    {
        match.Submit(MatchOrder.CastAbility(SideId.Cyan, hero.Id, slot, point.ToNumerics(), target));
        match.RunTicks(1);
    }
}

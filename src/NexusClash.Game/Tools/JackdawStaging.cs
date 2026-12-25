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
using NexusClash.Simulation.Matches;
using NexusClash.World;

namespace NexusClash.Tools;

/// <summary>Stages Captain Jackdaw Finch at work for the parity screenshot set, in a match of <see cref="BlackquillStaging"/>.</summary>
internal static class JackdawStaging
{
    private const string ShotPrefix = "hud_blackquill_jackdaw_";

    public const string AimShot = ShotPrefix + "aim";
    public const string SwingShot = ShotPrefix + "swing";
    public const string FlurryShot = ShotPrefix + "flurry";
    public const string TakingApartShot = ShotPrefix + "taking_apart";
    public const string BrokenShot = ShotPrefix + "broken";
    public const string HomeShot = ShotPrefix + "home";

    public static bool IsJackdawShot(string shotId) => shotId.StartsWith(ShotPrefix);

    /// <summary>Stages <paramref name="shotId"/> round <paramref name="hq"/>, and returns the point to look at.</summary>
    public static Vector3 Stage(ArenaBuildResult arena, string shotId, Vector3 hq)
    {
        MatchController match = arena.MatchController;
        HumanPlayerInput input = arena.PlayerInput;
        Building? home = ParityUiStaging.PlaceCompleted(match, new DefinitionId("wrecked_prow"), hq + new Vector3(-7f, 0f, 5f));
        match.RunTicks(2);
        Unit? hero = match.GetUnits(SideId.Cyan).FirstOrDefault(unit => unit.Definition is { IsHero: true });
        if (hero == null || home == null)
        {
            GD.PushError($"No Hero came for {shotId}.");
            return hq;
        }

        if (shotId == HomeShot)
        {
            match.RunTicks(6 * TickRate.TicksPerSecond);
            input.Selection.SelectSingleBuilding(home);
            match.RunTicks(1);
            return home.GlobalPosition + new Vector3(3f, 0f, 1f);
        }

        Vector3 front = hq + new Vector3(9f, 0f, 12f);
        MatchStaging.WalkUnit(hero, front);
        Building factory = StageFactory(match, front + new Vector3(0f, 0f, shotId is AimShot or SwingShot ? 9f : 4f));
        if (shotId is AimShot or SwingShot or FlurryShot)
        {
            StageEnemies(match, front, shotId == FlurryShot ? 1.4f : 3f);
        }

        input.Selection.SelectSingleUnit(hero);
        match.RunTicks(1);
        Vector3 edge = factory.GetClosestEdgePoint(hero.GlobalPosition);
        switch (shotId)
        {
            case AimShot:
                input.UseAbility(AbilitySlot.FirstCombat);
                break;
            case SwingShot:
                input.UseAbility(AbilitySlot.FirstCombat);
                input.ConfirmAim(null, edge, Vector2.Zero);
                match.RunTicks(1);
                break;
            case FlurryShot:
                input.UseAbility(AbilitySlot.SecondCombat);
                match.RunTicks(2);
                break;
            case TakingApartShot:
                input.UseAbility(AbilitySlot.Support);
                input.ConfirmAim(factory, edge, Vector2.Zero);
                match.RunTicks(3 * TickRate.TicksPerSecond);
                break;
            case BrokenShot:
                input.UseAbility(AbilitySlot.Support);
                input.ConfirmAim(factory, edge, Vector2.Zero);
                match.RunTicks(6 * TickRate.TicksPerSecond);
                input.Selection.SelectSingleBuilding(factory);
                match.RunTicks(1);
                break;
        }

        return front + new Vector3(0f, 0f, 3f);
    }

    /// <summary>A finished Metal Factory of Orange's at <paramref name="place"/>.</summary>
    private static Building StageFactory(MatchController match, Vector3 place)
    {
        EntityId id = match.Simulation!.AddBuilding(SideId.Orange, BuildingIds.MetalFactory, match.OnGround(place).ToNumerics());
        match.RunTicks(1);
        return match.GetBuildings(SideId.Orange).Single(building => building.Id == id);
    }

    private static void StageEnemies(MatchController match, Vector3 front, float distance)
    {
        foreach (Vector3 offset in (IEnumerable<Vector3>)[new(-0.7f, 0f, distance), new(0.7f, 0f, distance), new(0.2f, 0f, distance + 1.2f)])
        {
            Unit enemy = match.SpawnUnit(SideId.Orange, UnitIds.CombatRobot, front + offset);
            MatchStaging.SetAmmo(enemy, enemy.MagazineCapacity);
        }
    }
}

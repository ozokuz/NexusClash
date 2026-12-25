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

/// <summary>Stages Warmother Ursha at work for the parity screenshot set, in a match of <see cref="GorrakaiStaging"/>.</summary>
internal static class UrshaStaging
{
    private const string ShotPrefix = "hud_gorrakai_ursha_";

    public const string ChallengeAimShot = ShotPrefix + "challenge_aim";
    public const string DuelShot = ShotPrefix + "duel";
    public const string OathShot = ShotPrefix + "oath";
    public const string HallShot = ShotPrefix + "hall";

    public static bool IsUrshaShot(string shotId) => shotId.StartsWith(ShotPrefix);

    /// <summary>Stages <paramref name="shotId"/> on the base <see cref="GorrakaiStaging"/> made round <paramref name="hq"/>, and returns the point to look at.</summary>
    public static Vector3 Stage(ArenaBuildResult arena, string shotId, Vector3 hq)
    {
        MatchController match = arena.MatchController;
        HumanPlayerInput input = arena.PlayerInput;
        Building? hall = ParityUiStaging.PlaceCompleted(match, new DefinitionId("tusk_hall"), hq + new Vector3(-7f, 0f, 5f));
        match.RunTicks(2);
        Unit? hero = match.GetUnits(SideId.Cyan).FirstOrDefault(unit => unit.Definition is { IsHero: true });
        if (hero == null || hall == null)
        {
            GD.PushError($"No Hero came for {shotId}.");
            return hq;
        }

        if (shotId is HallShot)
        {
            input.Selection.SelectSingleBuilding(hall);
            match.RunTicks(2);
            return hq + new Vector3(-3f, 0f, 4f);
        }

        Vector3 front = hq + new Vector3(9f, 0f, 12f);
        MatchStaging.WalkUnit(hero, front);
        if (shotId is OathShot)
        {
            GorrakaiStaging.Swear(match, SideId.Cyan);
            input.Selection.SelectSingleUnit(hero);
            input.UseAbility(AbilitySlot.Support);
            return front;
        }

        var enemies = new Unit[3];
        for (int i = 0; i < enemies.Length; i++)
        {
            match.SpawnUnit(SideId.Cyan, new DefinitionId(i == 0 ? "drummer" : "cleaver"), front + new Vector3((i * 1.6f) - 1.6f, 0f, -1.5f));
            enemies[i] = match.SpawnUnit(SideId.Orange, UnitIds.CombatRobot, front + new Vector3((i * 1.6f) - 1.6f, 0f, 5f));
            MatchStaging.SetAmmo(enemies[i], enemies[i].MagazineCapacity);
        }

        match.RunTicks(1);
        input.Selection.SelectSingleUnit(hero);
        input.UseAbility(AbilitySlot.FirstCombat);
        if (shotId is DuelShot)
        {
            input.ConfirmAim(enemies[1], Vector3.Zero, Vector2.Zero);
            input.UseAbility(AbilitySlot.SecondCombat);
            match.RunTicks(TickRate.TicksPerSecond);
        }

        return front + new Vector3(0f, 0f, 2f);
    }
}

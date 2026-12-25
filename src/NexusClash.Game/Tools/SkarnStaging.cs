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

/// <summary>Stages Skarn One-Drum at work for the parity screenshot set, in a match of <see cref="GorrakaiStaging"/>.</summary>
internal static class SkarnStaging
{
    private const string ShotPrefix = "hud_gorrakai_skarn_";

    public const string DrumShot = ShotPrefix + "drum";
    public const string BreakShot = ShotPrefix + "break";
    public const string MootShot = ShotPrefix + "moot";
    public const string HomeShot = ShotPrefix + "home";

    public static bool IsSkarnShot(string shotId) => shotId.StartsWith(ShotPrefix);

    /// <summary>Stages <paramref name="shotId"/> on the base <see cref="GorrakaiStaging"/> made round <paramref name="hq"/>, and returns the point to look at.</summary>
    public static Vector3 Stage(ArenaBuildResult arena, string shotId, Vector3 hq)
    {
        MatchController match = arena.MatchController;
        HumanPlayerInput input = arena.PlayerInput;
        Building? home = ParityUiStaging.PlaceCompleted(match, new DefinitionId("great_drum"), hq + new Vector3(-7f, 0f, 5f));
        match.RunTicks(2);
        Unit? hero = match.GetUnits(SideId.Cyan).FirstOrDefault(unit => unit.Definition is { IsHero: true });
        if (hero == null || home == null)
        {
            GD.PushError($"No Hero came for {shotId}.");
            return hq;
        }

        if (shotId is HomeShot)
        {
            input.Selection.SelectSingleBuilding(home);
            match.RunTicks(2);
            return hq + new Vector3(-3f, 0f, 4f);
        }

        Vector3 front = hq + new Vector3(9f, 0f, 12f);
        MatchStaging.WalkUnit(hero, front);
        bool isFight = shotId is DrumShot or BreakShot;
        for (int i = 0; i < 4; i++)
        {
            Vector3 beside = isFight ? new Vector3((i * 1.6f) - 2.4f, 0f, 2.5f) : new Vector3((i * 2.5f) - 9f, 0f, -5f);
            match.SpawnUnit(SideId.Cyan, new DefinitionId(i == 0 ? "drummer" : "cleaver"), front + beside);
            if (isFight)
            {
                Unit enemy = match.SpawnUnit(SideId.Orange, UnitIds.CombatRobot, front + new Vector3((i * 1.6f) - 2.4f, 0f, 4f));
                MatchStaging.SetAmmo(enemy, enemy.MagazineCapacity);
            }
        }

        match.RunTicks(1);
        input.Selection.SelectSingleUnit(hero);
        input.UseAbility(shotId is MootShot ? AbilitySlot.Support : AbilitySlot.FirstCombat);
        match.RunTicks(shotId is MootShot ? 2 * TickRate.TicksPerSecond : TickRate.TicksPerSecond);
        if (shotId is BreakShot)
        {
            input.UseAbility(AbilitySlot.SecondCombat);
            match.RunTicks(TickRate.TicksPerSecond / 2);
        }

        return front + new Vector3(0f, 0f, 2f);
    }
}

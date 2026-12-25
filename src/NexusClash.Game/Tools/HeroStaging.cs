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
using NexusClash.World;

namespace NexusClash.Tools;

/// <summary>Stages each Hero at work, with its abilities in use, for the parity screenshot set (see <see cref="ParityShotStaging"/>).</summary>
internal static class HeroStaging
{
    private const string ShotPrefix = "hud_hero_";

    public const string ForemanShot = ShotPrefix + "foreman_01";
    public const string BulwarkShot = ShotPrefix + "bulwark";
    public const string MarenShot = ShotPrefix + "maren_vale";
    public const string YsoldeShot = ShotPrefix + "ysolde_tarn";
    public const string AimShot = ShotPrefix + "aim";
    public const string HealShot = ShotPrefix + "heal";
    public const string ReviveShot = ShotPrefix + "revive";

    private static readonly DefinitionId _guard = new("guard");
    private static readonly DefinitionId _humanWorker = new("human_worker");

    public static bool IsHeroShot(string shotId) => shotId.StartsWith(ShotPrefix);

    /// <summary>Has the next match scene give Cyan the Faction whose Hero <paramref name="shotId"/> shows.</summary>
    public static void ChooseFaction(string shotId)
    {
        if (shotId is MarenShot or YsoldeShot or AimShot)
        {
            ElaranStaging.ChooseFactions();
        }
    }

    /// <summary>Stages <paramref name="shotId"/> in <paramref name="arena"/> and returns the point to look at.</summary>
    public static Vector3 Stage(ArenaBuildResult arena, string shotId)
    {
        MatchController match = arena.MatchController;
        HumanPlayerInput input = arena.PlayerInput;
        Vector3 hq = arena.PlayerHq.GlobalPosition;
        Vector3 front = hq + new Vector3(8f, 0f, 5f);
        DefinitionId home = new(shotId switch
        {
            BulwarkShot => "blast_dock",
            MarenShot => "captains_quarters",
            YsoldeShot or AimShot => "mana_spire",
            _ => "switch_room",
        });
        // Only the Elarans use Mana, and a match holds only what its Factions use.
        GoodAmounts goods = StagedGoods.Of(300, 200, 60, 60, 60, mana: shotId is MarenShot or YsoldeShot or AimShot ? 40 : 0);
        MatchStaging.SetGoods(match, SideId.Cyan, goods);
        Building? building = ParityUiStaging.PlaceCompleted(match, home, hq + new Vector3(1.5f, 0f, 9f));
        MatchStaging.SetGoods(match, SideId.Cyan, goods);
        Building? turret = shotId == ForemanShot ? ParityUiStaging.PlaceCompleted(match, BuildingIds.RobotFactory, hq + new Vector3(9f, 0f, 0f)) : null;
        match.RunTicks(2);
        Unit? hero = match.GetUnits(SideId.Cyan).FirstOrDefault(unit => unit.Definition is { IsHero: true });
        if (hero == null || building == null)
        {
            GD.PushError($"No Hero came for {shotId}.");
            return hq;
        }

        MoveTo(match, hero, front);
        for (int i = 0; i < 3; i++)
        {
            DefinitionId ally = shotId is MarenShot ? (i == 0 ? _humanWorker : _guard) : shotId is YsoldeShot or AimShot ? _guard : UnitIds.CombatRobot;
            match.SpawnUnit(SideId.Cyan, ally, front + new Vector3((i * 1.3f) - 3.2f, 0f, 1.2f));
        }

        for (int i = 0; i < 3 && shotId is not HealShot and not ReviveShot; i++)
        {
            Unit enemy = match.SpawnUnit(SideId.Orange, UnitIds.CombatRobot, front + new Vector3((i * 1.4f) - 1f, 0f, 6f));
            MatchStaging.SetAmmo(enemy, enemy.MagazineCapacity);
        }

        match.RunTicks(1);
        input.Selection.SelectSingleUnit(hero);
        switch (shotId)
        {
            case ForemanShot:
                input.UseAbility(AbilitySlot.FirstCombat);
                input.UseAbility(AbilitySlot.SecondCombat);
                input.ConfirmAim(null, front + new Vector3(3f, 0f, 2.5f), Vector2.Zero);
                input.UseAbility(AbilitySlot.Support);
                input.ConfirmAim(turret, Vector3.Zero, Vector2.Zero);
                match.RunTicks(TickRate.TicksPerSecond);
                break;
            case BulwarkShot:
                input.UseAbility(AbilitySlot.SecondCombat);
                match.RunTicks(5);
                input.UseAbility(AbilitySlot.FirstCombat);
                input.UseAbility(AbilitySlot.Support);
                input.ConfirmAim(building, Vector3.Zero, Vector2.Zero);
                match.RunTicks(5);
                break;
            case MarenShot:
                input.UseAbility(AbilitySlot.FirstCombat);
                input.UseAbility(AbilitySlot.SecondCombat);
                match.RunTicks(5);
                break;
            case YsoldeShot:
                input.UseAbility(AbilitySlot.SecondCombat);
                input.ConfirmAim(null, front + new Vector3(0.5f, 0f, 5.5f), Vector2.Zero);
                input.UseAbility(AbilitySlot.Support);
                input.ConfirmAim(null, front + new Vector3(-6f, 0f, 5f), Vector2.Zero);
                match.RunTicks(TickRate.TicksPerSecond / 2);
                input.UseAbility(AbilitySlot.FirstCombat);
                input.ConfirmAim(null, front + new Vector3(0.5f, 0f, 5.5f), Vector2.Zero);
                match.RunTicks(1);
                break;
            case AimShot:
                input.UseAbility(AbilitySlot.SecondCombat);
                break;
            case HealShot:
                MatchStaging.Damage(hero, 200);
                MoveTo(match, hero, building.GlobalPosition + new Vector3(3.2f, 0f, 0f));
                input.IssueCrewOrderForLocalPlayer([hero], building);
                match.RunTicks(4 * TickRate.TicksPerSecond);
                input.Selection.SelectSingleBuilding(building);
                break;
            case ReviveShot:
                MatchStaging.Damage(hero, 1000);
                match.RunTicks(15 * TickRate.TicksPerSecond);
                input.Selection.SelectSingleBuilding(building);
                break;
        }

        return shotId is HealShot or ReviveShot ? hq + new Vector3(2.5f, 0f, 5f) : front + new Vector3(0f, 0f, 2f);
    }

    private static void MoveTo(MatchController match, Unit unit, Vector3 position)
    {
        MatchStaging.WalkUnit(unit, position);
        match.RunTicks(1);
    }
}

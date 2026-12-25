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

/// <summary>Stages Boss Grizzik at work for the parity screenshot set, in a match of <see cref="SnaggletoothStaging"/>.</summary>
internal static class GrizzikStaging
{
    private const string ShotPrefix = "hud_snaggletooth_grizzik_";

    public const string AimShot = ShotPrefix + "aim";
    public const string RocketsShot = ShotPrefix + "rockets";
    public const string OnFootShot = ShotPrefix + "on_foot";
    public const string KickShot = ShotPrefix + "kick";
    public const string ShedShot = ShotPrefix + "shed";

    private static readonly DefinitionId _scrap = new("scrap");

    public static bool IsGrizzikShot(string shotId) => shotId.StartsWith(ShotPrefix);

    /// <summary>Stages <paramref name="shotId"/> in <paramref name="arena"/> and returns the point to look at.</summary>
    public static Vector3 Stage(ArenaBuildResult arena, string shotId)
    {
        MatchController match = arena.MatchController;
        HumanPlayerInput input = arena.PlayerInput;
        Vector3 hq = arena.PlayerHq.GlobalPosition;
        Vector3 front = hq + new Vector3(9f, 0f, 11f);
        GoodAmounts goods = [new GoodAmount(StagedGoods.Wood, 240), new GoodAmount(StagedGoods.Ore, 160), new GoodAmount(StagedGoods.Crystal, 40), new GoodAmount(_scrap, 120)];
        MatchStaging.SetGoods(match, SideId.Cyan, goods);
        Building? shed = ParityUiStaging.PlaceCompleted(match, new DefinitionId("walker_shed"), hq + new Vector3(1.5f, 0f, 9f));
        ParityUiStaging.PlaceCompleted(match, new DefinitionId("scrap_workshop"), hq + new Vector3(8f, 0f, 3f));
        ParityUiStaging.PlaceCompleted(match, new DefinitionId("hovel"), hq + new Vector3(7f, 0f, -2f));
        MatchStaging.SetGoods(match, SideId.Cyan, goods);
        match.RunTicks(2);
        Unit? hero = HeroOf(match);
        if (hero == null || shed == null)
        {
            GD.PushError($"No Hero came for {shotId}.");
            return hq;
        }

        MatchStaging.WalkUnit(hero, front);
        AddScrap(match, front + new Vector3(1f, 0f, 1f), 40);
        match.RunTicks(3);
        if (shotId is not KickShot and not ShedShot)
        {
            for (int i = 0; i < 4; i++)
            {
                Unit enemy = match.SpawnUnit(SideId.Orange, UnitIds.CombatRobot, front + new Vector3((i * 1.4f) - 2f, 0f, 6f + (i % 2)));
                MatchStaging.SetAmmo(enemy, enemy.MagazineCapacity);
            }

            AddScrap(match, front + new Vector3(-6f, 0f, 1f), 20);
        }

        match.RunTicks(1);
        input.Selection.SelectSingleUnit(hero);
        switch (shotId)
        {
            case AimShot:
                input.UseAbility(AbilitySlot.FirstCombat);
                break;
            case RocketsShot:
                input.UseAbility(AbilitySlot.FirstCombat);
                input.ConfirmAim(null, front + new Vector3(0.5f, 0f, 6.5f), Vector2.Zero);
                match.RunTicks(2);
                break;
            case OnFootShot:
                input.UseAbility(AbilitySlot.SecondCombat);
                input.ConfirmAim(null, front + new Vector3(-3f, 0f, -5f), Vector2.Zero);
                match.RunTicks(12);
                break;
            case KickShot:
                MatchStaging.WalkUnit(hero, hq + new Vector3(4.5f, 0f, 4.5f));
                match.RunTicks(1);
                input.UseAbility(AbilitySlot.Support);
                match.RunTicks(2);
                input.Selection.SelectSingleBuilding(shed);
                break;
            case ShedShot:
                MatchStaging.Damage(hero, 200);
                MatchStaging.WalkUnit(hero, shed.GlobalPosition + new Vector3(3.2f, 0f, 0f));
                input.IssueCrewOrderForLocalPlayer([hero], shed);
                match.RunTicks(3 * TickRate.TicksPerSecond);
                input.Selection.SelectSingleBuilding(shed);
                break;
        }

        // He has another node once he is on foot.
        if (shotId == OnFootShot && HeroOf(match) is Unit onFoot)
        {
            input.Selection.SelectSingleUnit(onFoot);
        }

        return shotId is KickShot or ShedShot ? hq + new Vector3(4f, 0f, 5f) : front + new Vector3(-1f, 0f, 2f);
    }

    private static Unit? HeroOf(MatchController match) => match.GetUnits(SideId.Cyan).FirstOrDefault(unit => unit.Definition is { IsHero: true });

    private static void AddScrap(MatchController match, Vector3 at, int amount) =>
        match.Simulation!.AddPile(_scrap, match.OnGround(at).ToNumerics(), amount, 120f);
}

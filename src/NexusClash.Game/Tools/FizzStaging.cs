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

/// <summary>Stages Auntie Fizz at work for the parity screenshot set, in a match of <see cref="SnaggletoothStaging"/>.</summary>
internal static class FizzStaging
{
    private const string ShotPrefix = "hud_snaggletooth_fizz_";

    public const string BombAimShot = ShotPrefix + "bomb_aim";
    public const string BombShot = ShotPrefix + "bomb";
    public const string BarrelAimShot = ShotPrefix + "barrel_aim";
    public const string BarrelShot = ShotPrefix + "barrel";
    public const string StripShot = ShotPrefix + "strip";
    public const string RiggedShot = ShotPrefix + "rigged";
    public const string HutShot = ShotPrefix + "hut";

    private static readonly DefinitionId _scrap = new("scrap");
    private static readonly DefinitionId _hovel = new("hovel");

    public static bool IsFizzShot(string shotId) => shotId.StartsWith(ShotPrefix);

    /// <summary>Stages <paramref name="shotId"/> in <paramref name="arena"/> and returns the point to look at.</summary>
    public static Vector3 Stage(ArenaBuildResult arena, string shotId)
    {
        MatchController match = arena.MatchController;
        HumanPlayerInput input = arena.PlayerInput;
        Vector3 hq = arena.PlayerHq.GlobalPosition;
        Vector3 front = hq + new Vector3(9f, 0f, 11f);
        GoodAmounts goods = [new GoodAmount(StagedGoods.Wood, 240), new GoodAmount(StagedGoods.Ore, 160), new GoodAmount(StagedGoods.Crystal, 40), new GoodAmount(_scrap, 40)];
        MatchStaging.SetGoods(match, SideId.Cyan, goods);
        Building? hut = ParityUiStaging.PlaceCompleted(match, new DefinitionId("bang_hut"), hq + new Vector3(1.5f, 0f, 9f));
        ParityUiStaging.PlaceCompleted(match, new DefinitionId("scrap_workshop"), hq + new Vector3(8f, 0f, 3f));
        MatchStaging.SetGoods(match, SideId.Cyan, goods);
        match.RunTicks(2);
        Unit? hero = match.GetUnits(SideId.Cyan).FirstOrDefault(unit => unit.Definition is { IsHero: true });
        if (hero == null || hut == null)
        {
            GD.PushError($"No Hero came for {shotId}.");
            return hq;
        }

        MatchStaging.WalkUnit(hero, front);
        if (shotId is StripShot)
        {
            EntityId site = match.Simulation!.AddBuilding(SideId.Orange, _hovel, match.OnGround(front + new Vector3(3f, 0f, 1f)).ToNumerics(), underConstruction: true);
            match.RunTicks(2);
            input.Selection.SelectSingleUnit(hero);
            input.UseAbility(AbilitySlot.Support);
            match.TryGetBuilding(site, out Building? shown);
            input.ConfirmAim(shown, Vector3.Zero, Vector2.Zero);
            match.RunTicks(5 * TickRate.TicksPerSecond);
            return front + new Vector3(1f, 0f, 0f);
        }

        if (shotId is HutShot)
        {
            input.Selection.SelectSingleBuilding(hut);
            match.RunTicks(2);
            return hq + new Vector3(4f, 0f, 5f);
        }

        Unit[] enemies = new Unit[4];
        for (int i = 0; i < enemies.Length; i++)
        {
            enemies[i] = match.SpawnUnit(SideId.Orange, UnitIds.CombatRobot, front + new Vector3((i * 1.4f) - 2f, 0f, 6f + (i % 2)));
            MatchStaging.SetAmmo(enemies[i], 0);
        }

        EntityId rigged = shotId is RiggedShot
            ? match.Simulation!.AddBuilding(SideId.Cyan, _hovel, match.OnGround(front + new Vector3(0f, 0f, 3.5f)).ToNumerics())
            : EntityId.None;
        match.RunTicks(1);
        input.Selection.SelectSingleUnit(hero);
        Vector3 crowd = front + new Vector3(0.5f, 0f, 6.5f);
        switch (shotId)
        {
            case BombAimShot:
                input.UseAbility(AbilitySlot.FirstCombat);
                break;
            case BombShot:
                input.UseAbility(AbilitySlot.FirstCombat);
                input.ConfirmAim(enemies[1], Vector3.Zero, Vector2.Zero);
                match.RunTicks(TickRate.TicksPerSecond);
                break;
            case BarrelAimShot:
                input.UseAbility(AbilitySlot.SecondCombat);
                break;
            case BarrelShot:
                input.UseAbility(AbilitySlot.SecondCombat);
                input.ConfirmAim(null, crowd, Vector2.Zero);
                match.RunTicks(6);
                break;
            case RiggedShot when match.TryGetBuilding(rigged, out Building? hovel):
                MatchStaging.Destroy(hovel);
                match.RunTicks(2);
                break;
        }

        return front + new Vector3(0f, 0f, 3f);
    }
}

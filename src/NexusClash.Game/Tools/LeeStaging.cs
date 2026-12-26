using System.Linq;
using Godot;
using NexusClash.Entities.Units;
using NexusClash.Match;
using NexusClash.Player;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Views;
using NexusClash.Simulation.Weather;
using NexusClash.World;

namespace NexusClash.Tools;

/// <summary>
/// Stages the lee of an Omen for the parity screenshot set: a belt of trees with a Sawmill and people behind it, trees of every age and a stump, the Sawmill's neighbour in the player's
/// hand, and a sapling in it.
/// </summary>
internal static class LeeStaging
{
    public const string ShotPrefix = "hud_long_lee";
    public const string OmenShot = "hud_long_lee_omen";
    public const string PlacingShot = "hud_long_lee_placing";
    public const string PlantingShot = "hud_long_lee_planting";
    public const string FellingShot = "hud_long_lee_felling";

    /// <summary>How long a sapling takes to look like the next step.</summary>
    private const int StepSeconds = 215;

    private static readonly DefinitionId _wood = new("wood");
    private static readonly DefinitionId _sapling = new("sapling");

    private static Vector3 _spot;
    private static EntityId _tree;

    /// <summary>Builds the belt upwind of a Sawmill in a wind that blows across the picture.</summary>
    public static Vector3 Stage(ArenaBuildResult arena, string shotId)
    {
        MatchController match = arena.MatchController;
        Vector3 hq = arena.PlayerHq.GlobalPosition;
        Vector3 inward = new(hq.X < 0f ? 1f : -1f, 0f, hq.Z < 0f ? 1f : -1f);
        Vector3 At(float x, float z) => hq + (inward * new Vector3(x, 0f, z));
        MatchStaging.SetGoods(match, SideId.Cyan, [.. new[] { "wood", "stone", "planks", "bricks" }.Select(good => new GoodAmount(new DefinitionId(good), 100))]);
        for (int i = 0; i < 3; i++)
        {
            MatchStaging.AddFinished(match, SideId.Cyan, _sapling, At(4f + (i * 3f), 15f));
            match.RunTicks((i < 2 ? StepSeconds : 1) * TickRate.TicksPerSecond);
        }

        int number = 1;
        do
        {
            MatchStaging.SetWeather(match, WeatherPhase.Omen, 68f, number++);
        }
        while (WindOf(match).Dot(new Vector3(inward.Z, 0f, -inward.X)) < 1.3f);

        Vector3 wind = WindOf(match);
        Vector3 Belt(int i) => At(12f, 6f) - (wind * 6f) + (inward * ((i - 1.5f) * 2.6f));
        Vector3 mill = At(12f, 6f);
        MatchStaging.AddFinished(match, SideId.Cyan, new DefinitionId("sawmill"), mill);
        for (int i = 0; i < 4; i++)
        {
            EntityId tree = match.Simulation!.AddDeposit(_wood, Belt(i).ToNumerics(), 200);
            _tree = i == 1 ? tree : _tree;
        }

        EntityId felled = match.Simulation!.AddDeposit(_wood, (mill - (inward * 4.5f)).ToNumerics(), 200);
        match.RunTicks(2);
        match.Simulation.ExtractFromDeposit(felled, 200);
        for (int i = 0; i < 3; i++)
        {
            MatchStaging.SpawnUnit(match, SideId.Cyan, new DefinitionId("human_worker"), mill + (wind * 4f) + (inward * (i - 1f)));
        }

        match.RunTicks(5);
        _spot = shotId == PlantingShot ? Belt(4) : mill - (wind * 3.5f);
        return mill + (inward * 3.5f);
    }

    private static Vector3 WindOf(MatchController match)
    {
        float yaw = match.LastView!.Weather!.WindYaw!.Value;
        return new Vector3(Mathf.Sin(yaw), 0f, Mathf.Cos(yaw));
    }

    /// <summary>Takes a building or a sapling in hand, or selects the Workers and points at a tree that the Sawmill needs.</summary>
    public static void Settle(NavSceneRoot nav, string shotId)
    {
        nav.StormWeather!.Advance(6f);
        ArenaBuildResult arena = nav.Arena!;
        if (nav.GetViewport().GetCamera3D() is not Camera3D camera)
        {
            return;
        }

        if (shotId is PlacingShot or PlantingShot)
        {
            ParityUiStaging.StagePlacementGhost(arena, camera, _spot, shotId == PlantingShot ? _sapling : new DefinitionId("lightning_rod"));
            nav.MatchController.RunTicks(1);
        }
        else if (shotId == FellingShot && nav.MatchController.TryGetDeposit(_tree, out Entities.Deposits.Deposit? tree))
        {
            HumanPlayerInput input = arena.PlayerInput;
            Unit worker = nav.MatchController.GetUnits(SideId.Cyan).Last();
            input.Selection.SelectSingleUnit(worker);
            nav.MatchController.RunTicks(1);
            MatchView view = nav.MatchController.LastView!;
            Vector2 pointer = camera.UnprojectPosition(tree.GlobalPosition + Vector3.Up);
            nav.Hud!.SetProcess(false);
            nav.Hud.ShowCursorHint(input.DepositHintFor(view.Deposits.First(deposit => deposit.Id == _tree)), pointer);
        }
    }
}

using System.Linq;
using Godot;
using NexusClash.Entities.Units;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Wildlife;
using NexusClash.World;

namespace NexusClash.Tools;

/// <summary>Stages the animals of both worlds and the special place of the Mineral Planet for the parity screenshot set.</summary>
internal static class WildlifeStaging
{
    public const string ShotPrefix = "hud_wildlife_";
    public const string DeerShot = ShotPrefix + "deer";
    public const string BoarsShot = ShotPrefix + "boars";
    public const string StoneGrazersShot = ShotPrefix + "mineral_stone_grazers";

    /// <summary>A grove nobody has touched, with what the mouse reads there.</summary>
    public const string GroveShot = ShotPrefix + "mineral_grove";

    /// <summary>A Worker splits one of its trunks.</summary>
    public const string SplitShot = ShotPrefix + "mineral_split";

    private static readonly DefinitionId _grove = new("petrified_grove");

    private static EntityId _pointedAt;

    /// <summary>Has the next match scene play Long Combined in the world of <paramref name="shotId"/>.</summary>
    public static void ChooseMatch(string shotId) =>
        LongCombinedStaging.Play(LongCombinedStaging.SettingsFor(shotId.Contains("mineral", System.StringComparison.Ordinal)));

    /// <summary>Stages <paramref name="shotId"/> in <paramref name="arena"/> and returns the point to look at.</summary>
    public static Vector3 Stage(ArenaBuildResult arena, string shotId)
    {
        MatchController match = arena.MatchController;
        Vector3 at = arena.PlayerHq.GlobalPosition + (LongCombinedStaging.ClearInwardFromHq(arena) * 12f);
        _pointedAt = default;
        if (shotId is GroveShot or SplitShot)
        {
            StageGrove(arena, at, splits: shotId == SplitShot);
            return at;
        }

        DefinitionId kind = new(shotId switch
        {
            DeerShot => "deer",
            BoarsShot => "wild_boar",
            _ => "stone_grazer",
        });
        AnimalGroup group = match.Simulation!.AnimalGroups
            .Where(each => match.Simulation.Units.First(unit => unit.Id == each.Members[0]).Definition == kind)
            .MinBy(each => each.Home.ToGodot().DistanceTo(arena.PlayerHq.GlobalPosition))!;
        at = group.Home.ToGodot();
        foreach (Vector3 side in new[] { Vector3.Left, Vector3.Right, Vector3.Forward, Vector3.Back })
        {
            MatchStaging.SpawnUnit(match, SideId.Cyan, UnitIds.Worker, at + (side * 7f));
        }

        match.RunTicks(3 * TickRate.TicksPerSecond);
        if (match.TryGetUnit(group.Members[0], out Unit? animal))
        {
            arena.PlayerInput.Selection.SelectSingleUnit(animal);
            at = animal.GlobalPosition;
        }

        arena.CameraController.ApplyZoomDelta(6f);
        return at;
    }

    /// <summary>Shows what the player reads under the mouse at a trunk of the grove.</summary>
    public static void Settle(NavSceneRoot nav, string shotId)
    {
        if (nav.MatchController.LastView!.Deposits.FirstOrDefault(deposit => deposit.Id == _pointedAt) is { } trunk && nav.GetViewport().GetCamera3D() is Camera3D camera)
        {
            nav.Hud!.SetProcess(false);
            nav.Hud.ShowCursorHint(nav.PlayerInput.DepositHintFor(trunk), camera.UnprojectPosition(trunk.Position.ToGodot() + Vector3.Up));
        }
    }

    private static void StageGrove(ArenaBuildResult arena, Vector3 at, bool splits)
    {
        MatchController match = arena.MatchController;
        SpecialPlaceState grove = match.Simulation!.StagePlace(_grove, at.ToNumerics());
        EntityId worker = MatchStaging.SpawnUnit(match, SideId.Cyan, UnitIds.Worker, at + new Vector3(-7f, 0f, -2f));
        match.RunTicks(2);
        _pointedAt = grove.Pieces[0];
        arena.CameraController.ApplyZoomDelta(6f);
        if (!splits)
        {
            return;
        }

        match.Submit(MatchOrder.ForUnits(MatchOrderKind.Clear, SideId.Cyan, [worker], _pointedAt), _ => { });
        for (int i = 0; i < 90 && match.LastView!.Deposits.First(deposit => deposit.Id == _pointedAt).ClearedPercent < 50; i++)
        {
            match.RunTicks(TickRate.TicksPerSecond / 2);
        }

        if (match.TryGetUnit(worker, out Unit? working))
        {
            arena.PlayerInput.Selection.SelectSingleUnit(working);
        }
    }
}

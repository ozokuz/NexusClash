using Godot;
using NexusClash.App;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.World;

namespace NexusClash.Tools;

/// <summary>Stages the build bar of Long Combined, which has the most buildings, for the parity screenshot set: a page of factories on the Forest World, and the Mines on the Mineral Planet, which has the most Raw resources.</summary>
internal static class LongBuildStaging
{
    public const string MaterialsShot = "hud_build_long_materials";
    public const string MinesShot = "hud_build_long_mines";

    public static readonly string[] Shots = [MaterialsShot, MinesShot];

    /// <summary>Has the next match scene play Long Combined where <paramref name="shotId"/> is.</summary>
    public static void ChooseMode(string shotId)
    {
        LongCombinedStaging.Play(LongCombinedStaging.SettingsFor(onMineralPlanet: shotId == MinesShot));
    }

    /// <summary>Selects the HQ of <paramref name="arena"/>, whose panel the bar has to leave room for, and returns the point to look at.</summary>
    public static Vector3 Stage(ArenaBuildResult arena, string shotId)
    {
        MatchStaging.SetGoods(arena.MatchController, SideId.Cyan, StagedGoods.Of(60, 48, 20, 24, 0));
        arena.PlayerInput.Selection.SelectSingleBuilding(arena.PlayerHq);
        return arena.PlayerHq.GlobalPosition;
    }

    /// <summary>Opens the page of <paramref name="shotId"/> in <paramref name="nav"/>.</summary>
    public static void Settle(NavSceneRoot nav, string shotId) => nav.Hud!.BuildBar.ShowPage(shotId == MinesShot ? 2 : 3);
}

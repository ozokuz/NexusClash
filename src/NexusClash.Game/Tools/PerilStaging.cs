using System.Linq;
using Godot;
using NexusClash.App;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Views;
using NexusClash.World;

namespace NexusClash.Tools;

/// <summary>
/// Stages Perilous Glades for the parity screenshot set (see <see cref="ParityShotStaging"/>): each of them as it is when a lane has just been cut, and the ones that send somebody out once their clock has run out.
/// </summary>
internal static class PerilStaging
{
    public const string ShotPrefix = "hud_peril_";
    private const string EndPrefix = ShotPrefix + "end_";

    public static readonly string[] Shots =
    [
        ShotPrefix + "lamp_mother",
        ShotPrefix + "weaver",
        ShotPrefix + "old_foundry",
        ShotPrefix + "penned_storm",
        ShotPrefix + "roll_call",
        ShotPrefix + "mushroom_choir",
        ShotPrefix + "toll_king",
        ShotPrefix + "answering_well",
        ShotPrefix + "courier_ship",
        EndPrefix + "lamp_mother",
        EndPrefix + "penned_storm",
    ];

    public static void ChooseMatch(string shotId)
    {
        SceneRoutes.EventSeed = 5;
        LongCombinedStaging.Play(LongCombinedStaging.SettingsFor(onMineralPlanet: false), LongCombinedStaging.WithoutDeposits);
    }

    public static Vector3 Stage(ArenaBuildResult arena, string shotId)
    {
        MatchController match = arena.MatchController;
        bool isEnd = shotId.StartsWith(EndPrefix, System.StringComparison.Ordinal);
        GladeView glade = GladeStaging.NearestTo(match, SideId.Cyan, GladeDanger.Perilous);
        match.Simulation!.StageGlade(glade.Id, new DefinitionId(shotId[(isEnd ? EndPrefix : ShotPrefix).Length..]));
        EntityId[] workers = GladeStaging.SpawnAtEdge(match, SideId.Cyan, glade, 4);
        GladeStaging.OpenUp(match, SideId.Cyan, glade, workers);
        if (!isEnd)
        {
            match.RunTicks(3 * TickRate.TicksPerSecond);
            arena.PlayerInput.PickGlade(glade.Id);
            return glade.Position.ToGodot();
        }

        GladeStaging.RunUntil(match, () => GladeStaging.Find(match, glade).Content?.HasClockRun == true, 1800);
        GladeStaging.RunUntil(match, () => match.GetUnits(SideId.Neutral).Any(unit => unit.Visible), 300);
        match.RunTicks(20 * TickRate.TicksPerSecond);
        if (match.GetUnits(SideId.Neutral).FirstOrDefault(unit => unit.Visible) is not { } creature)
        {
            return glade.Position.ToGodot();
        }

        arena.PlayerInput.Selection.ReplaceWithUnits([creature]);
        return creature.GlobalPosition;
    }

    public static void Settle(NavSceneRoot nav, string shotId) => GladeStaging.Settle(nav, shotId);
}

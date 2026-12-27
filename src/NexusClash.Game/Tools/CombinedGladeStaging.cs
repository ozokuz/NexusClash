using System.Collections.Generic;
using Godot;
using NexusClash.App;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Glades;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Views;
using NexusClash.World;

namespace NexusClash.Tools;

/// <summary>Stages Glades that are put together from parts for the parity screenshot set (see <see cref="ParityShotStaging"/>): what their edge tells before anybody is in, and their cards with a Camp inside.</summary>
internal static class CombinedGladeStaging
{
    public const string ShotPrefix = "hud_combined_";
    private const string FallenShot = ShotPrefix + "fallen_stone";
    private const string HintShot = ShotPrefix + "hint";

    /// <summary>The Choice of a Faction is the last on the card.</summary>
    private const string FactionShot = ShotPrefix + "relieve";
    private const string ShortShot = ShotPrefix + "short";

    private static readonly DefinitionId _notes = new("field_notes");

    private static readonly Dictionary<string, (string Content, string Cover, GladeParts Parts)> _staged = new()
    {
        [HintShot] = ("star_floor", "thicket", new() { Twist = new("twins"), Prize = _notes, Hint = new("sounds_twice") }),
        [FallenShot] = ("old_foundry", "rockfall", new() { Twist = new("wrong_stone"), Prize = _notes }),
        [ShotPrefix + "moved_in"] = ("star_floor", "thicket", new() { Twist = new("moved_in"), Tenant = new("weaver_above"), Prize = new("traders_map"), Hint = new("strange_tracks") }),
        [ShotPrefix + "begun"] = ("star_floor", "old_wall", new() { Twist = new("somebody_was_here"), Begun = new("mend"), Prize = new("old_relic"), Ground = new("crystal_and_water"), Hint = new("cold_ashes") }),
        [ShotPrefix + "closes"] = ("quiet_herd", "thicket", new() { Twist = new("it_closes"), Prize = new("lost_worker"), Ground = new("coal_hill"), Hint = new("leaves_listen") }),
        [ShotPrefix + "storm"] = ("warm_stove", "thicket", new() { Twist = new("storm_only"), Prize = _notes, Hint = new("hair_on_end") }),
        [ShotPrefix + "neighbours"] = ("star_floor", "thicket", new() { Twist = new("good_neighbours"), Prize = _notes, Hint = new("leaves_listen") }),
        [FactionShot] = ("old_foundry", "thicket", new() { Twist = new("good_neighbours"), Prize = _notes, Hint = new("leaves_listen") }),
    };

    public static readonly string[] Shots = [.. _staged.Keys, ShortShot];

    public static void ChooseMatch(string shotId) => GladeStaging.ChooseMatch(shotId == ShortShot ? GladeStaging.TurnShot : GladeStaging.ClosedShot);

    public static Vector3 Stage(ArenaBuildResult arena, string shotId)
    {
        MatchController match = arena.MatchController;
        if (shotId == ShortShot)
        {
            foreach (EntityId each in match.Simulation!.GladesWith(GladeDanger.Quiet))
            {
                match.Simulation.StageGlade(each, new("stuck_merchant"), new() { Twist = new("moved_in"), Tenant = new("pickpockets"), Prize = new("lost_purse"), Hint = new("strange_tracks") });
            }

            GladeView called = GladeStaging.StageCall(match, isTurn: true);
            arena.PlayerInput.PickGlade(called.Id);
            return called.Position.ToGodot();
        }

        (string content, string cover, GladeParts parts) = _staged[shotId];
        GladeView glade = GladeStaging.AddNearCyan(match, new(content), new(cover));
        match.Simulation!.StageGlade(glade.Id, new(content), parts);
        EntityId[] workers = GladeStaging.SpawnAtEdge(match, SideId.Cyan, glade, 4);
        if (shotId is HintShot or FallenShot)
        {
            match.Submit(MatchOrder.ListenAtGlade(SideId.Cyan, [workers[0]], glade.Id));
            GladeStaging.RunUntil(match, () => GladeStaging.Find(match, glade).Sign != null, 60);
        }
        else
        {
            GladeStaging.OpenUp(match, SideId.Cyan, glade, workers);
            GladeStaging.StageCamp(match, SideId.Cyan, glade, workers);
        }

        match.RunTicks(TickRate.TicksPerSecond);
        arena.PlayerInput.PickGlade(glade.Id);
        return glade.Position.ToGodot();
    }

    public static void Settle(NavSceneRoot nav, string shotId)
    {
        GladeStaging.Settle(nav, shotId);
        if (shotId == FactionShot && nav.Hud!.GladeCard.FindChild("Scroll") is ScrollContainer scroll)
        {
            scroll.ScrollVertical = (int)scroll.GetVScrollBar().MaxValue;
        }
    }
}

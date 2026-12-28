using System;
using System.Linq;
using Godot;
using NexusClash.Match;
using NexusClash.Peoples;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Views;
using NexusClash.Ui.Hud.Panels;
using NexusClash.World;

namespace NexusClash.Tools;

/// <summary>Stages each neutral people for the parity screenshot set (see <see cref="ParityShotStaging"/>): with the player's flag over the settlement, or its page in the panel.</summary>
internal static class PeoplesStaging
{
    public const string ShotPrefix = "hud_flag_of_";
    public const string PanelPrefix = "hud_people_";

    private static readonly string[] _ids = ["dry_ferry", "long_wicks", "moth_abbey", "retired_regiment", "slow_court", "unpacked_circus"];

    /// <summary>A page with the player's envoy at the Moth Abbey, who may ask for a favour.</summary>
    private const string EnvoyShot = PanelPrefix + "envoy";
    private static readonly DefinitionId _envoysHosts = new("moth_abbey");

    /// <summary>The player is about to win by Renown, and those who like that have a fire going.</summary>
    private const string FireShot = "hud_flag_of_long_wicks_with_fire";

    public static string[] Shots => [FireShot, .. _ids.Select(id => ShotPrefix + id), .. _ids.Select(id => PanelPrefix + id), EnvoyShot];

    /// <summary>Long Combined on the Map of its shots, where nobody lives but whoever the shot is of.</summary>
    public static void ChooseMatch(string shotId) => LongCombinedStaging.Play(LongCombinedStaging.SettingsFor(onMineralPlanet: false));

    public static Vector3 Stage(ArenaBuildResult arena, string shotId)
    {
        MatchController match = arena.MatchController;
        DefinitionId id = PeopleOf(shotId);
        PeopleView people = Live(match, id);
        match.Simulation!.StageLiking(people.Id, SideId.Cyan, 4);
        match.Simulation!.StageLiking(people.Id, SideId.Orange, 1);
        if (shotId == FireShot)
        {
            match.Simulation.StageRenown(SideId.Cyan, match.Simulation.Mode.Events!.Peoples!.Victory!.Renown);
        }

        if (shotId == EnvoyShot)
        {
            SendEnvoy(match, people);
        }

        if (shotId.StartsWith(ShotPrefix, StringComparison.Ordinal) && !arena.FogOfWar.IsFullMapRevealEnabled)
        {
            arena.FogOfWar.ToggleFullMapReveal();
        }

        match.RunTicks(2 * TickRate.TicksPerSecond);
        return match.LastView!.Events!.Grounds[people.Ground].Position.ToGodot();
    }

    public static void Settle(NavSceneRoot nav, string shotId)
    {
        if (shotId.StartsWith(PanelPrefix, StringComparison.Ordinal))
        {
            MatchView view = nav.MatchController.LastView!;
            nav.Hud!.Panels.Open(HudPanelTable.Peoples);
            nav.Hud.Peoples.Open(Enumerable.Range(0, view.Peoples.Count).First(i => view.Peoples[i].People == PeopleOf(shotId)));
        }
    }

    private static DefinitionId PeopleOf(string shotId) => shotId == EnvoyShot ? _envoysHosts
        : shotId == FireShot ? new("long_wicks")
        : new(shotId.Replace(ShotPrefix, string.Empty, StringComparison.Ordinal).Replace(PanelPrefix, string.Empty, StringComparison.Ordinal));

    private static void SendEnvoy(MatchController match, PeopleView people)
    {
        GoodAmount gift = new(new DefinitionId("tools"), 6);
        match.Simulation!.StageTechnologies(SideId.Cyan, new DefinitionId("envoys"));
        match.Simulation.StageGoods(match.GetHq(SideId.Cyan)!.Id, StoreRole.Depot, [gift]);
        match.RunTicks(1);
        EntityId worker = match.LastView!.Units.First(unit => unit.Side == SideId.Cyan && match.Definitions!.GetUnit(unit.Definition).CanBuild).Id;
        match.Submit(MatchOrder.SendEnvoy(SideId.Cyan, worker, people.Id, gift.Good, gift.Amount));
        for (int i = 0; i < 120 && match.LastView!.Peoples.First(seen => seen.Id == people.Id).Envoy == null; i++)
        {
            match.RunTicks(TickRate.TicksPerSecond);
        }
    }

    /// <summary>The people <paramref name="id"/>, which moves in near the middle of the Map when it doesn't live here yet.</summary>
    public static PeopleView Live(MatchController match, DefinitionId id)
    {
        if (match.LastView!.Peoples.All(people => people.People != id))
        {
            for (float away = 0f; match.Simulation!.StagePeople(id, new System.Numerics.Vector3(away, 0f, 10f)).IsNone; away += 4f)
            {
            }

            match.RunTicks(1);
        }

        return match.LastView!.Peoples.First(people => people.People == id);
    }
}

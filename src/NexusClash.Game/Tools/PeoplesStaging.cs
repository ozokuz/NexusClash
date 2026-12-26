using System;
using System.Linq;
using Godot;
using NexusClash.Match;
using NexusClash.Peoples;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Views;
using NexusClash.World;

namespace NexusClash.Tools;

/// <summary>Stages each neutral people for the parity screenshot set (see <see cref="ParityShotStaging"/>): with the player's flag over the settlement, or its page in the panel.</summary>
internal static class PeoplesStaging
{
    public const string ShotPrefix = "world_people_";
    public const string PanelPrefix = "hud_people_";

    private static readonly string[] _ids = ["dry_ferry", "long_wicks", "moth_abbey", "retired_regiment", "slow_court", "unpacked_circus"];

    public static string[] Shots => [.. _ids.Select(id => ShotPrefix + id), .. _ids.Select(id => PanelPrefix + id)];

    /// <summary>Long Combined on the Map of its shots, where nobody lives but whoever the shot is of.</summary>
    public static void ChooseMatch(string shotId) => LongCombinedStaging.Play(LongCombinedStaging.SettingsFor(onMineralPlanet: false));

    public static Vector3 Stage(ArenaBuildResult arena, string shotId)
    {
        MatchController match = arena.MatchController;
        DefinitionId id = new(shotId.Replace(ShotPrefix, string.Empty, StringComparison.Ordinal).Replace(PanelPrefix, string.Empty, StringComparison.Ordinal));
        PeopleView people = Live(match, id);
        match.Simulation!.StageLiking(people.Id, SideId.Cyan, 4);
        match.Simulation!.StageLiking(people.Id, SideId.Orange, 1);
        match.RunTicks(2 * TickRate.TicksPerSecond);
        return match.LastView!.Events!.Grounds[people.Ground].Position.ToGodot();
    }

    public static void Settle(NavSceneRoot nav, string shotId)
    {
        if (shotId.StartsWith(PanelPrefix, StringComparison.Ordinal))
        {
            MatchView view = nav.MatchController.LastView!;
            nav.Hud!.Peoples.Toggle();
            nav.Hud.Peoples.Open(Enumerable.Range(0, view.Peoples.Count).First(i => view.Peoples[i].People.Value == shotId[PanelPrefix.Length..]));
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

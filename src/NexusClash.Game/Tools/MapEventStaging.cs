using System;
using System.Linq;
using Godot;
using NexusClash.App;
using NexusClash.Data;
using NexusClash.Match;
using NexusClash.Simulation.Events.Contests;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Economy;
using NexusClash.Simulation.Events;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Views;
using NexusClash.Ui.Hud.Panels;
using NexusClash.World;

namespace NexusClash.Tools;

/// <summary>Stages a Map event of Short Economy for the parity screenshot set (see <see cref="ParityShotStaging"/>): its Rumour, with its holds half full, with a Good open above it, over, and the deck.</summary>
internal static partial class MapEventStaging
{
    public const string ShotPrefix = "hud_event";
    public const string RumourShot = "hud_event_rumour";
    public const string OpenShot = "hud_event_open";
    public const string OpenWithGoodShot = "hud_event_open_with_good";
    public const string OverShot = "hud_event_over";
    public const string DeckShot = "hud_event_deck";

    /// <summary>The result screen, which shows the Event seed.</summary>
    public const string ResultShot = "hud_event_result";

    private const int Workers = 4;
    private const string Barge = "long_barge";

    /// <summary>It only comes on a Map with High ground.</summary>
    private const string Bridge = "half_a_bridge";

    private static readonly DefinitionId _mode = new("short_economy");

    /// <summary>From what a shot shows to its middle, so that the event's card doesn't lie over it.</summary>
    private static readonly Vector3 _besideTheCard = new(13f, 0f, -5f);

    public static string[] Shots => [RumourShot, OpenShot, OpenWithGoodShot, OverShot, DeckShot, ResultShot, .. _open.Keys.Select(id => OpenPrefix + id)];

    /// <summary>An Event seed with which <paramref name="mapEvent"/> is the first card of a match of two in <paramref name="environment"/>; any for a step of a story, which is never first.</summary>
    public static int SeedFor(string mapEvent, DefinitionId? environment = null)
    {
        MapEventsRecord events = Events;
        if (IsOfStory(new DefinitionId(mapEvent)))
        {
            return 1;
        }

        return Enumerable.Range(1, 5000).First(seed => events.Shuffled(environment ?? MatchSettings.Default.Environment, MatchFormat.OneVsOne, seed)[0].Id.Value == mapEvent);
    }

    private static MapEventsRecord Events => MatchConfig.FindMode(_mode)!.Events!.ToRecord();

    private static bool IsOfStory(DefinitionId mapEvent) => Events.Stories.Any(story => story.First == mapEvent || story.Later.Contains(mapEvent));

    public static void ChooseMatch(string shotId)
    {
        MatchSettings settings = MatchSettings.Default;
        if (shotId == OpenPrefix + Bridge)
        {
            settings = settings with { MapPresetName = "Highlands" };
        }

        SceneRoutes.UseMatchSettings(PresetLibrary.BuiltIn.ApplyMode(settings, _mode));
        SceneRoutes.EventSeed = SeedFor(shotId.StartsWith(OpenPrefix, StringComparison.Ordinal) ? shotId[OpenPrefix.Length..] : Barge);
    }

    public static Vector3 Stage(ArenaBuildResult arena, string shotId)
    {
        MatchController match = arena.MatchController;
        SideId[] sides = [.. match.LastView!.Sides.Select(side => side.Side)];
        foreach (SideId side in sides)
        {
            MatchStaging.SetGoods(match, side, StagedGoods.Of(60, 48, 20, 24, 0));
        }

        if (shotId == ResultShot)
        {
            match.Surrender(sides[1]);
            return arena.PlayerHq.GlobalPosition;
        }

        if (shotId.StartsWith(OpenPrefix, StringComparison.Ordinal))
        {
            foreach (SideId side in sides)
            {
                Vector3 home = (side == sides[0] ? arena.PlayerHq : arena.OrangeHq).GlobalPosition;
                MatchStaging.AddFinished(match, side, new DefinitionId("sawmill"), home + (home.DirectionTo(Vector3.Zero) * 8f));
            }

            if (IsOfStory(new DefinitionId(shotId[OpenPrefix.Length..])))
            {
                match.Simulation!.StageStory(new DefinitionId(shotId[OpenPrefix.Length..]), sides[0], match.LastView!.Events!.Grounds[0].Position);
            }

            PlayUntil(match, events => events.Current is { IsOpen: true });
            return _open[shotId[OpenPrefix.Length..]](match, sides) + _besideTheCard;
        }

        PlayUntil(match, events => events.Current != null);
        match.RunTicks(10 * TickRate.TicksPerSecond);
        Vector3 ground = GroundOf(match.LastView!.Events!);
        if (shotId is RumourShot or DeckShot)
        {
            return ground;
        }

        PlayUntil(match, events => events.Current is { IsOpen: true });
        ValueList<HoldView> holds = ((FillHoldsView)match.LastView!.Events!.Current!.Contest!).Holds;
        for (int i = 0; i < sides.Length; i++)
        {
            MatchStaging.SetGoods(match, sides[i], [.. holds.Select(hold => new GoodAmount(hold.Good, 90))]);
            for (int hold = 0; hold < holds.Count - i; hold++)
            {
                EntityId[] workers = [.. Enumerable.Range(0, Workers).Select(n =>
                    MatchStaging.SpawnUnit(match, sides[i], new DefinitionId("worker"), ground + new Vector3((i == 0 ? -7f : 7f) + hold, 0f, n + 3f)))];
                match.Submit(MatchOrder.DeliverToEvent(sides[i], workers, match.LastView!.Events!.Current!.Id, holds[hold].Good));
            }
        }

        match.RunTicks(45 * TickRate.TicksPerSecond);
        if (shotId == OverShot)
        {
            PlayUntil(match, events => events.Last != null);
            match.RunTicks(TickRate.TicksPerSecond);
        }

        return ground;
    }

    public static void Settle(NavSceneRoot nav, string shotId)
    {
        if (shotId != ResultShot)
        {
            nav.Hud!.Panels.Open(HudPanelTable.Events);
        }

        if (shotId == DeckShot)
        {
            nav.Hud!.EventDeck.Toggle();
        }
        else if (shotId == OpenWithGoodShot)
        {
            nav.Hud!.Market.Pick(StagedGoods.Ore);
        }
    }

    private static Vector3 GroundOf(MapEventsView events) => events.Grounds[events.Current!.Grounds[0]].Position.ToGodot();

    private static void PlayUntil(MatchController match, Func<MapEventsView, bool> isThere)
    {
        for (int second = 0; second < 900 && !isThere(match.LastView!.Events!); second++)
        {
            match.RunTicks(TickRate.TicksPerSecond);
        }
    }
}

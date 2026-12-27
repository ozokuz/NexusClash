using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Economy;
using NexusClash.Simulation.Events.Contests;
using NexusClash.Simulation.MapGeneration;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Views;
using NexusClash.World;

namespace NexusClash.Tools;

/// <summary>A shot of each of the other events in the middle of what one does there.</summary>
internal static partial class MapEventStaging
{
    /// <summary>What the id of the event follows in a shot of it while it is open.</summary>
    public const string OpenPrefix = "hud_event_at_";

    /// <summary>Plays each event on from its Call, and returns where to look.</summary>
    private static readonly SortedDictionary<string, Func<MatchController, SideId[], Vector3>> _open = new(StringComparer.Ordinal)
    {
        ["auditor"] = PlayAuditor,
        ["burning_warehouse"] = PlayWarehouse,
        ["company_bankrupt"] = PlayAuction,
        ["company_shops"] = LookAtPlot,
        ["exhibition"] = PlayExhibition,
        [Bridge] = PlayBridge,
        ["locked_crate"] = PlayLockedCrate,
        ["pack_train"] = PlayPackTrain,
        ["pact_of_silence"] = PlayPact,
        ["surveyor"] = PlaySurveyor,
        ["tender"] = PlayTender,
        ["the_company"] = PlayOffer,
    };

    /// <summary>A rival signs, and the viewer still can.</summary>
    private static Vector3 PlayOffer(MatchController match, SideId[] sides)
    {
        Say(match, sides[1], 1);
        match.RunTicks(2 * TickRate.TicksPerSecond);
        return PlacesOf(match)[0];
    }

    /// <summary>What the Company built beside the viewer's HQ.</summary>
    private static Vector3 LookAtPlot(MatchController match, SideId[] sides)
    {
        match.RunTicks(4 * TickRate.TicksPerSecond);
        return match.LastView!.Events!.Story!.Plots.First(plot => plot.Land == sides[0]).Center.ToGodot();
    }

    private static Vector3 PlayAuction(MatchController match, SideId[] sides)
    {
        Say(match, sides[1], 0);
        Say(match, sides[0], 1);
        return LookAtPlot(match, sides);
    }

    private static void Say(MatchController match, SideId side, int choice) => match.Submit(MatchOrder.ChooseAtEvent(side, match.LastView!.Events!.Current!.Id, choice, default));

    private static Vector3 PlayAuditor(MatchController match, SideId[] sides)
    {
        match.RunTicks(TickRate.TicksPerSecond);
        DefinitionId good = ((HoldLeastView)Contest(match)).Good!.Value;
        MatchStaging.SetGoods(match, sides[0], [new GoodAmount(good, 34)]);
        MatchStaging.SetGoods(match, sides[1], [new GoodAmount(good, 12)]);
        match.RunTicks(TickRate.TicksPerSecond);
        return match.LastView!.Units.First(unit => unit.Definition.Value == "auditor").Position.ToGodot();
    }

    private static Vector3 PlayLockedCrate(MatchController match, SideId[] sides)
    {
        Vector3 place = PlacesOf(match)[0];
        SendTo(match, sides[0], 0, place, 1);
        SendTo(match, sides[1], 2, place, 1);
        PlayUntilContest(match, contest => ((SealedBidView)contest).Tests.Count(test => test.Seconds >= 40) == 2);
        match.Submit(MatchOrder.BidAtEvent(sides[0], match.LastView!.Events!.Current!.Id, Credits.Of(230)));
        match.RunTicks(TickRate.TicksPerSecond);
        return place;
    }

    private static Vector3 PlaySurveyor(MatchController match, SideId[] sides)
    {
        Vector3[] places = PlacesOf(match);
        for (int spot = 0; spot < places.Length; spot++)
        {
            SendTo(match, sides[spot % 2], spot, places[spot], 1);
        }

        SendTo(match, sides[1], 0, places[0], 1);
        PlayUntilContest(match, contest => ((PlantStakesView)contest).Stakes[1].IsPlanted);
        return places[1];
    }

    private static Vector3 PlayTender(MatchController match, SideId[] sides)
    {
        Vector3 place = PlacesOf(match)[0];
        match.RunTicks(5 * TickRate.TicksPerSecond);
        EntityId id = match.LastView!.Events!.Current!.Id;
        match.Submit(MatchOrder.BidAtEvent(sides[1], id, Credits.Of(1900)));
        match.Submit(MatchOrder.BidAtEvent(sides[0], id, Credits.Of(1650)));
        PlayUntilContest(match, contest => ((LowestOfferView)contest).IsDelivering);
        foreach (GoodAmount want in new[] { new GoodAmount(new DefinitionId("rations"), 20), new GoodAmount(new DefinitionId("clothes"), 10) })
        {
            MatchStaging.SetGoods(match, sides[0], [new GoodAmount(new DefinitionId("rations"), 30), new GoodAmount(new DefinitionId("clothes"), 10)]);
            match.Submit(MatchOrder.DeliverToEvent(sides[0], WorkersAt(match, sides[0], place, 2), id, want.Good));
        }

        match.RunTicks(45 * TickRate.TicksPerSecond);
        return place;
    }

    private static Vector3 PlayExhibition(MatchController match, SideId[] sides)
    {
        Vector3 place = PlacesOf(match)[0];
        WorkersAt(match, sides[0], place, 1);
        MatchStaging.SetGoods(match, sides[1], [new GoodAmount(new DefinitionId("glass"), 10)]);
        match.Submit(MatchOrder.DeliverToEvent(sides[1], WorkersAt(match, sides[1], place, 1), match.LastView!.Events!.Current!.Id, new DefinitionId("glass")));
        PlayUntilContest(match, contest => ((ShowInSecretView)contest).Crates.Count > 0);
        return place;
    }

    /// <summary>A match on High ground: the closed Ramp with most of the work done.</summary>
    private static Vector3 PlayBridge(MatchController match, SideId[] sides)
    {
        Vector3 foot = PlacesOf(match)[0];
        MapTerrain terrain = match.Map!.Terrain;
        terrain.TryWorldToCell(foot.ToNumerics(), out int x, out int z);
        MapRamp ramp = terrain.Ramps.First(each => each.Contains(x, z));
        EntityId id = match.LastView!.Events!.Current!.Id;
        foreach ((SideId side, string good, int amount) in new[] { (sides[0], "planks", 24), (sides[1], "metal", 12), (sides[1], "planks", 8) })
        {
            MatchStaging.SetGoods(match, side, [new GoodAmount(new DefinitionId(good), amount)]);
            EntityId[] workers = [.. Enumerable.Range(0, 3).Select(_ => MatchStaging.SpawnUnit(match, side, new DefinitionId("worker"), ramp.BottomLanding(terrain).ToGodot()))];
            match.Submit(MatchOrder.DeliverToEvent(side, workers, id, new DefinitionId(good)));
            match.RunTicks(35 * TickRate.TicksPerSecond);
        }

        // It lies near the edge of the Map, where the camera can't go on to the side.
        return foot - _besideTheCard + new Vector3(0f, 0f, -9f);
    }

    private static Vector3 PlayPact(MatchController match, SideId[] sides)
    {
        WorkersAt(match, sides[0], PlacesOf(match)[0], 1);
        match.RunTicks(5 * TickRate.TicksPerSecond);
        match.Submit(MatchOrder.SetSellLine(sides[0], ((KeepSilentView)Contest(match)).Good!.Value, 60, Credits.Of(1)));
        match.RunTicks(60 * TickRate.TicksPerSecond);
        return PlacesOf(match)[0];
    }

    private static Vector3 PlayPackTrain(MatchController match, SideId[] sides)
    {
        Vector3 place = PlacesOf(match)[0];
        DefinitionId grain = new("grain");
        DefinitionId rations = new("rations");
        MatchStaging.SetGoods(match, sides[0], [new GoodAmount(grain, 30), new GoodAmount(rations, 6)]);
        MatchStaging.SetGoods(match, sides[1], [new GoodAmount(rations, 30)]);
        for (int beast = 0; beast < 6; beast++)
        {
            SendTo(match, sides[beast % 2], (beast % 2 == 0 ? 3 * 12 : 0) + beast, place, 1);
        }

        match.RunTicks(12 * TickRate.TicksPerSecond);
        return place;
    }

    private static Vector3 PlayWarehouse(MatchController match, SideId[] sides)
    {
        Vector3 place = PlacesOf(match)[0];
        EntityId id = match.LastView!.Events!.Current!.Id;
        match.Submit(MatchOrder.FetchFromEvent(sides[0], WorkersAt(match, sides[0], place, 4), id, 1));
        match.Submit(MatchOrder.FetchFromEvent(sides[1], WorkersAt(match, sides[1], place, 3), id, 0));
        match.RunTicks(26 * TickRate.TicksPerSecond);
        return place;
    }

    private static ContestView Contest(MatchController match) => match.LastView!.Events!.Current!.Contest!;

    private static Vector3[] PlacesOf(MatchController match) => [.. match.LastView!.Events!.Current!.Grounds.Select(ground => match.LastView!.Events!.Grounds[ground].Position.ToGodot())];

    /// <summary>Puts <paramref name="count"/> Workers of <paramref name="side"/> down near <paramref name="place"/>, each Side on its own edge.</summary>
    private static EntityId[] WorkersAt(MatchController match, SideId side, Vector3 place, int count) =>
        [.. Enumerable.Range(0, count).Select(n => MatchStaging.SpawnUnit(match, side, new DefinitionId("worker"), place + new Vector3(((int)side * 3f) - 4f, 0f, n + 3f)))];

    private static void SendTo(MatchController match, SideId side, int spot, Vector3 place, int count) =>
        match.Submit(MatchOrder.AttendEvent(side, WorkersAt(match, side, place, count), match.LastView!.Events!.Current!.Id, spot));

    private static void PlayUntilContest(MatchController match, Func<ContestView, bool> isThere)
    {
        for (int second = 0; second < 300 && match.LastView!.Events!.Current is not null && !isThere(Contest(match)); second++)
        {
            match.RunTicks(TickRate.TicksPerSecond);
        }
    }
}

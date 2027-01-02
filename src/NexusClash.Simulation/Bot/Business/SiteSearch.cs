using System;
using System.Collections.Generic;
using System.Linq;
using System.Collections.Immutable;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Economy;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;

namespace NexusClash.Simulation.Bot.Business;

/// <summary>
/// The places for one building of a Bot in business, best first. Whether the match lets it build on one takes long to find out, as a way between the HQs has
/// to stay open, so a search asks for a few places in each decision and goes on in the next.
/// </summary>
internal sealed class SiteSearch
{
    private const int DepositsTried = 5;
    private const int FillSitesTried = 16;

    private static readonly ImmutableArray<float> _stationRadii = [3.5f, 5f, 7f];

    private readonly List<(double Score, BuildPlacement Placement)> _places = [];
    private int _next;

    /// <summary>True in the second round, for places whose ground has to be cleared first: it comes when there is no other.</summary>
    private bool _mayClear;

    private SiteSearch(BuildingRecord building) => Building = building;

    public BuildingRecord Building { get; }

    /// <summary>True once no place is left to try.</summary>
    public bool IsExhausted => _next >= _places.Count;

    /// <summary>The place that is tried next.</summary>
    public BuildPlacement Next => _places[_next].Placement;

    /// <summary>What a Station at <see cref="Next"/> would give its Workers to do.</summary>
    public Job? StationJobAtNext(BusinessWorld world, OwnBase home)
    {
        Vector3 center = world.Match.BuildGrid.CenterOf(Building, Next);
        return JobBook.StationJob(world, home, EntityId.None, Building, center, FreightAt(world, home, center), 1);
    }

    /// <summary>Tries up to <paramref name="most"/> places and says which the match allows; null when none of them, so far.</summary>
    public BuildPlacement? Find(BusinessWorld world, OwnBase home, int most)
    {
        PlacementPurpose purpose = Building.NeedsClaim && world.Economy.Land != null ? PlacementPurpose.Stake : PlacementPurpose.Site;
        for (int tried = 0; tried < most && (!IsExhausted || GoesOnUnderPieces(world, home)); tried++)
        {
            PlacementCheck check = _mayClear ? BotWorld.OutOfRings(world.Match.CheckPlacement(home.Side, Building.Id, Next, purpose)) : BotWorld.CheckOpenGround(world.Match, home.Side, Building.Id, Next, purpose);
            if (check.IsValid || check.Rejection == PlacementRejection.InsufficientResources)
            {
                return Next;
            }

            _next++;
            if (check.Rejection is not (PlacementRejection.ClosesLastWay or PlacementRejection.None))
            {
                // Only the search for a way takes long.
                tried--;
            }
        }

        return null;
    }

    /// <summary>Starts on the places it passed over because pieces of a fill stand there, those that take least to clear first; false when there are none.</summary>
    private bool GoesOnUnderPieces(BusinessWorld world, OwnBase home)
    {
        if (_mayClear || !world.Match.HasFills)
        {
            return false;
        }

        _mayClear = true;
        List<(float Seconds, double Score, BuildPlacement Placement)> covered = [];
        foreach ((double score, BuildPlacement placement) in _places)
        {
            if (world.Match.SecondsToClear(home.Side, Building.Id, placement) is > 0f and float seconds)
            {
                covered.Add((seconds, score, placement));
            }
        }

        _places.Clear();
        _next = 0;
        foreach ((float _, double score, BuildPlacement placement) in covered.OrderBy(place => place.Seconds))
        {
            _places.Add((score, placement));
        }

        return _places.Count > 0;
    }

    /// <summary>Goes on to the next place: this one turned out not to do.</summary>
    public void Skip() => _next++;

    /// <summary>Places for a Station near the Deposits its Side knows and gathers at nowhere yet, those with the shortest ways first.</summary>
    public static SiteSearch ForStation(BusinessWorld world, OwnBase home, BuildingRecord station)
    {
        SiteSearch search = new(station);
        List<(float Way, DepositState Deposit)> free = [];
        foreach (DepositState deposit in world.Match.Deposits)
        {
            if (deposit.IsInMapFill || !deposit.IsForStations || !station.GathersAt(deposit.Good) || !home.Knows(deposit) || !world.Match.IsGatherableBy(home.Side, deposit)
                || home.Buildings.Exists(other => home.RecordOf(other).StationGood == station.StationGood && world.Match.IsInStationReach(other.Position, deposit)))
            {
                continue;
            }

            float way = home.FromHq(deposit);
            if (way <= world.Rules.Reach)
            {
                free.Add((way, deposit));
            }
        }

        free.Sort((a, b) => a.Way != b.Way ? a.Way.CompareTo(b.Way) : a.Deposit.Id.CompareTo(b.Deposit.Id));
        HashSet<BuildPlacement> seen = [];
        for (int i = 0; i < free.Count && i < DepositsTried; i++)
        {
            foreach (float radius in _stationRadii)
            {
                for (int step = 0; step < 8; step++)
                {
                    Vector3 point = BotWorld.OnRing(free[i].Deposit.Position, step * (float)(SimMath.Pi / 4d), radius);
                    BuildPlacement placement = world.Match.BuildGrid.Near(station, point);
                    Vector3 center = world.Match.BuildGrid.CenterOf(station, placement);
                    if (!seen.Add(placement) || JobBook.StationJob(world, home, EntityId.None, station, center, FreightAt(world, home, center), 1) is not Job job)
                    {
                        continue;
                    }

                    // The second pair of hands counts too: a lone Deposit soon gets crowded.
                    double pace = job.Paces[0].PerMinute * SimMath.Min(job.Most, world.Rules.StationHands);
                    search._places.Add((world.Outlook.ValueOf(job.Paces[0].Good, pace) - (job.Freight * SimMath.Min(job.Most, world.Rules.StationHands)), placement));
                }
            }
        }

        search.AddInFill(world, home);
        search.Sort();
        return search;
    }

    /// <summary>Adds the best places for a Station among the pieces of a fill that no other Station of its Side has in reach.</summary>
    private void AddInFill(BusinessWorld world, OwnBase home)
    {
        BotFillGround? ground = home.Fill;
        if (ground == null || !world.Match.Environment.Fills.Any(fill => fill is { IsGathered: true, CoversMap: true } && Building.GathersAt(fill.Good)))
        {
            return;
        }

        List<Vector3> others = home.Buildings.FindAll(other => home.RecordOf(other).StationGood == Building.StationGood).ConvertAll(other => other.Position);
        for (int pass = 0; pass < 2 && _places.Count == 0; pass++)
        {
            foreach (StationSite site in StationSites.Find(
                world.Match, ground, home.Hq!, Building, home.WorkerReach, mayClear: pass == 1, piece => others.Exists(other => world.Match.IsInStationReach(other, piece)), world.Rules.Reach, FillSitesTried))
            {
                if (JobBook.StationJob(world, home, EntityId.None, Building, site.Position, FreightAt(world, home, site.Position), 1) is Job job)
                {
                    // What is within reach later counts too, which the job there is now doesn't tell.
                    int hands = SimMath.Min(job.Most, world.Rules.StationHands);
                    double lasts = SimMath.Clamp(((float)site.Score / world.Match.Definitions.BotTuning.FillStationMeters) + 1f, 0.1f, 1f);
                    _places.Add(((world.Outlook.ValueOf(job.Paces[0].Good, job.Paces[0].PerMinute * hands) - (job.Freight * hands)) * lasts, site.Placement));
                }
            }
        }
    }

    /// <summary>
    /// Places for anything else: on the Deposits <paramref name="recipe"/> runs on, or near the HQ, beside what makes its inputs and away from smoke.
    /// </summary>
    public static SiteSearch ForBuilding(BusinessWorld world, OwnBase home, BuildingRecord building, FactoryRecipeRecord? recipe)
    {
        SiteSearch search = new(building);
        if (home.Hq == null)
        {
            return search;
        }

        if (recipe?.OnDeposit is DefinitionId vent)
        {
            foreach (DepositState deposit in world.Match.Deposits)
            {
                float way = deposit.PlaceGood == vent && home.Knows(deposit) ? home.FromHq(deposit) : float.PositiveInfinity;
                if (way <= world.Rules.Reach)
                {
                    search._places.Add((-way, world.Match.BuildGrid.Near(building, deposit.Position)));
                }
            }

            search.Sort();
            return search;
        }

        search.AddBeside(world, home, recipe);
        search.Sort();
        return search;
    }

    /// <summary>What each piece costs on its way from <paramref name="point"/> to the HQ, as near as the Bot can tell.</summary>
    public static double FreightAt(BusinessWorld world, OwnBase home, Vector3 point)
    {
        const int WayPerMeter = 10;
        float way = home.FromHq(point);
        return world.Economy.Freight is FreightRecord freight && !float.IsInfinity(way) ? BusinessWorld.ToDouble(freight.CostOf((int)(way * WayPerMeter))) : 0d;
    }

    /// <summary>Adds the places flush with each building of <paramref name="home"/> and a lane away from it.</summary>
    private void AddBeside(BusinessWorld world, OwnBase home, FactoryRecipeRecord? recipe)
    {
        float lane = world.Rules.LaneMeters;
        Vector2 size = BuildGrid.FootprintOf(Building, BuildRotation.Deg0);
        HashSet<BuildPlacement> seen = [];
        foreach (BuildingState other in home.Buildings)
        {
            if (BotWorld.HorizontalDistance(other.Position, home.Hq!.Position) > world.Rules.SiteMetersFromHq)
            {
                continue;
            }

            foreach (float gap in (ReadOnlySpan<float>)[0f, lane, lane * 2f])
            {
                float reachX = ((other.Footprint.X + size.X) * 0.5f) + gap;
                float reachZ = ((other.Footprint.Y + size.Y) * 0.5f) + gap;
                for (int slide = -1; slide <= 1; slide++)
                {
                    float slideX = slide * SimMath.Abs(other.Footprint.X - size.X) * 0.5f;
                    float slideZ = slide * SimMath.Abs(other.Footprint.Y - size.Y) * 0.5f;
                    foreach (Vector3 offset in (ReadOnlySpan<Vector3>)[new(reachX, 0f, slideZ), new(-reachX, 0f, slideZ), new(slideX, 0f, reachZ), new(slideX, 0f, -reachZ)])
                    {
                        BuildPlacement placement = world.Match.BuildGrid.Near(Building, other.Position + offset);
                        if (seen.Add(placement))
                        {
                            _places.Add((ScoreOf(world, home, recipe, world.Match.BuildGrid.CenterOf(Building, placement), size), placement));
                        }
                    }
                }
            }
        }
    }

    /// <summary>How good a place is in metres of way it is worth: neighbours that save input count for it, smoke and crowding against it.</summary>
    private double ScoreOf(BusinessWorld world, OwnBase home, FactoryRecipeRecord? recipe, Vector3 center, Vector2 size)
    {
        double score = -BotWorld.HorizontalDistance(center, home.Hq!.Position);
        int good = 0;
        foreach (BuildingState other in home.Buildings)
        {
            if (!BuildGridTouch.Touches(center, size, other.Position, other.Footprint))
            {
                continue;
            }

            BuildingRecord record = home.RecordOf(other);
            score -= world.Rules.CrowdMeters;
            score -= world.Economy.Neighbourhood != null && ((record.HasChimney && Building.MindsSmoke) || (record.MindsSmoke && Building.HasChimney)) ? world.Rules.SmokeMeters : 0d;
            FactoryRecipeRecord? running = world.Match.ActiveRecipeOf(other);
            bool helps = SharesGood(GoodNeighbours.MadeBy(record, running), recipe?.Inputs ?? []) || SharesGood(recipe?.Outputs ?? [], running?.Inputs ?? []);
            good += helps ? 1 : 0;
        }

        return score + (SimMath.Min(good, world.Economy.Neighbourhood?.MostGoodNeighbours ?? 0) * world.Rules.GoodNeighbourMeters);
    }

    private static bool SharesGood(GoodAmounts made, GoodAmounts used)
    {
        foreach (GoodAmount amount in made)
        {
            if (used[amount.Good] > 0)
            {
                return true;
            }
        }

        return false;
    }

    private void Sort() => _places.Sort((a, b) =>
    {
        int byScore = b.Score.CompareTo(a.Score);
        int byX = byScore != 0 ? byScore : a.Placement.GridX.CompareTo(b.Placement.GridX);
        return byX != 0 ? byX : a.Placement.GridZ.CompareTo(b.Placement.GridZ);
    });
}

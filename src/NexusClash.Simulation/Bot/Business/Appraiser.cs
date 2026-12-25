using System;
using System.Collections.Generic;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Economy;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Units;

namespace NexusClash.Simulation.Bot.Business;

/// <summary>
/// Works out what an <see cref="Idea"/> costs and what it adds a minute: the best that all Workers together can do with it, less the best they can do
/// without it (<see cref="WorkPlan"/>).
/// </summary>
internal sealed class Appraiser
{
    private readonly List<Job> _jobs = [];
    private readonly List<Job> _tried = [];
    private readonly Dictionary<DefinitionId, SiteSearch> _stations = [];

    /// <summary>The Station of each kind that could be built next, in the order of the catalogue: which of them get the last free Claims depends on it.</summary>
    private readonly SortedList<int, (Job Job, double Cost)> _openings = [];
    private IReadOnlyList<Pace> _always = [];
    private int[] _handsOf = [];
    private WorkPlan? _plan;
    private double _now;

    /// <summary>Looks for places anew the next time a Station is thought of.</summary>
    public void Forget() => _stations.Clear();

    /// <summary>Takes stock of the bases before the ideas of one decision, with what is used up whatever anyone does and what comes of its projects.</summary>
    public void Open(BusinessWorld world, IReadOnlyList<Pace> always, IReadOnlyList<Project> projects)
    {
        _always = always;
        _plan ??= new WorkPlan(world.Outlook);
        _jobs.Clear();
        foreach (OwnBase home in world.Bases)
        {
            JobBook.AddJobs(world, home, planned: true, _jobs);
        }

        foreach (Project project in projects)
        {
            if (project.Idea.Job is Job job)
            {
                _jobs.RemoveAll(known => !known.Building.IsNone && known.Building == project.Idea.Target);
                _jobs.Add(job);
            }
        }

        _handsOf = FutureHands(world);
        _now = ValueWith(_jobs);
    }

    /// <summary><paramref name="idea"/> with its cost and gain; null when nothing can come of it.</summary>
    public Idea? Weigh(BusinessWorld world, OwnBase home, Idea idea) => idea.Kind switch
    {
        IdeaKind.Build => WeighBuilding(world, home, idea),
        IdeaKind.Enlarge => WeighEnlarging(world, home, idea),
        IdeaKind.Switch => WeighSwitch(world, home, idea),
        _ => WeighHire(world, home, idea),
    };

    /// <summary>The Worker that <paramref name="building"/> makes; null when it makes none.</summary>
    public static UnitRecord? Makes(BusinessWorld world, OwnBase home, BuildingRecord building)
    {
        foreach (DefinitionId id in building.Produces)
        {
            if (world.Match.Definitions.GetUnit(id) is { Gathering: not null, CanBuild: true } unit && home.Workers.Exists(worker => worker.Definition == id))
            {
                return unit;
            }
        }

        return null;
    }

    /// <summary>The Workers each base will have soon, by the number of its Side.</summary>
    private static int[] FutureHands(BusinessWorld world)
    {
        int[] hands = new int[SideIds.All.Count];
        foreach (OwnBase home in world.Bases)
        {
            int coming = home.Buildings.Exists(building => home.RecordOf(building).Arrivals != null) ? RoomSoon(world, home) - world.Match.UnitCountOf(home.Side) : 0;
            hands[(int)home.Side] = home.Workers.Count + SimMath.Clamp(coming, 0, world.Rules.ArrivalsExpected);
        }

        return hands;
    }

    /// <summary>The Unit cap of <paramref name="home"/> once what it builds is finished.</summary>
    private static int RoomSoon(BusinessWorld world, OwnBase home)
    {
        int room = world.Match.UnitCapOf(home.Side);
        foreach (BuildingState building in home.Buildings)
        {
            room += building.IsUnderConstruction ? home.RecordOf(building).Housing : 0;
        }

        return SimMath.Min(room, home.Faction.UnitCap);
    }

    private double ValueWith(List<Job> jobs)
    {
        _plan!.Open(jobs, _always);
        _plan.Fill(_handsOf);
        return _plan.Value;
    }

    private Idea? WeighBuilding(BusinessWorld world, OwnBase home, Idea idea)
    {
        BuildingRecord building = idea.Building!;
        Idea priced = idea with { Goods = building.Cost, Cost = world.CostOf(home, building.Cost) };
        if (building.HeroHome != null)
        {
            // What a Hero is worth differs from one to the next and is nothing a plan for Workers can tell.
            return priced with { Fee = building.Credits, Cost = priced.Cost + building.Credits, Gain = world.Rules.HeroGain };
        }

        if (building.Housing > 0 || building.IsProductionBuilding)
        {
            return WeighPeople(world, home, priced);
        }

        Job? job;
        if (building.StationGood != null)
        {
            if (!_stations.TryGetValue(building.Id, out SiteSearch? search))
            {
                search = SiteSearch.ForStation(world, home, building);
                _stations.Add(building.Id, search);
            }

            job = search.IsExhausted ? null : search.StationJobAtNext(world, home);
        }
        else
        {
            // On a Deposit it is far from home, everywhere else there is room by the HQ.
            double freight = idea.Recipe!.OnDeposit != null ? SiteSearch.FreightAt(world, home, DepositFor(world, home, idea.Recipe)) : world.Rules.HomeFreightHundredths / 100d;
            job = double.IsNaN(freight) ? null : JobBook.FactoryJob(world, home, EntityId.None, building, idea.Recipe, freight, 1d, 1, []);
        }

        if (job == null)
        {
            _openings.Remove(PlaceOf(world, building));
            return null;
        }

        if (building.StationGood != null)
        {
            _openings[PlaceOf(world, building)] = (job, priced.Cost);
        }

        return priced with { Gain = GainWith(job, null), Job = job };
    }

    /// <summary>Where <paramref name="building"/> stands in the catalogue.</summary>
    private static int PlaceOf(BusinessWorld world, BuildingRecord building)
    {
        ValueList<BuildingRecord> all = world.Match.Definitions.Buildings;
        for (int i = 0; i < all.Count; i++)
        {
            if (all[i].Id == building.Id)
            {
                return i;
            }
        }

        return all.Count;
    }

    /// <summary>Where the nearest free Deposit for <paramref name="recipe"/> is; nowhere when the Bot knows none.</summary>
    private static System.Numerics.Vector3 DepositFor(BusinessWorld world, OwnBase home, FactoryRecipeRecord recipe)
    {
        System.Numerics.Vector3 nearest = new(float.NaN);
        float least = world.Rules.Reach;
        foreach (DepositState deposit in world.Match.Deposits)
        {
            if (deposit.Good == recipe.OnDeposit && home.Knows(deposit) && !home.Buildings.Exists(building => BotWorld.HorizontalSqrDistance(building.Position, deposit.Position) < 4f)
                && home.FromHq(deposit.Position) is float way && way < least)
            {
                (nearest, least) = (deposit.Position, way);
            }
        }

        return nearest;
    }

    /// <summary>What more Workers bring, who come slowly and eat.</summary>
    private Idea? WeighPeople(BusinessWorld world, OwnBase home, Idea idea)
    {
        BuildingRecord building = idea.Building!;
        int more;
        if (building.Housing > 0)
        {
            more = SimMath.Min(building.Housing, home.Faction.UnitCap - RoomSoon(world, home));
        }
        else
        {
            more = home.Buildings.Exists(other => other.Definition == building.Id) ? 0 : SimMath.Min(world.Rules.TrainedWorkers, world.Match.UnitCapOf(home.Side) - world.Match.UnitCountOf(home.Side));
            if (more > 0 && Makes(world, home, building) is UnitRecord worker)
            {
                idea = idea with { Cost = idea.Cost + (world.CostOf(home, worker.BuildCost) * more) };
            }
        }

        if (more <= 0)
        {
            return null;
        }

        (double gain, double cost) = GainOfHands(world, home, more);
        return idea with { Gain = gain * (world.Rules.NewcomersPerMille / 1000d), Cost = idea.Cost + cost };
    }

    private Idea? WeighHire(BusinessWorld world, OwnBase home, Idea idea)
    {
        if (Makes(world, home, idea.Building!) is not UnitRecord worker || !world.Match.HasRoomFor(home.Side, worker.HalfPlaces))
        {
            return null;
        }

        (double gain, double cost) = GainOfHands(world, home, 1);
        return idea with { Goods = worker.BuildCost, Cost = world.CostOf(home, worker.BuildCost) + cost, Gain = gain };
    }

    /// <summary>
    /// What <paramref name="more"/> Workers add, and what the Stations cost that it would still build for them: without those there would be no work for new people, and
    /// without the people no use for the Stations.
    /// </summary>
    private (double Gain, double Cost) GainOfHands(BusinessWorld world, OwnBase home, int more)
    {
        _tried.Clear();
        _tried.AddRange(_jobs);
        int free = world.FreeClaimsOf(home.Side);
        foreach ((Job job, double _) in _openings.Values)
        {
            if (free-- > 0 && job.Side == home.Side)
            {
                _tried.Add(job);
            }
        }

        double before = ValueWith(_tried);
        _handsOf[(int)home.Side] += more;
        double gain = ValueWith(_tried) - before;
        double cost = 0d;
        for (int i = _jobs.Count; i < _tried.Count; i++)
        {
            foreach ((Job job, double price) in _openings.Values)
            {
                cost += _tried[i] == job ? price * SimMath.Min(1d, (double)_plan!.Hands[i] / job.Most) : 0d;
            }
        }

        if (home.Faction.Upkeep is UpkeepRecord upkeep && world.Outlook.IndexOf(upkeep.Good) is >= 0 and int food)
        {
            double price = SimMath.Max(world.Outlook.Market.Goods[food].Price, world.Outlook.PriceAt(food, _plan!.PaceOf(food)));
            gain -= price * more / upkeep.UnitsPerGood * 60d / world.Economy.SettlementSeconds;
        }

        _handsOf[(int)home.Side] -= more;
        return (gain, cost);
    }

    private Idea? WeighEnlarging(BusinessWorld world, OwnBase home, Idea idea)
    {
        BiggerRecord rules = world.Economy.Bigger!;
        if (!world.Match.TryGetBuilding(idea.Target, out BuildingState building) || JobBook.JobIn(world, home, building, rules.Times, null) is not Job bigger)
        {
            return null;
        }

        GoodAmounts goods = rules.GoodsFor(idea.Building!);
        // While it is closed it brings nothing.
        double lost = LostWithout(idea.Target) * rules.Seconds / 60d;
        return idea with { Goods = goods, Fee = rules.Credits, Cost = world.CostOf(home, goods) + rules.Credits + lost, Gain = GainWith(bigger, idea.Target), Job = bigger };
    }

    private Idea? WeighSwitch(BusinessWorld world, OwnBase home, Idea idea)
    {
        if (!world.Match.TryGetBuilding(idea.Target, out BuildingState building)
            || JobBook.JobIn(world, home, building, world.Match.TimesOf(building), idea.Recipe) is not Job other)
        {
            return null;
        }

        double lost = LostWithout(idea.Target) * world.Match.Mode.RecipeSwitchSeconds / 60d;
        return idea with { Cost = lost + world.Rules.SwitchBother, Gain = GainWith(other, idea.Target) };
    }

    /// <summary>What all the work brings more with <paramref name="job"/>, in place of the one in building <paramref name="instead"/> if there is one.</summary>
    private double GainWith(Job job, EntityId? instead)
    {
        _tried.Clear();
        foreach (Job known in _jobs)
        {
            if (known.Building != instead)
            {
                _tried.Add(known);
            }
        }

        _tried.Add(job);
        return ValueWith(_tried) - _now;
    }

    private double LostWithout(EntityId building)
    {
        _tried.Clear();
        _tried.AddRange(_jobs.FindAll(job => job.Building != building));
        return SimMath.Max(0d, _now - ValueWith(_tried));
    }
}

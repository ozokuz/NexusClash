using System;
using System.Collections.Generic;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Economy;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Units;

namespace NexusClash.Simulation.Bot.Business;

/// <summary>
/// Grows the bases of a Bot in business. It goes through everything it could build or change, a few ideas in each decision, works out what each would add a
/// minute with the Workers it has, and does the one that pays for itself soonest. A stake is only set for something it can pay for now, and
/// is pulled out again when that has changed.
/// </summary>
internal sealed class GrowthDirector
{
    private readonly WorkDirector _work;
    private readonly List<Idea> _ideas = [];
    private readonly List<Job> _jobs = [];
    private readonly List<Job> _tried = [];
    private readonly Dictionary<DefinitionId, SiteSearch> _stations = [];
    private readonly Dictionary<Idea, double> _unlucky = [];
    private WorkPlan? _plan;
    private int _next;
    private Idea? _best;
    private Idea? _bestInReach;
    private Idea? _bestWithoutClaim;
    private Project? _project;

    public GrowthDirector(WorkDirector work) => _work = work;

    /// <summary>What the best thing it could still do for its bases brings a minute for each Credit; 0 when nothing is worth it.</summary>
    public double BestReturn { get; private set; }

    /// <summary>What it is about to pay for; 0 while it has nothing in hand.</summary>
    public double Committed => _project == null ? 0d : _project.Idea.Cost;

    /// <summary>Has the bases keep the Goods for what it is about to build.</summary>
    public void Reserve(BusinessWorld world)
    {
        if (_project != null)
        {
            world.Home.Keep(_project.Idea.Goods);
        }
    }

    public void Tick(BusinessWorld world, IReadOnlyList<Pace> always)
    {
        ClearAway(world);
        if (_project != null)
        {
            _project = Continue(world, _project);
            return;
        }

        if (_next >= _ideas.Count)
        {
            Decide(world);
            Collect(world);
            return;
        }

        _plan ??= new WorkPlan(world.Outlook);
        _jobs.Clear();
        foreach (OwnBase home in world.Bases)
        {
            JobBook.AddJobs(world, home, planned: true, _jobs);
        }

        int[] hands = FutureHands(world);
        double now = ValueWith(_jobs, hands, always);
        for (int i = 0; i < world.Rules.IdeasPerDecision && _next < _ideas.Count; i++, _next++)
        {
            Weigh(world, _ideas[_next], now, hands, always);
        }
    }

    /// <summary>The Workers each base will have soon, by the number of its Side.</summary>
    private static int[] FutureHands(BusinessWorld world)
    {
        const int Soon = 4;
        int[] hands = new int[SideIds.All.Count];
        foreach (OwnBase home in world.Bases)
        {
            int coming = home.Buildings.Exists(building => home.RecordOf(building).Arrivals != null) ? RoomSoon(world, home) - world.Match.UnitCountOf(home.Side) : 0;
            hands[(int)home.Side] = home.Workers.Count + SimMath.Clamp(coming, 0, Soon);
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

    private double ValueWith(List<Job> jobs, int[] hands, IReadOnlyList<Pace> always)
    {
        _plan!.Open(jobs, always);
        _plan.Fill(hands);
        return _plan.Value;
    }

    /// <summary>Lists everything there is to think about.</summary>
    private void Collect(BusinessWorld world)
    {
        _ideas.Clear();
        _next = 0;
        _best = _bestInReach = _bestWithoutClaim = null;
        OwnBase own = world.Home;
        foreach (DefinitionId id in own.Faction.Buildings)
        {
            BuildingRecord building = world.Match.Definitions.GetBuilding(id);
            if (!building.Buildable || building.IsHq || building.HeroHome != null)
            {
                continue;
            }

            if (building.StationGood != null)
            {
                _stations[id] = SiteSearch.ForStation(world, own, building);
            }

            if (building.StationGood != null || building.Housing > 0 || Makes(world, own, building) != null)
            {
                _ideas.Add(new Idea(IdeaKind.Build, own.Side, building, null, EntityId.None));
            }

            foreach (FactoryRecipeRecord recipe in building.IsAutomaticFactory ? world.Match.Definitions.RecipesOf(id) : [])
            {
                _ideas.Add(new Idea(IdeaKind.Build, own.Side, building, recipe, EntityId.None));
            }
        }

        foreach (OwnBase home in world.Bases)
        {
            foreach (BuildingState building in home.Buildings)
            {
                BuildingRecord record = home.RecordOf(building);
                if (!building.IsOperational || building.Works.IsClosed)
                {
                    continue;
                }

                if (world.Economy.Bigger != null && record.CanBeBigger && !building.Works.IsEnlarged)
                {
                    _ideas.Add(new Idea(IdeaKind.Enlarge, home.Side, record, null, building.Id));
                }

                foreach (FactoryRecipeRecord recipe in building.AutomaticFactory is { IsSwitching: false } ? world.Match.Definitions.RecipesOf(record.Id) : [])
                {
                    if (recipe.OnDeposit == null && recipe.Id != building.AutomaticFactory!.Recipe)
                    {
                        _ideas.Add(new Idea(IdeaKind.Switch, home.Side, record, recipe, building.Id));
                    }
                }

                if (building.ProductionBuilding is { HasActiveBuild: false, Waiting.Count: 0 } && Makes(world, home, record) != null)
                {
                    _ideas.Add(new Idea(IdeaKind.Hire, home.Side, record, null, building.Id));
                }
            }
        }
    }

    /// <summary>The Worker that <paramref name="building"/> makes; null when it makes none.</summary>
    private static UnitRecord? Makes(BusinessWorld world, OwnBase home, BuildingRecord building)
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

    /// <summary>Works out what <paramref name="idea"/> costs and brings, and remembers it when it is the best so far.</summary>
    private void Weigh(BusinessWorld world, Idea idea, double now, int[] hands, IReadOnlyList<Pace> always)
    {
        OwnBase? home = FindBase(world, idea.Side);
        if (home == null || (_unlucky.TryGetValue(idea, out double until) && world.Seconds < until))
        {
            return;
        }

        Idea? weighed = idea.Kind switch
        {
            IdeaKind.Build => WeighBuilding(world, home, idea, now, hands, always),
            IdeaKind.Enlarge => WeighEnlarging(world, home, idea, now, hands, always),
            IdeaKind.Switch => WeighSwitch(world, home, idea, now, hands, always),
            _ => WeighHire(world, home, idea, now, hands, always),
        };
        if (weighed is not { Gain: > 0d } || double.IsInfinity(weighed.Cost) || !PaysOff(world, weighed))
        {
            return;
        }

        bool waitsForClaim = weighed is { Kind: IdeaKind.Build, Building.NeedsClaim: true } && world.Match.ClaimsInUseOf(home.Side) >= world.Match.ClaimsOf(home.Side);
        if (waitsForClaim)
        {
            _bestWithoutClaim = Better(_bestWithoutClaim, weighed);
            return;
        }

        _best = Better(_best, weighed);
        if (weighed.Cost <= world.BasePurse)
        {
            _bestInReach = Better(_bestInReach, weighed);
        }
    }

    private static Idea Better(Idea? known, Idea found) => known == null || found.Return > known.Return ? found : known;

    private static bool PaysOff(BusinessWorld world, Idea idea)
    {
        double seconds = idea.Cost / idea.Gain * 60d;
        return seconds <= world.Character.PaybackSeconds && seconds <= world.SecondsLeft * 0.5d;
    }

    private Idea? WeighBuilding(BusinessWorld world, OwnBase home, Idea idea, double now, int[] hands, IReadOnlyList<Pace> always)
    {
        BuildingRecord building = idea.Building!;
        Idea priced = idea with { Goods = building.Cost, Cost = world.CostOf(home, building.Cost) };
        if (building.Housing > 0 || building.IsProductionBuilding)
        {
            return WeighPeople(world, home, priced, now, hands, always);
        }

        Job? job;
        if (building.StationGood != null)
        {
            SiteSearch search = _stations[building.Id];
            job = search.IsExhausted ? null : search.StationJobAtNext(world, home);
        }
        else
        {
            // On a Deposit it is far from home, everywhere else there is room by the HQ.
            double freight = idea.Recipe!.OnDeposit != null ? SiteSearch.FreightAt(world, home, DepositFor(world, home, idea.Recipe)) : 0.1d;
            job = double.IsNaN(freight) ? null : JobBook.FactoryJob(world, home, EntityId.None, building, idea.Recipe, freight, 1d, 1, []);
        }

        return job == null ? null : priced with { Gain = GainWith(job, null, now, hands, always) };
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
    private Idea? WeighPeople(BusinessWorld world, OwnBase home, Idea idea, double now, int[] hands, IReadOnlyList<Pace> always)
    {
        const double ComeSlowly = 0.6d;
        BuildingRecord building = idea.Building!;
        int more;
        if (building.Housing > 0)
        {
            more = SimMath.Min(building.Housing, home.Faction.UnitCap - RoomSoon(world, home));
        }
        else
        {
            more = home.Buildings.Exists(other => other.Definition == building.Id) ? 0 : SimMath.Min(4, world.Match.UnitCapOf(home.Side) - world.Match.UnitCountOf(home.Side));
            if (more > 0 && Makes(world, home, building) is UnitRecord worker)
            {
                idea = idea with { Cost = idea.Cost + (world.CostOf(home, worker.BuildCost) * more) };
            }
        }

        return more <= 0 ? null : idea with { Gain = GainOfHands(world, home, more, now, hands, always) * ComeSlowly };
    }

    private Idea? WeighHire(BusinessWorld world, OwnBase home, Idea idea, double now, int[] hands, IReadOnlyList<Pace> always)
    {
        if (Makes(world, home, idea.Building!) is not UnitRecord worker || !world.Match.HasRoomFor(home.Side, worker.HalfPlaces))
        {
            return null;
        }

        return idea with { Goods = worker.BuildCost, Cost = world.CostOf(home, worker.BuildCost), Gain = GainOfHands(world, home, 1, now, hands, always) };
    }

    private double GainOfHands(BusinessWorld world, OwnBase home, int more, double now, int[] hands, IReadOnlyList<Pace> always)
    {
        hands[(int)home.Side] += more;
        double gain = ValueWith(_jobs, hands, always) - now;
        hands[(int)home.Side] -= more;
        if (home.Faction.Upkeep is UpkeepRecord upkeep && world.Outlook.IndexOf(upkeep.Good) is >= 0 and int food)
        {
            gain -= world.Outlook.PriceAt(food, _plan!.PaceOf(food)) * more / upkeep.UnitsPerGood * 60d / world.Economy.SettlementSeconds;
        }

        return gain;
    }

    private Idea? WeighEnlarging(BusinessWorld world, OwnBase home, Idea idea, double now, int[] hands, IReadOnlyList<Pace> always)
    {
        BiggerRecord rules = world.Economy.Bigger!;
        if (!world.Match.TryGetBuilding(idea.Target, out BuildingState building) || JobBook.JobIn(world, home, building, rules.Times, null) is not Job bigger)
        {
            return null;
        }

        GoodAmounts goods = rules.GoodsFor(idea.Building!);
        // While it is closed it brings nothing.
        double lost = LostWithout(idea.Target, now, hands, always) * rules.Seconds / 60d;
        return idea with { Goods = goods, Fee = rules.Credits, Cost = world.CostOf(home, goods) + rules.Credits + lost, Gain = GainWith(bigger, idea.Target, now, hands, always) };
    }

    private Idea? WeighSwitch(BusinessWorld world, OwnBase home, Idea idea, double now, int[] hands, IReadOnlyList<Pace> always)
    {
        const double Bother = 40d;
        if (!world.Match.TryGetBuilding(idea.Target, out BuildingState building)
            || JobBook.JobIn(world, home, building, world.Match.TimesOf(building), idea.Recipe) is not Job other)
        {
            return null;
        }

        double lost = LostWithout(idea.Target, now, hands, always) * world.Match.Mode.RecipeSwitchSeconds / 60d;
        return idea with { Cost = lost + Bother, Gain = GainWith(other, idea.Target, now, hands, always) };
    }

    /// <summary>What all the work brings more with <paramref name="job"/>, in place of the one in building <paramref name="instead"/> if there is one.</summary>
    private double GainWith(Job job, EntityId? instead, double now, int[] hands, IReadOnlyList<Pace> always)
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
        return ValueWith(_tried, hands, always) - now;
    }

    private double LostWithout(EntityId building, double now, int[] hands, IReadOnlyList<Pace> always)
    {
        _tried.Clear();
        _tried.AddRange(_jobs.FindAll(job => job.Building != building));
        return SimMath.Max(0d, now - ValueWith(_tried, hands, always));
    }

    /// <summary>Starts on the best idea of the round that just ended.</summary>
    private void Decide(BusinessWorld world)
    {
        const double WorthWaiting = 1.6d;
        Idea? best = _best;
        if (_bestWithoutClaim != null && CharterFor(world, _bestWithoutClaim) is Idea charter && (best == null || charter.Return > best.Return))
        {
            best = charter;
            _bestInReach = charter.Cost <= world.BasePurse ? charter : _bestInReach;
        }

        BestReturn = best?.Return ?? 0d;
        if (best == null)
        {
            return;
        }

        double purse = world.BasePurse;
        if (best.Cost > purse && best.Cost <= purse + (world.SpareGoodsValue() * 0.9d))
        {
            world.SellUntil(world.Cash + best.Cost - purse, everything: false);
        }

        if (best.Cost > world.BasePurse)
        {
            if (_bestInReach == null || best.Return > _bestInReach.Return * WorthWaiting)
            {
                return;
            }

            best = _bestInReach;
        }

        Start(world, best);
    }

    /// <summary>The next Charter for the sake of <paramref name="wanted"/>, as if it brought a third of what waits for a Claim, for each of the Claims it gives; null when there is none.</summary>
    private static Idea? CharterFor(BusinessWorld world, Idea wanted)
    {
        const double OthersFollow = 1.6d;
        if (world.Economy.Land is not LandRecord land || world.Match.LandOf(world.Seat) is not SideLand own || own.Charters >= land.Charters.Count)
        {
            return null;
        }

        CharterRecord charter = land.Charters[own.Charters];
        Idea idea = new(IdeaKind.Charter, world.Seat, null, null, EntityId.None)
        {
            Goods = charter.Goods,
            Fee = charter.Credits,
            Cost = charter.Credits + world.CostOf(world.Home, charter.Goods),
        };

        // Two more buildings like it, each for what it costs itself besides the Charter.
        double cost = idea.Cost + (wanted.Cost * OthersFollow);
        idea = idea with { Gain = wanted.Gain * OthersFollow * idea.Cost / cost };
        return double.IsInfinity(idea.Cost) || !PaysOff(world, idea) ? null : idea;
    }

    private void Start(BusinessWorld world, Idea idea)
    {
        OwnBase home = FindBase(world, idea.Side)!;
        switch (idea.Kind)
        {
            case IdeaKind.Switch:
                world.Submit(MatchOrder.SwitchRecipe(home.Side, idea.Target, idea.Recipe!.Id));
                break;
            case IdeaKind.Enlarge when world.BuyMissing(home, idea.Goods):
                world.Submit(MatchOrder.MakeBigger(home.Side, idea.Target));
                break;
            case IdeaKind.Hire when world.BuyMissing(home, idea.Goods):
                world.Submit(MatchOrder.EnqueueUnit(home.Side, idea.Target, Makes(world, home, idea.Building!)!.Id));
                break;
            case IdeaKind.Charter when world.BuyMissing(home, idea.Goods):
                world.Submit(MatchOrder.RaiseCharter(home.Side));
                break;
            case IdeaKind.Build:
                SiteSearch search = idea.Building!.StationGood != null
                    ? SiteSearch.ForStation(world, home, idea.Building)
                    : SiteSearch.ForBuilding(world, home, idea.Building, idea.Recipe);
                _project = new Project(idea, search, world.Seconds);
                break;
        }
    }

    /// <summary>Takes the next step of <paramref name="project"/>; null once it is done or given up.</summary>
    private Project? Continue(BusinessWorld world, Project project)
    {
        const double PatienceSeconds = 60d;
        OwnBase home = world.Home;
        BuildingRecord building = project.Idea.Building!;
        StakeState? stake = OwnStake(world, building.Id);
        if (stake != null)
        {
            return Build(world, home, project, stake);
        }

        if (project.Worker is EntityId sent)
        {
            if (world.Match.StakeErrandOf(sent) != null)
            {
                return project;
            }

            // The Worker is there. It started at once when the Goods were in stock.
            if (project.Placement is BuildPlacement staked && SiteAt(world, home, building, staked) is BuildingState site)
            {
                return Finish(world, home, project, site);
            }

            project.Search.Skip();
            project = project with { Worker = null, Placement = null };
        }

        if (world.Seconds - project.StartedAt > PatienceSeconds || project.Search.IsExhausted)
        {
            return GiveUp(world, project);
        }

        if (project.Search.Find(world, home, world.Rules.PlacesPerDecision) is not BuildPlacement place)
        {
            return project;
        }

        if (world.PriceOfMissing(home, building.Cost) > world.BasePurse)
        {
            return GiveUp(world, project);
        }

        System.Numerics.Vector3 center = world.Match.BuildGrid.CenterOf(building, place);
        if (_work.Nearest(world, home, center) is not UnitState worker || !world.BuyMissing(home, building.Cost))
        {
            return project;
        }

        if (!building.NeedsClaim)
        {
            if (world.Does(MatchOrder.PlaceBuilding(home.Side, building.Id, place)) && SiteAt(world, home, building, place) is BuildingState site)
            {
                world.Submit(MatchOrder.ForUnits(MatchOrderKind.Build, home.Side, [worker.Id], site.Id));
                return null;
            }

            project.Search.Skip();
            return project;
        }

        if (world.Does(MatchOrder.SetStake(home.Side, [worker.Id], building.Id, place)))
        {
            return project with { Worker = worker.Id, Placement = place };
        }

        project.Search.Skip();
        return project;
    }

    /// <summary>Builds on <paramref name="stake"/>, or pulls it out when the Bot can't pay for that any more.</summary>
    private Project? Build(BusinessWorld world, OwnBase home, Project project, StakeState stake)
    {
        const double PatienceSeconds = 15d;
        BuildingRecord building = project.Idea.Building!;
        BuildPlacement place = project.Placement ?? world.Match.BuildGrid.Near(building, stake.Position);
        if (world.BuyMissing(home, building.Cost) && world.Does(MatchOrder.PlaceBuilding(home.Side, building.Id, place)) && SiteAt(world, home, building, place) is BuildingState site)
        {
            if (_work.Nearest(world, home, site.Position) is UnitState builder)
            {
                world.Submit(MatchOrder.ForUnits(MatchOrderKind.Build, home.Side, [builder.Id], site.Id));
            }

            return Finish(world, home, project, site);
        }

        if (project.StakedAt is not double since)
        {
            return project with { StakedAt = world.Seconds };
        }

        if (world.Seconds - since > PatienceSeconds && _work.Nearest(world, home, stake.Position) is UnitState puller && world.Match.StakeErrandOf(puller.Id) == null)
        {
            world.Submit(MatchOrder.ForUnits(MatchOrderKind.PullStake, home.Side, [puller.Id], stake.Id));
            return project with { StakedAt = world.Seconds };
        }

        return project;
    }

    private static Project? Finish(BusinessWorld world, OwnBase home, Project project, BuildingState site)
    {
        if (project.Idea.Recipe is FactoryRecipeRecord wanted && site.AutomaticFactory is { } factory && factory.Recipe != wanted.Id && wanted.OnDeposit == null)
        {
            // The switch runs while it is being built.
            world.Submit(MatchOrder.SwitchRecipe(home.Side, site.Id, wanted.Id));
        }

        return null;
    }

    private Project? GiveUp(BusinessWorld world, Project project)
    {
        const double ForgetSeconds = 45d;
        _unlucky[new Idea(project.Idea.Kind, project.Idea.Side, project.Idea.Building, project.Idea.Recipe, project.Idea.Target)] = world.Seconds + ForgetSeconds;
        return null;
    }

    private static OwnBase? FindBase(BusinessWorld world, SideId side)
    {
        foreach (OwnBase home in world.Bases)
        {
            if (home.Side == side)
            {
                return home;
            }
        }

        return null;
    }

    private static StakeState? OwnStake(BusinessWorld world, DefinitionId building)
    {
        foreach (StakeState stake in world.Match.Stakes)
        {
            if (stake.Side == world.Seat && stake.Building == building)
            {
                return stake;
            }
        }

        return null;
    }

    private static BuildingState? SiteAt(BusinessWorld world, OwnBase home, BuildingRecord building, BuildPlacement placement)
    {
        foreach (BuildingState each in world.Match.Buildings)
        {
            if (each.Side == home.Side && each.IsAlive && each.Definition == building.Id && each.Placement == placement)
            {
                return each;
            }
        }

        return null;
    }

    /// <summary>Takes down what is of no more use: a Station whose Deposits have run out for good, and any other empty one once something better waits for its Claim.</summary>
    private void ClearAway(BusinessWorld world)
    {
        OwnBase home = world.Home;
        foreach (BuildingState building in home.Buildings)
        {
            BuildingRecord record = home.RecordOf(building);
            if (!building.IsOperational || building.Works.IsClosed || record.StationGood == null || record.GathersAroundDeposits
                || _work.Jobs is not { Count: > 0 } jobs || HasJob(jobs, building.Id) || IsWaitedFor(home, building, record.StationGood.Value))
            {
                continue;
            }

            if (_bestWithoutClaim != null || !GrowsBack(world, record.StationGood.Value))
            {
                world.Submit(MatchOrder.ForBuilding(MatchOrderKind.Deconstruct, home.Side, building.Id));
            }
        }
    }

    /// <summary>True when a Worker carries <paramref name="good"/> and could leave it nowhere but at <paramref name="station"/>: it would be stuck with it.</summary>
    private static bool IsWaitedFor(OwnBase home, BuildingState station, DefinitionId good) =>
        home.Workers.Exists(worker => worker.Gathering!.HasCargo && worker.Gathering.CargoType == good)
        && !home.Buildings.Exists(other => other.Id != station.Id && other.IsOperational && !other.IsDeconstructing && home.RecordOf(other).StationGood == good);

    private static bool HasJob(IReadOnlyList<Job> jobs, EntityId building)
    {
        foreach (Job job in jobs)
        {
            if (job.Building == building)
            {
                return true;
            }
        }

        return false;
    }

    private static bool GrowsBack(BusinessWorld world, DefinitionId good) => world.Match.DepositKindOf(good) != DepositKind.Finite;

    /// <summary>A building under way: the places left to try, the Worker who sets the stake and the place it was sent to.</summary>
    private sealed record Project(Idea Idea, SiteSearch Search, double StartedAt)
    {
        public EntityId? Worker { get; init; }
        public BuildPlacement? Placement { get; init; }

        /// <summary>Since when its stake stands without a site, in seconds of match time.</summary>
        public double? StakedAt { get; init; }
    }
}

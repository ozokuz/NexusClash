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
    private readonly List<Project> _projects = [];
    private readonly Dictionary<Idea, double> _unlucky = [];
    private readonly Appraiser _appraiser = new();
    private readonly List<Pace> _always = [];
    private int[] _appetite = [];
    private int _next;
    private bool _hasLooked;
    private Idea? _best;
    private Idea? _bestInReach;
    private Idea? _bestWithoutClaim;

    public GrowthDirector(WorkDirector work) => _work = work;

    /// <summary>What the best thing it could still do for its bases brings a minute for each Credit; 0 when nothing is worth it, and without end until it has looked at everything once.</summary>
    public double BestReturn { get; private set; } = double.PositiveInfinity;

    /// <summary>Has the bases keep the Goods for what it is about to build, and counts what it still has to pay for that.</summary>
    public void Reserve(BusinessWorld world)
    {
        foreach (Project project in _projects)
        {
            if (!project.IsPaid && FindBase(world, project.Idea.Side) is OwnBase home)
            {
                home.Keep(project.Idea.Goods);
                world.Committed += world.PriceOfMissing(home, project.Idea.Goods) + project.Idea.Fee;
            }
        }
    }

    public void Tick(BusinessWorld world, IReadOnlyList<Pace> always)
    {
        ClearAway(world);
        SetUpFactories(world);
        for (int i = _projects.Count - 1; i >= 0; i--)
        {
            Project project = _projects[i];
            ProjectState state = FindBase(world, project.Idea.Side) is OwnBase home ? project.Step(world, home, _work) : ProjectState.GivenUp;
            if (state != ProjectState.Going)
            {
                _projects.RemoveAt(i);
            }

            if (state == ProjectState.GivenUp)
            {
                const double ForgetSeconds = 45d;
                _unlucky[Bare(project.Idea)] = world.Seconds + ForgetSeconds;
            }
        }

        if (_next >= _ideas.Count)
        {
            Decide(world);
            Collect(world);
            return;
        }

        CountAppetite(world, always);
        _appraiser.Open(world, _always, _projects);
        for (int i = 0; i < world.Rules.IdeasPerDecision && _next < _ideas.Count; i++, _next++)
        {
            Weigh(world, _ideas[_next]);
        }
    }

    /// <summary>
    /// Adds what growing itself uses up to <paramref name="always"/>, by what everything it could build next takes on average. What it gathers of that it need not
    /// buy, from Shelves that everybody who grows empties.
    /// </summary>
    private void CountAppetite(BusinessWorld world, IReadOnlyList<Pace> always)
    {
        const double SitesPerMinute = 1.5d;
        _always.Clear();
        _always.AddRange(always);
        if (world.SecondsLeft < world.Character.PaybackSeconds)
        {
            return;
        }

        Array.Resize(ref _appetite, world.Outlook.Count);
        Array.Clear(_appetite);
        int counted = 0;
        foreach (Idea idea in _ideas)
        {
            // Stations first: they come first, and nobody builds everything else.
            if (idea is { Kind: IdeaKind.Build, Building: { } building } && (building.StationGood != null || building.Housing > 0))
            {
                counted++;
                foreach (GoodAmount amount in building.Cost)
                {
                    if (world.Outlook.IndexOf(amount.Good) is >= 0 and int index)
                    {
                        _appetite[index] += amount.Amount;
                    }
                }
            }
        }

        for (int i = 0; i < _appetite.Length; i++)
        {
            if (_appetite[i] > 0)
            {
                _always.Add(new Pace(i, -_appetite[i] * SitesPerMinute / counted));
            }
        }
    }

    /// <summary><paramref name="idea"/> without what was worked out about it, to know it again by.</summary>
    private static Idea Bare(Idea idea) => new(idea.Kind, idea.Side, idea.Building, idea.Recipe, idea.Target);

    /// <summary>Switches each new factory to the recipe it was built for, as it starts with the first of its own.</summary>
    private static void SetUpFactories(BusinessWorld world)
    {
        foreach (OwnBase home in world.Bases)
        {
            foreach (BuildingState building in home.Buildings)
            {
                if (building.IsOperational && world.Wanted.Remove(building.Id, out FactoryRecipeRecord? wanted) && building.AutomaticFactory is { } factory && factory.Recipe != wanted.Id)
                {
                    world.Submit(MatchOrder.SwitchRecipe(home.Side, building.Id, wanted.Id));
                }
            }
        }
    }

    /// <summary>Lists everything there is to think about.</summary>
    private void Collect(BusinessWorld world)
    {
        _ideas.Clear();
        _appraiser.Forget();
        _next = 0;
        _best = _bestInReach = _bestWithoutClaim = null;
        OwnBase own = world.Home;
        foreach (DefinitionId id in own.Faction.Buildings)
        {
            BuildingRecord building = world.Match.Definitions.GetBuilding(id);
            if (!building.Buildable || building.IsHq || (building.HeroHome != null && !MayHaveHero(world, own)))
            {
                continue;
            }

            if (building.HeroHome != null || building.StationGood != null || building.Housing > 0 || Appraiser.Makes(world, own, building) != null)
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

                if (building.ProductionBuilding is { HasActiveBuild: false, Waiting.Count: 0 } && Appraiser.Makes(world, home, record) != null)
                {
                    _ideas.Add(new Idea(IdeaKind.Hire, home.Side, record, null, building.Id));
                }
            }
        }
    }

    /// <summary>True while the match lets <paramref name="own"/> build a home for a Hero and it has none.</summary>
    private static bool MayHaveHero(BusinessWorld world, OwnBase own) =>
        world.Economy.Heroes is HeroRulesRecord heroes && !heroes.IsTooEarly(world.Match.Tick) && !own.Buildings.Exists(building => own.RecordOf(building).HeroHome != null);

    /// <summary>Works out what <paramref name="idea"/> costs and brings, and remembers it when it is the best so far.</summary>
    private void Weigh(BusinessWorld world, Idea idea)
    {
        OwnBase? home = FindBase(world, idea.Side);
        if (home == null || (_unlucky.TryGetValue(idea, out double until) && world.Seconds < until) || IsInHand(idea))
        {
            return;
        }

        Idea? weighed = _appraiser.Weigh(world, home, idea);
        if (weighed is not { Gain: > 0d } || double.IsInfinity(weighed.Cost) || !PaysOff(world, weighed))
        {
            return;
        }

        if (weighed is { Kind: IdeaKind.Build, Building.NeedsClaim: true } && world.Match.ClaimsInUseOf(home.Side) + ClaimsInHand() >= world.Match.ClaimsOf(home.Side))
        {
            _bestWithoutClaim = Better(_bestWithoutClaim, weighed);
            return;
        }

        _best = Better(_best, weighed);
        if (weighed.Cost <= world.PurseFor(weighed) - world.Committed)
        {
            _bestInReach = Better(_bestInReach, weighed);
        }
    }

    /// <summary>True when it does already what <paramref name="idea"/> is about. More people come one building after the other, as each makes the next worth less.</summary>
    private bool IsInHand(Idea idea)
    {
        foreach (Project project in _projects)
        {
            Idea other = project.Idea;
            if ((!idea.Target.IsNone && other.Target == idea.Target) || (other.Kind == IdeaKind.Build && idea.Kind == IdeaKind.Build && other.Building == idea.Building)
                || (other.Kind == IdeaKind.Charter && idea.Kind == IdeaKind.Charter))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>How many Claims what it is about to stake will take.</summary>
    private int ClaimsInHand()
    {
        int claims = 0;
        foreach (Project project in _projects)
        {
            claims += project is { Idea: { Kind: IdeaKind.Build, Building.NeedsClaim: true }, HasClaim: false } ? 1 : 0;
        }

        return claims;
    }

    private static Idea Better(Idea? known, Idea found) => known == null || found.Return > known.Return ? found : known;

    private static bool PaysOff(BusinessWorld world, Idea idea)
    {
        double seconds = idea.Cost / idea.Gain * 60d;
        return seconds <= world.Character.PaybackSeconds && seconds <= world.SecondsLeft * 0.5d;
    }

    /// <summary>Starts on the best idea of the round that just ended.</summary>
    private void Decide(BusinessWorld world)
    {
        const double WorthWaiting = 1.6d;
        Idea? best = _best;
        if (_bestWithoutClaim != null && CharterFor(world, _bestWithoutClaim) is Idea charter && !IsInHand(charter) && (best == null || charter.Return > best.Return))
        {
            best = charter;
            _bestInReach = charter.Cost <= world.PurseFor(charter) - world.Committed ? charter : _bestInReach;
        }

        if (_hasLooked)
        {
            BestReturn = best?.Return ?? 0d;
        }

        _hasLooked = _ideas.Count > 0;
        if (best == null || _projects.Count >= world.Rules.ProjectsAtOnce)
        {
            return;
        }

        double purse = world.PurseFor(best) - world.Committed;
        if (best.Cost > purse && best.Cost <= purse + (world.SpareGoodsValue() * 0.9d))
        {
            world.SellUntil(world.Cash + best.Cost - purse, everything: false);
        }

        if (best.Cost > world.PurseFor(best) - world.Committed)
        {
            if (_bestInReach == null || best.Return > _bestInReach.Return * WorthWaiting)
            {
                return;
            }

            best = _bestInReach;
        }

        if (best.Kind == IdeaKind.Switch)
        {
            world.Submit(MatchOrder.SwitchRecipe(best.Side, best.Target, best.Recipe!.Id));
            return;
        }

        _projects.Add(new Project(best, world.Seconds));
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
}

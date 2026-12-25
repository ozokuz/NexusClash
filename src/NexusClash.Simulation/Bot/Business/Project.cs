using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Economy;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Units;

namespace NexusClash.Simulation.Bot.Business;

/// <summary>Where a <see cref="Project"/> of a Bot in business is.</summary>
internal enum ProjectState
{
    Going,
    Done,
    GivenUp,
}

/// <summary>
/// An idea that a Bot in business carries out, one step in each decision: it gets the Goods together, finds a place, has a Worker set a stake and builds on it.
/// It sets no stake before it has everything for the building.
/// </summary>
internal sealed class Project
{
    private readonly double _startedAt;
    private SiteSearch? _search;
    private EntityId? _worker;
    private BuildPlacement? _placement;
    private double? _stakedAt;

    public Project(Idea idea, double startedAt)
    {
        Idea = idea;
        _startedAt = startedAt;
    }

    public Idea Idea { get; }

    /// <summary>True once the Goods are in the building.</summary>
    public bool IsPaid { get; private set; }

    /// <summary>True once its stake stands, which counts as a Claim from then on.</summary>
    public bool HasClaim => _stakedAt != null;

    /// <summary>Takes the next step.</summary>
    public ProjectState Step(BusinessWorld world, OwnBase home, WorkDirector work)
    {
        const double PatienceSeconds = 75d;
        if (Idea.Kind == IdeaKind.Build)
        {
            if (_placement is BuildPlacement staked && StakeAt(world, home, staked) is StakeState stake)
            {
                return Build(world, home, work, staked, stake);
            }

            if (_worker is EntityId sent && _placement is BuildPlacement place)
            {
                if (world.Match.StakeErrandOf(sent) != null)
                {
                    return ProjectState.Going;
                }

                // The Worker is there. It started at once when the Goods were in stock.
                if (SiteAt(world, home, place) is BuildingState site)
                {
                    return Finish(world, site);
                }

                _search!.Skip();
                (_worker, _placement) = (null, null);
            }
        }

        if (world.Seconds - _startedAt > PatienceSeconds || world.PriceOfMissing(home, Idea.Goods) + Idea.Fee > world.PurseFor(Idea))
        {
            return ProjectState.GivenUp;
        }

        if (!world.BuyMissing(home, Idea.Goods))
        {
            return ProjectState.Going;
        }

        return Idea.Kind == IdeaKind.Build ? Place(world, home, work) : Pay(world, home);
    }

    /// <summary>Gives the one Order that everything but a building takes.</summary>
    private ProjectState Pay(BusinessWorld world, OwnBase home)
    {
        MatchOrder order = Idea.Kind switch
        {
            IdeaKind.Enlarge => MatchOrder.MakeBigger(home.Side, Idea.Target),
            IdeaKind.Charter => MatchOrder.RaiseCharter(home.Side),
            _ => MatchOrder.EnqueueUnit(home.Side, Idea.Target, Appraiser.Makes(world, home, Idea.Building!)!.Id),
        };
        return world.Does(order) ? ProjectState.Done : ProjectState.GivenUp;
    }

    /// <summary>Goes on looking for a place and sends a Worker there.</summary>
    private ProjectState Place(BusinessWorld world, OwnBase home, WorkDirector work)
    {
        BuildingRecord building = Idea.Building!;
        _search ??= building.StationGood != null ? SiteSearch.ForStation(world, home, building) : SiteSearch.ForBuilding(world, home, building, Idea.Recipe);
        if (_search.Find(world, home, world.Rules.PlacesPerDecision) is not BuildPlacement place)
        {
            return _search.IsExhausted ? ProjectState.GivenUp : ProjectState.Going;
        }

        if (work.Nearest(world, home, world.Match.BuildGrid.CenterOf(building, place)) is not UnitState worker)
        {
            return ProjectState.Going;
        }

        if (building.NeedsClaim && world.Economy.Land != null)
        {
            if (world.Does(MatchOrder.SetStake(home.Side, [worker.Id], building.Id, place)))
            {
                (_worker, _placement) = (worker.Id, place);
                return ProjectState.Going;
            }
        }
        else if (world.Does(MatchOrder.PlaceBuilding(home.Side, building.Id, place)) && SiteAt(world, home, place) is BuildingState site)
        {
            world.Submit(MatchOrder.ForUnits(MatchOrderKind.Build, home.Side, [worker.Id], site.Id));
            return Finish(world, site);
        }

        _search.Skip();
        return ProjectState.Going;
    }

    /// <summary>Builds on <paramref name="stake"/>, or pulls it out when the Bot can't pay for that any more.</summary>
    private ProjectState Build(BusinessWorld world, OwnBase home, WorkDirector work, BuildPlacement place, StakeState stake)
    {
        const double PatienceSeconds = 15d;
        if (world.BuyMissing(home, Idea.Goods) && world.Does(MatchOrder.PlaceBuilding(home.Side, Idea.Building!.Id, place)) && SiteAt(world, home, place) is BuildingState site)
        {
            if (work.Nearest(world, home, site.Position) is UnitState builder)
            {
                world.Submit(MatchOrder.ForUnits(MatchOrderKind.Build, home.Side, [builder.Id], site.Id));
            }

            return Finish(world, site);
        }

        _stakedAt ??= world.Seconds;
        if (world.Seconds - _stakedAt.Value > PatienceSeconds && work.Nearest(world, home, stake.Position) is UnitState puller)
        {
            world.Submit(MatchOrder.ForUnits(MatchOrderKind.PullStake, home.Side, [puller.Id], stake.Id));
            _stakedAt = world.Seconds;
        }

        return ProjectState.Going;
    }

    private ProjectState Finish(BusinessWorld world, BuildingState site)
    {
        IsPaid = true;
        if (Idea.Recipe is { OnDeposit: null } wanted)
        {
            world.Wanted[site.Id] = wanted;
        }

        return ProjectState.Done;
    }

    private StakeState? StakeAt(BusinessWorld world, OwnBase home, BuildPlacement placement)
    {
        Vector3 center = world.Match.BuildGrid.CenterOf(Idea.Building!, placement);
        foreach (StakeState stake in world.Match.Stakes)
        {
            if (stake.Side == home.Side && stake.Building == Idea.Building!.Id && BotWorld.HorizontalSqrDistance(stake.Position, center) < 0.25f)
            {
                return stake;
            }
        }

        return null;
    }

    private BuildingState? SiteAt(BusinessWorld world, OwnBase home, BuildPlacement placement)
    {
        foreach (BuildingState each in world.Match.Buildings)
        {
            if (each.Side == home.Side && each.IsAlive && each.Definition == Idea.Building!.Id && each.Placement == placement)
            {
                return each;
            }
        }

        return null;
    }
}

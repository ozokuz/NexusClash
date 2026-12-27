using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Movement;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Views;

namespace NexusClash.Simulation.Events.Contests;

/// <summary>
/// Lead beasts home: <paramref name="Count"/> of <paramref name="Beast"/> spread out up to <paramref name="SpreadRadius"/> metres from the place, each with <paramref name="Load"/> of a Good on its back that normally costs
/// <paramref name="LeastPrice"/> to <paramref name="MostPrice"/>. A Worker beside one feeds it <paramref name="Meal"/> of one of <paramref name="Foods"/>, the best first, out of its Side's Stockpile. It then walks to that Side's HQ
/// for <paramref name="MealSeconds"/>, and stands still when it is hungry again. While it walks for one Team, only a better food of another turns it round. Within <paramref name="HomeReach"/> metres of the HQ its load is that Side's.
/// </summary>
/// <param name="HerdRadius">How far about one wanders that nobody feeds, in metres.</param>
/// <param name="PauseSeconds">How long one stands before it wanders on, in seconds.</param>
public sealed record LeadBeasts(DefinitionId Beast, int Count, float SpreadRadius, ValueList<DefinitionId> Foods, int Meal, int MealSeconds, int Load, int LeastPrice, int MostPrice, float HomeReach, float HerdRadius, float PauseSeconds) : ContestRules
{
    /// <summary>The spot of a Worker that feeds beast number <paramref name="beast"/> food number <paramref name="food"/>, both from 0.</summary>
    public int SpotOf(int beast, int food) => (food * Count) + beast;

    internal override IEnumerable<DefinitionId> Walkers => [Beast];

    internal override Contest Create() => new LeadBeastsContest(this);

    internal override bool CanOpen(IEventHost host) => Foods.Any(host.Trades) && host.GoodsForAll(LeastPrice, MostPrice).Count > 0;

    internal override ContestRules WithPrize(int perMille) => this with { Load = Prize.Of(Load, perMille) };

    internal override void RequireSane(string owner, MatchModeRecord mode) => Require(
        mode.Economy != null && Count >= 1 && SpreadRadius >= 0f && Foods.Count > 0 && Meal >= 1 && MealSeconds >= 1 && Load >= 1 && LeastPrice <= MostPrice && HomeReach > 0f && HerdRadius >= 0f && PauseSeconds >= 0f, owner);
}

/// <summary>One beast as its viewer knows it.</summary>
/// <param name="Unit">Which Unit it is; none once it is gone.</param>
/// <param name="Side">Whom it follows, or whose its load is once it is home; null for nobody.</param>
/// <param name="Food">What it was fed last.</param>
/// <param name="Seconds">For how long it still walks.</param>
/// <param name="IsHome">True once its load is where it was led.</param>
/// <param name="Load">What it carries: null for whoever may not know yet.</param>
public readonly record struct BeastView(EntityId Unit, SideId? Side, DefinitionId? Food, int Seconds, bool IsHome, DefinitionId? Load);

/// <summary>How a <see cref="LeadBeasts"/> stands, beast by beast.</summary>
public sealed record LeadBeastsView(ValueList<BeastView> Beasts) : ContestView
{
    internal static LeadBeastsView Walk(IStateWalker walker, LeadBeastsView? view) => new(walker.WalkAll(view?.Beasts, beast =>
    {
        EntityId unit = beast.Unit;
        SideId side = beast.Side ?? SideId.Neutral;
        DefinitionId? food = beast.Food;
        int seconds = beast.Seconds;
        bool isHome = beast.IsHome;
        DefinitionId? load = beast.Load;
        walker.Walk(ref unit);
        walker.Walk(ref side);
        walker.Walk(ref food);
        walker.Walk(ref seconds);
        walker.Walk(ref isHome);
        walker.Walk(ref load);
        return new BeastView(unit, side == SideId.Neutral ? null : side, food, seconds, isHome, load);
    }));
}

/// <summary>Plays a <see cref="LeadBeasts"/>.</summary>
internal sealed class LeadBeastsContest(LeadBeasts rules) : Contest, IHasSpots
{
    /// <param name="Unit">None once it is gone.</param>
    /// <param name="Food">Which of the foods it was fed last.</param>
    /// <param name="FedUntil">When it is hungry again.</param>
    private readonly record struct Animal(EntityId Unit, DefinitionId Load, SideId Side, int Food, long FedUntil, bool IsHome);

    private readonly List<Animal> _animals = [];

    public override bool IsDecided => _animals.TrueForAll(animal => animal.Unit.IsNone);

    public override void Open(IEventHost host)
    {
        IReadOnlyList<DefinitionId> loads = host.GoodsForAll(rules.LeastPrice, rules.MostPrice);
        for (int i = 0; i < rules.Count && loads.Count > 0; i++)
        {
            // By place, so that each Side's way to the first is about as long when a herd has several.
            Vector3 place = host.Places[i % host.Places.Count];
            double turn = i * 2.0 * SimMath.Pi / rules.Count;
            EntityId unit = host.SendOut(rules.Beast, place + (SimMath.Direction(turn) * rules.HerdRadius));
            host.Direct(unit, NeutralGoal.Wander(rules.SpreadRadius, rules.PauseSeconds, place));
            _animals.Add(new Animal(unit, host.Random.Pick(loads), SideId.Neutral, 0, 0, false));
        }
    }

    public override void Tick(IEventHost host)
    {
        for (int i = 0; i < _animals.Count; i++)
        {
            if (_animals[i].Unit.IsNone)
            {
                continue;
            }

            if (host.PlaceOf(_animals[i].Unit) is not Vector3 at)
            {
                _animals[i] = _animals[i] with { Unit = EntityId.None };
                continue;
            }

            Feed(host, i, at);
            Animal animal = _animals[i];
            if (animal.Side != SideId.Neutral && host.HomeOf(animal.Side) is Vector3 home && UnitMover.FlatDistance(at, home) <= rules.HomeReach)
            {
                host.GiveGoods(animal.Side, animal.Load, rules.Load);
                host.SendAway(animal.Unit);
                _animals[i] = animal with { Unit = EntityId.None, IsHome = true };
            }
        }
    }

    public OrderRejection MayGoTo(IEventHost host, SideId side, int spot) =>
        spot < 0 || spot >= rules.Count * rules.Foods.Count || spot % rules.Count >= _animals.Count ? OrderRejection.InvalidOrder
        : _animals[spot % rules.Count].Unit.IsNone ? OrderRejection.TooLateThere
        : host.AmountOf(side, rules.Foods[spot / rules.Count]) < rules.Meal ? OrderRejection.NotEnoughGoods
        : OrderRejection.None;

    /// <summary>Beside the beast, wherever it goes, so that it can be fed again.</summary>
    public Vector3? PlaceFor(IEventHost host, EventPost post) => _animals[post.Spot % rules.Count].Unit is { IsNone: false } unit ? host.PlaceOf(unit) : null;

    /// <summary>What followed it is nobody's now, and hungry.</summary>
    public override void Leave(IEventHost host, SideId side)
    {
        for (int i = 0; i < _animals.Count; i++)
        {
            if (_animals[i].Side == side && !_animals[i].Unit.IsNone)
            {
                Rest(host, i);
            }
        }
    }

    public override ContestResult Result(IEventHost host) =>
        new(ContestResult.Rank(host, _animals.Where(animal => animal.IsHome).GroupBy(animal => animal.Side).ToDictionary(side => side.Key, side => side.Count())));

    public override ContestView View(IEventHost host, SideId? seat) => new LeadBeastsView(
    [
        .. _animals.Select(animal => new BeastView(
            animal.Unit,
            animal.Side == SideId.Neutral ? null : animal.Side,
            animal.Side == SideId.Neutral ? null : rules.Foods[animal.Food],
            (int)(SimMath.Max(0L, animal.FedUntil - host.Tick) / TickRate.TicksPerSecond),
            animal.IsHome,
            seat is not SideId viewer || (animal.IsHome && host.TeamOf(animal.Side) == host.TeamOf(viewer)) ? animal.Load : null)),
    ]);

    public override void Walk(IStateWalker walker) => Match.WalkList<Animal>(walker, _animals, animal =>
    {
        EntityId unit = animal.Unit;
        DefinitionId load = animal.Load;
        SideId side = animal.Side;
        int food = animal.Food;
        long fedUntil = animal.FedUntil;
        bool isHome = animal.IsHome;
        walker.Walk(ref unit);
        walker.Walk(ref load);
        walker.Walk(ref side);
        walker.Walk(ref food);
        walker.Walk(ref fedUntil);
        walker.Walk(ref isHome);
        return new Animal(unit, load, side, food, fedUntil, isHome);
    });

    /// <summary>Takes the best meal somebody beside it has, if it is hungry or that is better than what it follows.</summary>
    private void Feed(IEventHost host, int index, Vector3 at)
    {
        Animal animal = _animals[index];
        bool isHungry = host.Tick >= animal.FedUntil;
        for (int food = 0; food < rules.Foods.Count && (isHungry || food < animal.Food); food++)
        {
            foreach (EventPost post in host.PostsAt(rules.SpotOf(index, food)))
            {
                if (post.IsThere && (isHungry || host.TeamOf(post.Side) != host.TeamOf(animal.Side)) && host.HomeOf(post.Side) is Vector3 home && host.AmountOf(post.Side, rules.Foods[food]) >= rules.Meal)
                {
                    host.TakeGoods(post.Side, rules.Foods[food], rules.Meal);
                    host.Direct(animal.Unit, NeutralGoal.Stand(host.OpenPlaceNear(home)));
                    _animals[index] = animal with { Side = post.Side, Food = food, FedUntil = host.Tick + (rules.MealSeconds * TickRate.TicksPerSecond) };
                    return;
                }
            }
        }

        if (isHungry && animal.Side != SideId.Neutral)
        {
            Rest(host, index);
        }
    }

    private void Rest(IEventHost host, int index)
    {
        if (host.PlaceOf(_animals[index].Unit) is Vector3 at)
        {
            host.Direct(_animals[index].Unit, NeutralGoal.Stand(at));
        }

        _animals[index] = _animals[index] with { Side = SideId.Neutral, FedUntil = 0 };
    }
}

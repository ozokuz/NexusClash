using System.Collections.Generic;
using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Events;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Peoples.Gifts;
using NexusClash.Simulation.Peoples.Wishes;

namespace NexusClash.Simulation.Peoples;

/// <summary>What a people has with one Side.</summary>
internal sealed class PeopleTie
{
    private int _liking;
    private int _angryUntil;
    private int _brought;
    private int _broughtInAll;
    private int _attackedIn;
    private bool _wasServed;
    private DefinitionId? _lastGift;

    /// <summary>From 0 to <see cref="PeoplesRecord.MostLiking"/>.</summary>
    public int Liking { get => _liking; set => _liking = value; }

    /// <summary>The Weather cycle in which they get over their grudge; 0 without one.</summary>
    public int AngryUntil { get => _angryUntil; set => _angryUntil = value; }

    /// <summary>What it brought in this cycle, and since the match began.</summary>
    public int Brought { get => _brought; set => _brought = value; }

    /// <summary>See <see cref="Brought"/>.</summary>
    public int BroughtInAll { get => _broughtInAll; set => _broughtInAll = value; }

    /// <summary>The last cycle in which it attacked them; 0 when it never did.</summary>
    public int AttackedIn { get => _attackedIn; set => _attackedIn = value; }

    /// <summary>True when it brought all that was asked for in the cycle before this one.</summary>
    public bool WasServed { get => _wasServed; set => _wasServed = value; }

    /// <summary>What its last envoy brought them: they remember, and don't want it again. Null when none ever came.</summary>
    public DefinitionId? LastGift { get => _lastGift; set => _lastGift = value; }

    /// <summary>The last changes of <see cref="Liking"/>, the newest at the end.</summary>
    public List<PeopleNote> Notes { get; } = [];

    public void Walk(IStateWalker walker)
    {
        walker.Walk(ref _liking);
        walker.Walk(ref _angryUntil);
        walker.Walk(ref _brought);
        walker.Walk(ref _broughtInAll);
        walker.Walk(ref _attackedIn);
        walker.Walk(ref _wasServed);
        walker.Walk(ref _lastGift);
        Match.WalkList<PeopleNote>(walker, Notes, note =>
        {
            (int cycle, LikingReason reason, int liking, int wish) = note;
            int why = (int)reason;
            walker.Walk(ref cycle);
            walker.Walk(ref why);
            walker.Walk(ref liking);
            walker.Walk(ref wish);
            return new PeopleNote(cycle, (LikingReason)why, liking, wish);
        });
    }
}

/// <summary>A neutral people of the match: where it lives, what it thinks of every Side, and whose flag flies there. Goods are brought to it as to a Map event.</summary>
internal sealed class PeopleState : EventSite, ITakesDeliveries, IForesees
{
    private int _id;
    private DefinitionId _people;
    private int _ground;
    private EntityId _building;
    private int _flag = (int)SideId.Neutral;
    private bool _isRobbed;
    private int _riverCycle;
    private int _riverCameIn;
    private DefinitionId? _foreseen;
    private int _foreseenAs;
    private readonly PeopleTie[] _ties;

    /// <param name="record">What kind of people it is; a Keyframe says so again.</param>
    public PeopleState(EntityId id, NeutralPeopleRecord record, int ground, int sides)
    {
        _id = id.Value;
        _people = record.Id;
        _ground = ground;
        Record = record;
        Equip(home: default);
        _ties = new PeopleTie[sides];
        for (int i = 0; i < sides; i++)
        {
            _ties[i] = new PeopleTie();
        }
    }

    public NeutralPeopleRecord Record { get; private set; }

    /// <summary>What it heard and remembers; null for a people that hears no complaints.</summary>
    public Court? Court { get; private set; }

    /// <summary>What it knows of fights and does about them; null for a people that neither minds them nor stands between.</summary>
    public Valley? Valley { get; private set; }

    /// <summary>Where it plays; null for a people that stays at home.</summary>
    public Stage? Stage { get; private set; }

    /// <summary>Gives it what its wishes and gifts keep, all of it empty.</summary>
    /// <param name="home">Where it lives.</param>
    public void Equip(Vector3 home)
    {
        Court = Record.WishOf<BringCase>() is BringCase hears ? new Court(hears) : null;
        Valley = Record.WishOf<KeepQuiet>() != null || Gift<StandBetween>() != null ? new Valley() : null;
        Stage = Record.WishOf<FillHouse>() != null ? new Stage(home) : null;
    }

    public override EntityId Id => new(_id);
    public override DefinitionId Event => _people;
    public override List<int> Grounds => [_ground];
    public override MatchRandom Random { get; } = new(0);
    public override ITakesDeliveries? Taker => Asked == null ? null : this;
    public override bool AsksAgain => true;

    /// <summary>The number of its place in <see cref="Match.GroundsForEvents"/>.</summary>
    public int Ground => _ground;

    /// <summary>Its settlement.</summary>
    public EntityId Building { get => _building; set => _building = value; }

    /// <summary>Its people who walk about, in Unit id order.</summary>
    public List<EntityId> Folk { get; } = [];

    /// <summary>Whose flag flies there; null when nobody's does.</summary>
    public SideId? Flag
    {
        get => _flag == (int)SideId.Neutral ? null : (SideId)_flag;
        set => _flag = (int)(value ?? SideId.Neutral);
    }

    /// <summary>Who stays there and speaks for a Side; null for nobody.</summary>
    public Envoy? Envoy { get; set; }

    /// <summary>What it does for Sides whose envoys asked for it.</summary>
    public List<Favour> Favours { get; } = [];

    /// <summary>True while its gate is shut to <paramref name="side"/>: it takes nothing from it, and likes it no more after the cycle.</summary>
    public bool IsShutTo(SideId side) => Favours.Exists(favour => favour.Kind == FavourKind.Gate && favour.Against == side);

    /// <summary>How well it thinks of <paramref name="side"/> when it is about its flag: an envoy speaks for its Side.</summary>
    public int StandingOf(SideId side) => Of(side).Liking + (Envoy is Envoy envoy && envoy.Side == side && Of(side).AngryUntil == 0 ? envoy.Voice : 0);

    /// <summary>True once its crates fell out.</summary>
    public bool IsRobbed { get => _isRobbed; set => _isRobbed = value; }

    /// <summary>True for a people that sees ahead and whose flag flies.</summary>
    public bool HasListener => Flag != null && Gift<SeeAhead>() != null;

    /// <summary>The Map event it sees coming after the one that is on or next: a secret of the Side with its flag. Null for a people that sees nothing.</summary>
    public DefinitionId? Foreseen { get => _foreseen; set => _foreseen = value; }

    /// <summary>After how many events that one comes.</summary>
    public int ForeseenAs { get => _foreseenAs; set => _foreseenAs = value; }

    /// <summary>The Weather cycle in whose Storm its river comes back: a secret. 0 without a river, and once it was there.</summary>
    public int RiverCycle { get => _riverCycle; set => _riverCycle = value; }

    /// <summary>The Weather cycle in whose Storm it did; 0 before.</summary>
    public int RiverCameIn { get => _riverCameIn; set => _riverCameIn = value; }

    /// <summary>Where the river was; null for a people without one.</summary>
    public RiverBed? River { get; set; }

    /// <summary>Who laid the road on each cell of the <see cref="River"/> that has or had one.</summary>
    public SortedDictionary<int, SideId> RoadsLaid { get; } = [];

    /// <summary>Its people who haul for the Side with its flag, in Unit id order.</summary>
    public List<Lighter> Lighters { get; } = [];

    /// <summary>What the Side with its flag has of it, of the kind <typeparamref name="T"/>; null when it gives no such thing.</summary>
    public T? Gift<T>()
        where T : PeopleGift
    {
        foreach (PeopleGift gift in Record.Gifts)
        {
            if (gift is T found)
            {
                return found;
            }
        }

        return null;
    }

    public PeopleTie Of(SideId side) => _ties[(int)side];

    /// <summary>The Goods it asks for in each cycle; null when it asks for none.</summary>
    public BringGoods? Asked => Record.WishOf<BringGoods>();

    /// <summary>True when <paramref name="side"/> brought all that is asked for in this cycle already.</summary>
    public bool IsServedNow(SideId side) => Asked is BringGoods asked && Of(side).Brought >= asked.Amount;

    public int PerTrip => Asked!.PerTrip;

    public bool Wants(IEventHost host, DefinitionId good) => Asked!.AnyOf.Contains(good);

    /// <summary>Nothing while it bears a grudge against <paramref name="side"/>: it takes no presents.</summary>
    public int RoomFor(IEventHost host, SideId side, DefinitionId good) => Of(side).AngryUntil > 0 || IsShutTo(side) || !Wants(host, good) ? 0 : SimMath.Max(0, Asked!.Amount - Of(side).Brought);

    public void Take(IEventHost host, SideId side, DefinitionId good, int amount)
    {
        PeopleTie tie = Of(side);
        tie.Brought += amount;
        tie.BroughtInAll += amount;
    }

    public void Walk(IStateWalker walker, PeoplesRecord rules)
    {
        walker.Walk(ref _id);
        walker.Walk(ref _people);
        walker.Walk(ref _ground);
        walker.Walk(ref _building);
        walker.Walk(ref _flag);
        walker.Walk(ref _isRobbed);
        walker.Walk(ref _foreseen);
        walker.Walk(ref _foreseenAs);
        if (walker.IsReading)
        {
            Record = rules.Get(_people);
            Equip(home: default);
        }

        Match.WalkList<EntityId>(walker, Folk, each =>
        {
            walker.Walk(ref each);
            return each;
        });
        foreach (PeopleTie tie in _ties)
        {
            tie.Walk(walker);
        }

        Envoy = Peoples.Envoy.Walk(walker, Envoy);
        Match.WalkList<Favour>(walker, Favours, favour => Favour.Walk(walker, favour));
        Court?.Walk(walker);
        Valley?.Walk(walker);
        Stage?.Walk(walker);
        Match.WalkList<Lighter>(walker, Lighters, lighter => Lighter.Walk(walker, lighter));
        if (Record.River != null)
        {
            WalkRiver(walker, Record.River.Width);
        }
    }

    private void WalkRiver(IStateWalker walker, float width)
    {
        Vector3 from = River?.From ?? default;
        Vector3 to = River?.To ?? default;
        walker.Walk(ref from);
        walker.Walk(ref to);
        walker.Walk(ref _riverCycle);
        walker.Walk(ref _riverCameIn);
        River = walker.IsReading ? new RiverBed(from, to, width) : River;
        List<KeyValuePair<int, SideId>> roads = [.. RoadsLaid];
        Match.WalkList<KeyValuePair<int, SideId>>(walker, roads, road =>
        {
            (int cell, SideId by) = (road.Key, road.Value);
            walker.Walk(ref cell);
            walker.Walk(ref by);
            return new KeyValuePair<int, SideId>(cell, by);
        });
        if (walker.IsReading)
        {
            RoadsLaid.Clear();
            foreach ((int cell, SideId by) in roads)
            {
                RoadsLaid[cell] = by;
            }
        }
    }
}

/// <summary>Somebody of a people who hauls for the Side with its flag.</summary>
/// <param name="Load">What is on it; null while it is empty.</param>
/// <param name="Line">The line it serves; none while it serves none.</param>
internal readonly record struct Lighter(EntityId Unit, GoodAmount? Load, EntityId Line)
{
    public static Lighter Walk(IStateWalker walker, Lighter lighter)
    {
        EntityId unit = lighter.Unit;
        EntityId line = lighter.Line;
        DefinitionId? good = lighter.Load?.Good;
        int amount = lighter.Load?.Amount ?? 0;
        walker.Walk(ref unit);
        walker.Walk(ref line);
        walker.Walk(ref good);
        walker.Walk(ref amount);
        return new Lighter(unit, good is DefinitionId loaded ? new GoodAmount(loaded, amount) : null, line);
    }
}

/// <summary>The strip of a dry river, from edge to edge of the Map.</summary>
/// <param name="From">The middle of it at one edge, and at the other.</param>
/// <param name="Width">How broad it is, in metres.</param>
public sealed record RiverBed(Vector3 From, Vector3 To, float Width)
{
    /// <summary>How far <paramref name="place"/> lies to the left of the middle line, in metres; below 0 to the right.</summary>
    public float AsideOf(Vector3 place)
    {
        Vector3 way = To - From;
        float length = SimMath.Sqrt((way.X * way.X) + (way.Z * way.Z));
        return (((place.X - From.X) * way.Z) - ((place.Z - From.Z) * way.X)) / length;
    }

    public bool Has(Vector3 place) => SimMath.Abs(AsideOf(place)) <= Width * 0.5f;

    /// <summary>True when any of a footprint of <paramref name="size"/> metres round <paramref name="center"/> lies in it.</summary>
    public bool Touches(Vector3 center, Vector2 size)
    {
        Vector3 way = To - From;
        float length = SimMath.Sqrt((way.X * way.X) + (way.Z * way.Z));
        float reach = ((SimMath.Abs(way.Z) * size.X) + (SimMath.Abs(way.X) * size.Y)) * 0.5f / length;
        return SimMath.Abs(AsideOf(center)) < (Width * 0.5f) + reach;
    }

    /// <summary>True when the two lie on different banks.</summary>
    public bool IsBetween(Vector3 one, Vector3 other) => !Has(one) && !Has(other) && AsideOf(one) > 0f != AsideOf(other) > 0f;
}

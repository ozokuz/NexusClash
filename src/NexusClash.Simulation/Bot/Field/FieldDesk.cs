using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Bot.Chances;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Glades;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Units;
using NexusClash.Simulation.Views;
using NexusClash.Simulation.Weather;

namespace NexusClash.Simulation.Bot.Field;

/// <summary>
/// All that a Bot goes by at Glades, Map events and neutral peoples in a mode without a Market: what its Side sees, what everybody can read in the rules, and its own people, buildings and Goods. There is no way from here to the
/// match, so nothing behind it can know what is in a Glade nobody told it about.
/// </summary>
internal sealed partial class FieldDesk(BotWorld world, FieldBotRecord rules, BotCharacterRecord level, FieldSight sight, HashSet<EntityId> abroad, double seconds) : IValuer
{
    private readonly List<UnitState> _free = [];
    private bool _isCounted;
    private int _people;
    private int _away;

    public SideId Side => world.Side;

    public FieldBotRecord Rules => rules;

    public BotCharacterRecord Level => level;

    public BotDaringRecord Daring => level.Daring;

    public WorthGuessRecord Guesses => rules.Guesses;

    public MatchModeRecord Mode => world.Match.Mode;

    public MatchDefinitions Definitions => world.Match.Definitions;

    public DefinitionId World => world.Match.Environment.Id;

    public DefinitionId Faction => world.Match.FactionOf(Side).Id;

    public MatchFormat Format => world.Match.Settings.Format;

    public GladesView? Glades => sight.Glades;

    public MapEventsView? Events => sight.Events;

    public ValueList<PeopleView> Peoples => sight.Peoples;

    /// <summary>The match time in seconds.</summary>
    public double Seconds => seconds;

    public Vector3 Home => world.Hq!.Position;

    public double SecondsLeft => Guesses.LongestMinutes * 60d;

    /// <summary>True once people had better be at home: a Storm is on, or near as far as the Side knows.</summary>
    public bool IsStormNear => world.Match.PhaseFor(Side) == WeatherPhase.Storm || (world.Match.PhaseFor(Side) != WeatherPhase.Calm && world.Match.SecondsToStorm <= rules.StormSeconds);

    public IReadOnlyList<BuildingState> Buildings => world.Buildings;

    // --- What things are worth -----------------------------------------------------------------

    public double ClaimWorth => 0d;

    /// <summary>What a point of Renown is worth now: more to a Side that is nearly there, and more to one that has to keep a rival from it.</summary>
    public double RenownWorth
    {
        get
        {
            int wanted = Mode.Events?.Peoples?.Victory?.Renown ?? 0;
            int most = 0;
            foreach (SideId side in MatchFormats.Sides(Format))
            {
                most = SimMath.Max(most, RenownOf(side));
            }

            return Guesses.RenownCredits * (wanted == 0 ? 1d : 1d + ((rules.CloseRenownPerMille - 1000) / 1000d * SimMath.Min(1d, (double)most / wanted)));
        }
    }

    public int RenownOf(SideId side) => sight.Events?.Open is { } open && (int)side < open.Renown.Count ? open.Renown[(int)side] : 0;

    /// <summary>The rival that wins by Renown soonest unless somebody does something; null while none is about to.</summary>
    public SideId? NearWinner
    {
        get
        {
            SideId? winner = null;
            int soonest = int.MaxValue;
            ValueList<int> winsIn = sight.Events?.Open?.WinsIn ?? [];
            for (int i = 0; i < winsIn.Count; i++)
            {
                if (winsIn[i] > 0 && winsIn[i] < soonest && !IsFriend((SideId)i))
                {
                    (winner, soonest) = ((SideId)i, winsIn[i]);
                }
            }

            return winner;
        }
    }

    public double WorthOf(GoodAmount goods) => Definitions.HasGood(goods.Good) ? (double)world.Match.ValueTo(Side, goods.Good) * goods.Amount : 0d;

    public double WorthOf(CardRecord card, DefinitionId? good) => Guesses.OddCredits;

    public double WorthOf(DefinitionId building) => EffectWorth.Of(world.BuildingCost(building), this);

    /// <summary>What <paramref name="hands"/> Workers would have brought at home in <paramref name="time"/> seconds.</summary>
    public double LabourOf(int hands, double time) => rules.HandCredits * hands * time / 60d;

    /// <summary>What <paramref name="gain"/> has to be for it to go: more than <paramref name="cost"/> by its margin.</summary>
    public bool Pays(double gain, double cost) => gain > cost * rules.MarginPerMille / 1000d && gain > 0d;

    public int StockOf(DefinitionId good) => world.Stockpile[good];

    /// <summary>How much of <paramref name="good"/> it can spend abroad: nothing that its own people can eat while they are short of that.</summary>
    public int SpareOf(DefinitionId good) => IsMissedAtTable(good) ? 0 : (int)((long)world.Stockpile[good] * rules.SpendPerMille / 1000);

    public bool CanSpare(GoodAmount goods) => SpareOf(goods.Good) >= goods.Amount;

    private bool IsMissedAtTable(DefinitionId good) =>
        BotEconomyDirector.IsShortOfFood(world) && world.Roster.Faction.NeedFor(NeedKind.Food)?.Choices.Any(meal => meal.Good == good) == true;

    /// <summary>What <paramref name="kind"/> is, which everybody can read once they see one.</summary>
    public BurdenRecord Burden(DefinitionId kind) => world.Match.BurdenRecordOf(kind);

    // --- Who is there ---------------------------------------------------------------------------

    public bool IsFriend(SideId side) => MatchFormats.TeamOf(Format, side) == MatchFormats.TeamOf(Format, Side);

    public UnitState? Unit(EntityId id) => world.Unit(id);

    /// <summary>Where <paramref name="unit"/> is, as long as its Side sees that; null otherwise.</summary>
    public Vector3? PlaceOf(EntityId unit) => world.IsVisible(unit) && world.Match.TryGetUnit(unit, out UnitState? seen) ? seen.Position : null;

    public BuildingState? Building(EntityId id) => world.Building(id);

    /// <summary>Metres on foot from the HQ to <paramref name="place"/>; infinite when there is no way.</summary>
    public double MetersTo(Vector3 place) => world.FromHq(world.Hq!, place);

    public double WayTo(Vector3 place) => MetersTo(place) / WorkerSpeed;

    public double WorkerSpeed { get; } = SpeedOfWorkers(world);

    /// <summary>How many more Workers it lets out now.</summary>
    public int FreeHands
    {
        get
        {
            Count();
            // While it is short of food everybody is missed at home.
            return BotEconomyDirector.IsShortOfFood(world) ? 0 : SimMath.Min(_free.Count, SimMath.Min(Daring.MostHands, SimMath.Min(_people - rules.HomeHands, _people * rules.AwayPerMille / 1000)) - _away);
        }
    }

    /// <summary>All of its Workers, those inside buildings included.</summary>
    public int People
    {
        get
        {
            Count();
            return _people;
        }
    }

    /// <summary>Up to <paramref name="count"/> Workers that can go to <paramref name="place"/>, the nearest first; those with nothing in their hands before others.</summary>
    public List<EntityId> PickHands(int count, Vector3 place)
    {
        List<(float Meters, EntityId Unit)> near = [];
        int most = SimMath.Min(count, FreeHands);
        foreach (UnitState unit in _free)
        {
            near.Add((BotWorld.HorizontalDistance(unit.Position, place) + (unit.Gathering!.HasCargo ? Rules.FullHandsMeters : 0f), unit.Id));
        }

        near.Sort((a, b) => a.Meters != b.Meters ? a.Meters.CompareTo(b.Meters) : a.Unit.CompareTo(b.Unit));
        List<EntityId> hands = [];
        for (int i = 0; i < near.Count && hands.Count < most; i++)
        {
            hands.Add(near[i].Unit);
        }

        return hands;
    }

    /// <summary>Keeps <paramref name="units"/> from all other work until <see cref="LetGo"/>.</summary>
    public void Keep(IEnumerable<EntityId> units)
    {
        foreach (EntityId unit in units)
        {
            abroad.Add(unit);
        }

        _isCounted = false;
    }

    public void LetGo(EntityId unit)
    {
        abroad.Remove(unit);
        _isCounted = false;
    }

    /// <summary>Takes the dead off <paramref name="units"/>, and those that went inside, such as from a Storm. They are free for other work once they are out again.</summary>
    public void LetGoMissing(List<EntityId> units)
    {
        foreach (EntityId unit in units.FindAll(unit => Unit(unit) is not { IsAlive: true }))
        {
            units.Remove(unit);
            LetGo(unit);
        }
    }

    /// <summary>True for one of its own that is doing something at a Glade, an event or a people.</summary>
    public bool IsBusy(EntityId unit) => world.Match.IsAtGlade(unit) || world.Match.IsAtMapEvent(unit);

    /// <summary>True for a site that no hauler supplies, though what it lacks lies in its stores.</summary>
    public bool WaitsForHands(EntityId site) => world.Match.Stores is LocalStores stores && stores.SiteWaitsForHands(site);

    /// <summary>False for a Faction that carries on roads only: no road leads to a Glade, so it gets no Camp up there.</summary>
    public bool CarriesAnywhere => world.Roster.Faction.Roads is not { CarriesOnRoadsOnly: true };

    /// <summary>True for one with something in its hands that <paramref name="site"/> still needs, or with empty hands while it needs anything.</summary>
    public bool CanBring(EntityId unit, EntityId site) => world.Unit(unit)?.Gathering is GatheringState hands && world.Match.Stores is LocalStores stores
        && (hands is { HasCargo: true, CargoType: DefinitionId cargo } ? stores.RoomAt(site, cargo) > 0 : stores.SiteWaitsForHands(site));

    public bool IsCarryingTo(EntityId unit, EntityId site) => world.Match.Stores?.AskOf(unit)?.To == site;

    /// <summary>True for one that is too hurt to work, or lies flat.</summary>
    public bool IsUnfit(EntityId unit) => world.Unit(unit) is { Hurt: not null } or { CanWork: false };

    /// <summary>True for one that an Order would only disturb: it does something there, or went to breathe, to eat, to charge or to hide, and comes back by itself.</summary>
    public bool IsOccupied(EntityId unit) => IsBusy(unit) || (world.Unit(unit) is UnitState own && (world.Match.IsAwayForItself(own) || own.NeedTrip != null || world.Match.IsSheltering(unit)));

    /// <summary>What share of its time a Worker gets anything done at <paramref name="place"/>, as it goes back for air from there: all of it where there is air or it needs none, none where that is too far.</summary>
    public double ShareOfTimeAt(Vector3 place)
    {
        if (world.Match.Environment.Air is not AirRecord air || world.Match.HasAirAt(place, Side) || !world.Units.Any(unit => unit is { Gathering: not null, Air: not null }))
        {
            return 1d;
        }

        float nearest = float.PositiveInfinity;
        foreach (BuildingState building in Buildings)
        {
            if (building.IsOperational && BotWorld.HorizontalDistance(building.Position, place) is float metres && metres < nearest && world.Match.HasAirAt(building.Position, Side))
            {
                nearest = metres;
            }
        }

        double back = (nearest * Rules.WayPerMille / 1000d / WorkerSpeed * 2d) + air.SpareSeconds;
        return back * 100d >= air.TankSeconds * (double)air.TooFarPercent ? 0d : (air.TankSeconds - back) / (air.TankSeconds + air.FillSeconds);
    }

    /// <summary>Its own Workers at the event or people <paramref name="target"/>, or on their way there with something.</summary>
    public int HandsAt(EntityId target, int spot = -1)
    {
        int hands = 0;
        foreach (UnitState unit in world.Units)
        {
            hands += unit.IsAlive
                && ((world.Match.DeliveryOf(unit.Id) is { } delivery && delivery.Event == target && spot < 0)
                    || (IsFetchedFrom(target) && world.Match.FetchOf(unit.Id) is { } fetch && (spot < 0 || fetch.Spot == spot))
                    || (world.Match.PostOf(unit.Id) is { } post && post.Event == target && (spot < 0 || post.Spot == spot))) ? 1 : 0;
        }

        return hands;
    }

    /// <summary>Its own Workers that bring <paramref name="good"/> to <paramref name="target"/>.</summary>
    public List<EntityId> UnitsBringing(EntityId target, DefinitionId good)
    {
        List<EntityId> units = [];
        foreach (UnitState unit in world.Units)
        {
            if (unit.IsAlive && world.Match.DeliveryOf(unit.Id) is { } delivery && delivery.Event == target && delivery.Good == good)
            {
                units.Add(unit.Id);
            }
        }

        return units;
    }

    /// <summary>True while one of its own is on the way to <paramref name="people"/> with a gift, to stay there.</summary>
    public bool HasEnvoyOnTheWay(EntityId people)
    {
        foreach (UnitState unit in world.Units)
        {
            if (unit.IsAlive && world.Match.EnvoyErrandOf(unit.Id)?.People == people)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Only the event that is on hands anything out, not one that stays open beside it.</summary>
    private bool IsFetchedFrom(EntityId target) => Events?.Current?.Id == target;

    /// <summary>True once one of its own stands where it was sent at <paramref name="target"/>.</summary>
    public bool IsThere(EntityId target)
    {
        foreach (UnitState unit in world.Units)
        {
            if (unit.IsAlive && world.Match.PostOf(unit.Id) is { IsThere: true } post && post.Event == target)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Its own at <paramref name="target"/>.</summary>
    public List<EntityId> UnitsAt(EntityId target)
    {
        List<EntityId> units = [];
        foreach (UnitState unit in world.Units)
        {
            if (unit.IsAlive && (world.Match.DeliveryOf(unit.Id)?.Event == target || (IsFetchedFrom(target) && world.Match.FetchOf(unit.Id) != null) || world.Match.PostOf(unit.Id)?.Event == target))
            {
                units.Add(unit.Id);
            }
        }

        return units;
    }

    /// <summary>How many of its own work in <paramref name="building"/>, and how many are on their way into it.</summary>
    public int CrewOf(BuildingState building) => world.Match.CountInside(building.Id) + world.Match.CountGoingToCrew(building.Id);

    /// <summary>How many are inside <paramref name="building"/>.</summary>
    public int InsideOf(BuildingState building) => world.Match.CountInside(building.Id);

    /// <summary>Lets everybody out of <paramref name="building"/>.</summary>
    public void CallOut(BuildingState building) => world.ReleaseCrew(building, []);

    /// <summary>Its fighters that can go now: awake, armed and in no attack.</summary>
    public List<UnitState> Fighters(Func<UnitState, bool> isTaken)
    {
        List<UnitState> fighters = [];
        foreach (UnitState unit in world.Units)
        {
            if (unit is { IsAlive: true, Weapon: { CanStrike: true } } && world.IsFighter(unit) && !isTaken(unit))
            {
                fighters.Add(unit);
            }
        }

        return fighters;
    }

    /// <summary>How many hostile creatures and fighters it sees within <paramref name="radius"/> metres of <paramref name="place"/>.</summary>
    public int ThreatsNear(Vector3 place, float radius)
    {
        int threats = 0;
        foreach (UnitState unit in world.Match.Units)
        {
            threats += unit is { IsAlive: true, Weapon: not null } && unit.Side != Side && BotWorld.HorizontalSqrDistance(unit.Position, place) <= radius * radius
                && world.IsVisible(unit.Id) && world.Match.IsHostile(unit, Side) ? 1 : 0;
        }

        return threats;
    }

    /// <summary>How many beds nobody sleeps in, less those it keeps.</summary>
    public int SpareBeds => SimMath.Max(0, world.Match.BedsOf(Side) - _people - rules.KeptBeds);

    /// <summary>True for one of its own that is inside a building.</summary>
    public bool IsIndoors(EntityId unit)
    {
        foreach (UnitState inside in world.Match.UnitsInside)
        {
            if (inside.Id == unit)
            {
                return inside.IsAlive;
            }
        }

        return false;
    }

    /// <summary>True for one that is on its way into a building.</summary>
    public bool IsGoingIn(EntityId unit) => world.Unit(unit) is UnitState walker && BotEconomyDirector.IsGoingInside(world, walker);

    public EntityId HqId => world.Hq!.Id;

    /// <summary>Its Hero, when that is out of its building and well enough to be told anything.</summary>
    public UnitState? Hero => world.Match.HeroOf(Side) is { IsAlive: true } own && world.Unit(own.Unit) is { IsAlive: true, Hero: not null, Weapon: not null } hero ? hero : null;

    /// <summary>Where the nearest rival lives whose HQ it knows.</summary>
    public Vector3? RivalHome => world.FindNearestEnemyHq()?.Position;

    /// <summary>How near the straight line between two places comes to its HQ, in metres.</summary>
    public float MetersFromHome(Vector3 from, Vector3 to)
    {
        Vector2 start = new(from.X, from.Z);
        Vector2 way = new Vector2(to.X, to.Z) - start;
        Vector2 home = new Vector2(Home.X, Home.Z) - start;
        float share = SimMath.Clamp(Vector2.Dot(home, way) / SimMath.Max(0.01f, way.LengthSquared()), 0f, 1f);
        return (home - (way * share)).Length();
    }

    /// <summary>True for a technology it doesn't know, or anything that is no technology.</summary>
    public bool CanLearn(DefinitionId idea) => world.Match.ResearchOf(Side) is not { } research || research.Tree.NumberOf(idea) is not int technology || !research.Known.Contains(technology);

    /// <summary>The Knowledge a technology takes; 0 for anything else.</summary>
    public int KnowledgeOf(DefinitionId idea) => world.Match.ResearchOf(Side) is { } research && research.Tree.NumberOf(idea) is int technology ? research.Tree[technology].Knowledge : 0;

    /// <summary>What it knows about sending envoys; null when it can't.</summary>
    public SendEnvoys? Envoys => world.Match.LearnedEffect<SendEnvoys>(Side);

    /// <summary>In how many seconds the one it has in the chair of a court may forbid all attacks; null when it has nobody there.</summary>
    public float? ChairRest => world.Match.ChairRestOf(Side);

    public int CountOf(DefinitionId building) => world.CountBuildings(building);

    /// <summary>A crossing of its own roads that has no <paramref name="lamp"/>.</summary>
    public Vector3? DarkCrossing(DefinitionId lamp, float reach) => world.Match.DarkCrossingOf(Side, lamp, reach);

    public bool CanAfford(DefinitionId building) => world.MayPlace(building) && world.CanSpend(world.BuildingCost(building));

    /// <summary>The Weather cycle that is on.</summary>
    public int Cycle => world.Match.WeatherCycle;

    // --- Orders ---------------------------------------------------------------------------------

    /// <summary>True once it has given an Order in this look: nobody does everything at once.</summary>
    public bool HasActed { get; private set; }

    /// <summary>Why the last Order was refused; <see cref="OrderRejection.None"/> when it wasn't.</summary>
    public OrderRejection Refusal { get; private set; }

    public bool Does(MatchOrder order)
    {
        OrderOutcome outcome = world.Submit(order);
        bool isDone = outcome.Applied;
        Refusal = outcome.Rejection;
        HasActed |= isDone;
        _isCounted = false;
        return isDone;
    }

    /// <summary>Sends <paramref name="units"/> home.</summary>
    public void SendHome(IReadOnlyList<EntityId> units)
    {
        List<EntityId> outside = [];
        foreach (EntityId unit in units)
        {
            if (world.Unit(unit) is { IsAlive: true })
            {
                outside.Add(unit);
            }
        }

        if (outside.Count > 0)
        {
            world.Move(outside, Home, 4f);
        }
    }

    /// <summary>The nearest cells to <paramref name="place"/> within <paramref name="cells"/> of it where <paramref name="building"/> can stand and <paramref name="walker"/>, if any, can walk to; null for none.</summary>
    public BuildPlacement? FindPlace(DefinitionId building, Vector3 place, int cells, EntityId walker)
    {
        BuildingRecord record = Definitions.GetBuilding(building);
        for (int ring = 0; ring <= cells; ring++)
        {
            for (int x = -ring; x <= ring; x++)
            {
                for (int z = -ring; z <= ring; z += SimMath.Abs(x) == ring ? 1 : SimMath.Max(1, ring * 2))
                {
                    BuildPlacement placement = world.GridPlacementNear(building, place + (new Vector3(x, 0f, z) * BuildGrid.CellSize));
                    if (world.CheckPlacement(building, placement).IsValid && (walker.IsNone || world.Match.TryValidateDestination(walker, world.Match.BuildGrid.CenterOf(record, placement), out _, out _, BuildGrid.CellSize)))
                    {
                        return placement;
                    }
                }
            }
        }

        return null;
    }

    public double SecondsToStorm => world.Match.SecondsToStorm ?? double.PositiveInfinity;

    /// <summary>Free ground for <paramref name="settlement"/> in its own town, near the HQ and after the first <paramref name="skip"/> places; null for none.</summary>
    public Vector3? FindRoomInTown(DefinitionId settlement, float range, int skip)
    {
        const int Ways = 12;
        for (float meters = range * 0.4f; meters < range; meters += BuildGrid.CellSize * 2f)
        {
            for (int i = 0; i < Ways; i++)
            {
                Vector3 point = BotWorld.OnRing(Home, (float)(i * 2d * SimMath.Pi / Ways), meters);
                if (world.Match.HasRoomFor(Side, settlement, point) && skip-- <= 0)
                {
                    return point;
                }
            }
        }

        return null;
    }

    private void Count()
    {
        if (_isCounted)
        {
            return;
        }

        _isCounted = true;
        _free.Clear();
        _people = 0;
        _away = 0;
        foreach (UnitState unit in world.Units)
        {
            if (!unit.IsAlive || unit.Gathering == null || unit.Hero != null)
            {
                continue;
            }

            _people++;
            if (IsBusy(unit.Id) || abroad.Contains(unit.Id))
            {
                _away++;
            }
            else if (unit is { Hurt: null, CanWork: true } && !world.Match.HasWalkedOut(unit.Id) && !world.Match.IsSheltering(unit.Id) && !BotEconomyDirector.IsGoingInside(world, unit) && unit.Builder is not { ConstructionSite.IsNone: false })
            {
                _free.Add(unit);
            }
        }

        foreach (UnitState unit in world.Match.UnitsInside)
        {
            if (unit.Side == Side && unit.IsAlive && unit.Gathering != null)
            {
                _people++;
                _away += abroad.Contains(unit.Id) ? 1 : 0;
            }
        }
    }

    private static double SpeedOfWorkers(BotWorld world)
    {
        foreach (UnitState unit in world.Units)
        {
            if (unit.Gathering != null && unit.Hero == null)
            {
                return SimMath.Max(0.5d, world.Match.Definitions.GetUnit(unit.Definition).Speed);
            }
        }

        return 3d;
    }
}

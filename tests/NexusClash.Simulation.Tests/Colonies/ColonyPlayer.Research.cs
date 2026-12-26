using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Carts;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Research;
using NexusClash.Simulation.Tests.Research;
using NexusClash.Simulation.Units;
using NexusClash.Simulation.Weather;

namespace NexusClash.Simulation.Tests.Colonies;

/// <summary>What it studies and does with that, when it follows a <see cref="ResearchPath"/>: nothing but Orders too.</summary>
internal sealed partial class ColonyPlayer
{
    private static readonly DefinitionId _hall = new("study_hall");
    private static readonly DefinitionId _tent = new("field_laboratory");

    private readonly HashSet<DefinitionId> _learned = [];
    private readonly Dictionary<string, int> _used = [];
    private bool? _dome;

    /// <summary>The path it follows; null for a colony that studies nothing.</summary>
    public ResearchPath? Path { get; init; }

    /// <summary>Each technology it learned, and in which tick.</summary>
    public List<(DefinitionId Technology, long Tick)> Learned { get; } = [];

    /// <summary>What it did with its technologies, and how often an Order for that was taken.</summary>
    public IReadOnlyDictionary<string, int> Used => _used;

    public int FighterCount => _match.Units.Count(unit => unit.Side == side && unit.IsAlive && unit is { Weapon: not null, Gathering: null, Hero: null });

    private SideResearch Notes => _match.ResearchOf(side)!;

    private long Second => _match.Tick / TickRate.TicksPerSecond;

    /// <summary>It begins with what the Tiers below <paramref name="tier"/> of its path taught it.</summary>
    public void StageLearned(Match match, int tier)
    {
        DefinitionId[] known = [.. Path!.Technologies.Take(tier).SelectMany(each => each).Select(id => new DefinitionId(id))];
        match.StageTechnologies(side, known);
        _learned.UnionWith(known);
        foreach (BuildingState hall in Own().Where(building => tier > 1 && building.Definition == _hall).Take(1).ToArray())
        {
            hall.Works.Begin(UpgradeKind.Bigger, 1);
        }
    }

    private bool Knows(string technology) => _learned.Contains(new DefinitionId(technology));

    /// <summary>Gives an Order for something that <paramref name="technology"/> allows.</summary>
    private bool Use(string technology, MatchOrder order)
    {
        OrderOutcome outcome = _sink.Submit(side, order);
        if (outcome.Applied)
        {
            _used[technology] = _used.GetValueOrDefault(technology) + 1;
        }
        else
        {
            _refused.Add($"{technology}: {order.Kind} {outcome.Rejection}");
        }

        return outcome.Applied;
    }

    private void MindResearch()
    {
        if (Path == null)
        {
            return;
        }

        foreach (TechnologyRecord technology in Notes.Tree.Technologies.Where(technology => !_learned.Contains(technology.Id) && Notes.Known.Contains(Notes.Tree.NumberOf(technology.Id)!.Value)))
        {
            _learned.Add(technology.Id);
            Learned.Add((technology.Id, _match.Tick));
        }

        MindFighters();
        MindDome();
        if (Second % 5 != 0)
        {
            return;
        }

        foreach (string id in Path.Technologies.Take(Tier + 1).SelectMany(each => each).Where(id => !Knows(id) && !Notes.Expected.Contains(Notes.Tree.NumberOf(new DefinitionId(id))!.Value)))
        {
            Submit(MatchOrder.QueueStudy(side, new DefinitionId(id)));
        }

        foreach (BuildingState hall in Standing(_hall.Value).Take(1).Where(hall => Tier > 0 && !hall.Works.IsBigger && hall.Works.Planned == UpgradeKind.None && Stock("stone") >= 40 && Stock("metal") >= 10 && Stock("glass") >= 6).ToArray())
        {
            Submit(MatchOrder.MakeBigger(side, hall.Id));
        }

        foreach (BuildingState range in Standing("testing_range").ToArray())
        {
            TestRecord[] tests = [.. _match.Definitions.GetBuilding(range.Definition).Study!.Tests.Where(test => Stock(test.Good) >= test.Amount * 2)];
            if (tests.Length > 0)
            {
                Submit(MatchOrder.SetTest(side, range.Id, tests.MaxBy(test => (float)test.Knowledge / test.Seconds)!.Good));
            }
        }

        if (!_match.IsStormOn && !_match.IsBellOn(side))
        {
            LightGenerators();
            BringToHalls();
        }

        MindTent();
        if (_match.Weather!.Phase != WeatherPhase.Storm)
        {
            UseIndustry();
            UseStatecraft();
        }

        UseWeather();
    }

    /// <summary>Those who are free and wait for no Order, the nearest to <paramref name="near"/> first.</summary>
    private IEnumerable<UnitState> Hands(Vector3 near) => People().Where(unit => _jobs.TryGetValue(unit.Id, out Post post) && post.Name == ColonyPlan.Free && !IsBusy(unit) && !unit.IsFlat && unit is { Hurt: null, Protest: null, HasSeized: false }
        && unit.Inside.IsNone && _match.WheelOf(unit.Id).IsNone && _match.Stores!.AskOf(unit.Id) == null).OrderBy(unit => Distance(unit.Position, near));

    /// <summary>A dark hall learns nothing, so whoever hauls goes to the wheel first.</summary>
    private void LightGenerators()
    {
        foreach (BuildingState generator in Standing("generator").Where(building => building.Power.IsCold && !building.Conditions.IsBroken && _match.CountAtWheel(building, withComing: true) == 0).ToArray())
        {
            if (Hands(generator.Position).Take(2).ToArray() is { Length: 2 } pair)
            {
                Order(MatchOrder.ForUnits(MatchOrderKind.StartGenerator, side, [pair[0].Id, pair[1].Id], generator.Id), pair);
            }
        }
    }

    /// <summary>What a study waits for is carried there from wherever it lies, as no line goes to a hall.</summary>
    private void BringToHalls()
    {
        foreach (BuildingState hall in Standing(_hall.Value).ToArray())
        {
            foreach (GoodAmount due in _match.GoodsStudyWaitsFor(hall))
            {
                int coming = People().Count(unit => _match.Stores!.AskOf(unit.Id) is { } ask && ask.To == hall.Id && ask.Good == due.Good);
                BuildingStores? from = _match.Stores!.Buildings.Where(at => at.Side == side && at.Building != hall.Id && ((at.Depot is { } depot && _match.Stores.HeldIn(depot)[due.Good] > 0) || (at.OutTray is { } tray && _match.Stores.HeldIn(tray)[due.Good] > 0)))
                    .MinBy(at => Distance(at.Position, hall.Position));
                if (coming == 0 && from != null && Hands(from.Position).FirstOrDefault() is UnitState porter)
                {
                    Order(MatchOrder.Carry(side, [porter.Id], hall.Id, from.Building, due.Good), porter);
                }
            }
        }
    }

    /// <summary>The dome is open in the Omen and until just before it is decided whether that is hit.</summary>
    private void MindDome()
    {
        bool isOpen = _match.Weather!.Phase == WeatherPhase.Omen || (_match.IsStormOn && _match.SecondsToStormOrEnd > (_match.Mode.Weather!.StormSeconds / 2f) + 3f);
        if (_dome != isOpen && Standing("observatory").FirstOrDefault() is BuildingState observatory)
        {
            _dome = isOpen;
            Submit(MatchOrder.SetDome(side, observatory.Id, isOpen));
        }
    }

    private void MindFighters()
    {
        DefinitionId fighter = new("combat_robot");
        if (FighterCount < Path!.Fighters[Tier] && Standing().FirstOrDefault(building => _match.Definitions.GetBuilding(building.Definition).Produces.Contains(fighter)) is { ProductionBuilding: { HasActiveBuild: false, Waiting.Count: 0 } } factory)
        {
            Submit(MatchOrder.EnqueueUnit(side, factory.Id, fighter));
        }
    }

    /// <summary>One tent at a time beside the nearest strange place that nobody was at; what it finds is carried to the hall, and then it is taken down.</summary>
    private void MindTent()
    {
        if (Standing(_hall.Value).FirstOrDefault() is not BuildingState hall)
        {
            return;
        }

        DefinitionId sample = _match.Mode.Research!.Samples!.Good;
        BuildingState? tent = Own().FirstOrDefault(building => building.Definition == _tent);
        if (tent == null)
        {
            StrangePlace[] places = [.. _match.StrangePlaces.Where(place => !place.IsTaken && Distance(place.Position, Hq.Position) < 45f).OrderBy(place => Distance(place.Position, Hq.Position))];
            if (places.Length > 0 && CanSpare(_tent) && _match.Weather!.Phase == WeatherPhase.Calm)
            {
                _ = Place(_match.Definitions.GetBuilding(_tent), places[0].Position, at => Distance(at, places[0].Position) < 4.5f);
            }
        }
        else if (!tent.IsUnderConstruction)
        {
            int left = _match.Stores!.HeldIn(_match.Stores.At(tent.Id)!.OutTray!)[sample];
            if (left > 0 && _match.Stores.HeldIn(_match.Stores.At(hall.Id)!.InTray!)[sample] == 0
                && People().Where(unit => _jobs.TryGetValue(unit.Id, out Post post) && post.Name == ColonyPlan.Free && !IsBusy(unit) && _match.Stores.AskOf(unit.Id) == null).MinBy(unit => Distance(unit.Position, tent.Position)) is UnitState porter)
            {
                Order(MatchOrder.Carry(side, [porter.Id], hall.Id, tent.Id, sample), porter);
            }
            else if (left == 0 && !_match.StrangePlaces.Any(place => !place.IsTaken && Distance(place.Position, tent.Position) < 5f) && People().All(unit => _match.Stores.AskOf(unit.Id)?.From != tent.Id))
            {
                Submit(MatchOrder.ForBuilding(MatchOrderKind.Demolish, side, tent.Id));
            }
        }
    }

    /// <summary>True when it can pay for a building of its path and still go on with its plan.</summary>
    private bool CanSpare(DefinitionId building) => Own().Count(each => each.IsUnderConstruction) < MostSites
        && _match.Definitions.GetBuilding(building).Cost.All(cost => Stock(cost.Good) - Own().Sum(site => DueAt(site)[cost.Good]) >= cost.Amount + 10);

    /// <summary>Has <paramref name="count"/> of a building that <paramref name="technology"/> opens, as near to <paramref name="near"/> as it goes.</summary>
    private void Have(string technology, string building, int count, Vector3 near, Func<Vector3, bool>? suits = null)
    {
        DefinitionId id = new(building);
        if (Knows(technology) && _match.Definitions.HasBuilding(id) && Own().Count(each => each.Definition == id) < count && CanSpare(id) && Place(_match.Definitions.GetBuilding(id), near, suits ?? (_ => true)))
        {
            _used[technology] = _used.GetValueOrDefault(technology) + 1;
        }
    }

    private void UseIndustry()
    {
        BuildingState[] depots = [.. Standing("depot").OrderByDescending(depot => Distance(depot.Position, Hq.Position))];
        Vector3 far = depots.Length > 0 ? depots[0].Position : Hq.Position + new Vector3(16f, 0f, 0f);
        Have("waystations", "waystation", 2, Vector3.Lerp(Hq.Position, far, 0.6f));
        Have("field_camps", "field_camp", 1, far);
        Have("sounding_line", "sounding_line", 1, far);
        Have("wind_and_water", "great_wheel", 1, Hq.Position, InReach(Hq.Position));
        Have("common_store", "common_store", 1, Hq.Position);
        Have("everburning_furnace", "everburning_furnace", 1, Hq.Position, InReach(Hq.Position));
        if (_match.Deposits.Where(deposit => deposit.IsDepleted).MinBy(deposit => Distance(deposit.Position, Hq.Position)) is DepositState empty)
        {
            Have("second_seam", "deep_pit", 1, empty.Position, at => Distance(at, empty.Position) < 1.5f);
        }

        if (_match.Map?.Obstacles.OrderBy(rock => Distance(rock.GroundCenter, Hq.Position)).Select(rock => rock.GroundCenter).FirstOrDefault() is Vector3 rockAt)
        {
            Have("blasting_powder", "powder_charge", 1, rockAt);
        }

        if (Knows("swing_crews") && !_used.ContainsKey("swing_crews") && Notes.Effects.OfType<ShareCrews>().FirstOrDefault() is ShareCrews rule)
        {
            BuildingState[] own = [.. Standing()];
            if (own.SelectMany(one => own, (one, other) => (one, other)).FirstOrDefault(pair => _match.CanShareCrew(pair.one, pair.other, rule)) is { one: not null } pair)
            {
                Use("swing_crews", MatchOrder.ShareCrew(side, pair.one.Id, pair.other.Id));
            }
        }

        if (Knows("convoys") && _match.Fleet!.Lines.FirstOrDefault(line => line.Side == side && !line.IsConvoy) is CartLine single)
        {
            Use("convoys", MatchOrder.SetConvoy(side, single.Id, _match.Fleet.Rules.Convoy!.Departures[0]));
        }

        if (Knows("master_works") && !_used.ContainsKey("master_works") && Standing("toolmaker").FirstOrDefault() is BuildingState bench)
        {
            Use("master_works", MatchOrder.NameMaster(side, bench.Id, isNamed: true));
        }
    }

    private void UseWeather()
    {
        Have("storm_catchers", "storm_basin", 3, Hq.Position);
        Have("storm_harvest", "stormweed_field", 4, Hq.Position, at => Distance(at, Hq.Position) > 9f);
        Have("weather_engine", "weather_engine", 1, Hq.Position);
        if (Knows("ration_cards") && Second % 60 == 0 && _match.FactionOf(side).NeedFor(NeedKind.Food) != null)
        {
            Use("ration_cards", MatchOrder.ChooseRations(side, Meals < 10 ? 0 : 1));
        }

        if (Knows("storm_cellars") && Second % 30 == 0 && Stock("stone") >= 40 && Standing().FirstOrDefault(home => home.KnowHow.CellarPlaces == 0 && (home.Id == Hq.Id || _match.HousingOf(home) > 0 || home.Definition.Value == "shelter")) is BuildingState home)
        {
            Use("storm_cellars", MatchOrder.DigCellar(side, home.Id));
        }

        foreach (BuildingState basin in Standing("storm_basin").Where(basin => _match.CaughtPercentOf(basin) >= 50).ToArray())
        {
            Use("storm_catchers", MatchOrder.EmptyCatcher(side, basin.Id));
        }

        if (_match.Weather!.Phase == WeatherPhase.Calm && Standing("weather_engine").FirstOrDefault() is BuildingState engine)
        {
            Use("weather_engine", MatchOrder.PullLever(side, engine.Id, WeatherLever.Now));
        }
    }

    private void UseStatecraft()
    {
        Vector3 out20 = Hq.Position + new Vector3(18f, 0f, 0f);
        Have("border_stones", "border_stone", 4, Hq.Position, at => Distance(at, Hq.Position) > 12f);
        Have("free_port", "market_post", 1, out20);
        Have("the_assembly", "assembly_table", 1, Hq.Position);
        if (Knows("free_port") && !_used.ContainsKey("open port") && Standing("market_post").FirstOrDefault() is BuildingState port)
        {
            Use("open port", MatchOrder.SetPort(side, port.Id, opens: true));
        }

        if (Second % 60 != 0)
        {
            return;
        }

        if (Knows("citizen_levy") && !_used.ContainsKey("citizen_levy"))
        {
            Use("citizen_levy", MatchOrder.CallLevy(side));
        }

        if (Knows("paid_ears") && _used.GetValueOrDefault("paid_ears") < 3 && _match.Buildings.Where(building => building.IsAlive && building.Side != side && building.Side != SideId.Neutral).ToArray() is { Length: > 0 } theirs)
        {
            Use("paid_ears", MatchOrder.BuyEar(side, theirs[_used.GetValueOrDefault("paid_ears") % theirs.Length].Id));
        }

        if (Knows("the_assembly") && Standing("assembly_table").FirstOrDefault() is BuildingState table)
        {
            Use("call_assembly", MatchOrder.CallAssembly(side, table.Id, new DefinitionId("safe_roads")));
        }
    }
}

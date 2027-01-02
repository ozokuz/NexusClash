using System.Collections.Generic;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Combat;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Fog;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Production;
using NexusClash.Simulation.Profiling;
using NexusClash.Simulation.Units;

namespace NexusClash.Simulation.Views;

/// <summary>
/// The fog filter: what a <see cref="Viewer"/> may know of a match (<see cref="Observe"/>) and of
/// its tick events (<see cref="FilterEvents(IEnumerable{TickEvent}, MatchView?, MatchView)"/>). Another Team's entities appear only while seen
/// (buildings and Deposits also while remembered), and never with their details.
/// </summary>
public static partial class Observer
{
    /// <summary>How far a shot into the fog shows from the muzzle of a shooter the viewer sees.</summary>
    public const float ShotIntoFogLength = 1.5f;

    /// <summary>What <paramref name="viewer"/> may know of <paramref name="match"/> now.</summary>
    public static MatchView Observe(Match match, Viewer viewer)
    {
        System.ArgumentNullException.ThrowIfNull(match);
        System.ArgumentNullException.ThrowIfNull(viewer);
        ISimulationProfiler? profiler = match.Profiler;
        if (profiler == null)
        {
            return ObserveCore(match, viewer);
        }

        profiler.BeginSection(SimulationProfileSection.Observe);
        try
        {
            return ObserveCore(match, viewer);
        }
        finally
        {
            profiler.EndSection(SimulationProfileSection.Observe);
        }
    }

    private static MatchView ObserveCore(Match match, Viewer viewer)
    {
        match.RefreshCover();
        FogOfWar fog = match.Fog;
        SideId? side = SightOf(match, viewer);
        viewer = side == null ? Viewer.Spectator : viewer;
        SideId? seat = viewer.Side;
        MatchFormat format = match.Settings.Format;
        bool Mine(SideId owner) => seat == null || match.Control.MayOrder(seat.Value, owner);
        TeamFog? teamFog = side is SideId own && fog.Enabled ? fog.TeamOf(own) : null;
        using FogOfWar.StillScope still = fog.WhileNothingMoves();
        using Match.CountScope counts = match.CountNewcomersOnce();

        SideId? trader = TraderOf(match, seat);
        List<SideView> sides = new();
        foreach (SideId each in MatchFormats.Sides(format))
        {
            bool mine = Mine(each);
            bool readsBooks = mine || match.ReadsBooksOf(seat!.Value, each);
            sides.Add(new SideView(
                each, match.TeamOf(each),
                match.FactionOf(each).Id,
                match.IsDefeated(each),
                readsBooks || match.HasOpenBooks(each) || match.KnowsStockpileOf(seat!.Value, each) ? match.Goods.Available(each, GoodsContext.SideWide) : null,
                mine ? match.UnitCountOf(each) : null,
                mine ? match.UnitCapOf(each) : match.HeardUnitCapOf(each),
                mine ? HeroOf(match, each) : null,
                mine ? match.HalfPlacesUsedBy(each) : null)
            {
                Owner = match.IsBranch(each) ? match.OwnerOf(each) : null,
                RuleStates = RuleStatesOf(match, each, side, mine),
                Books = readsBooks ? BooksViewOf(match, each) : null,
                Worth = WorthViewOf(match, each, mine),
                Shares = SharesViewOf(match, each, trader, Mine),
                Land = mine ? LandViewOf(match, each) : null,
                Broker = mine ? BrokerViewOf(match, each) : null,
                Pocket = readsBooks ? PocketViewOf(match, each) : null,
                MarketLines = readsBooks || match.ReadsLinesOf(seat!.Value, each) ? match.MarketLinesOf(each)?.Set : null,
                Power = mine ? PowerTotalsOf(match, each) : null,
                Tier = TierViewOf(match, each, mine, side),
                Research = ResearchViewOf(match, each, mine, side),
                Food = mine ? match.FoodOf(each) : null,
                Mood = mine ? MoodViewOf(match, each) : null,
                Shelter = mine ? ShelterViewOf(match, each) : null,
                Offers = mine ? OffersViewOf(match, each) : null,
            });
        }

        List<UnitView> units = new();
        foreach (UnitState unit in match.Units)
        {
            if (!unit.IsAlive)
            {
                continue;
            }

            bool team = IsTeam(match, side, unit.Side);
            if (!team && !match.KnowsWhere(side!.Value, unit))
            {
                continue;
            }

            units.Add(new UnitView(
                unit.Id,
                unit.Side,
                unit.Definition,
                unit.Position,
                unit.Yaw,
                unit.Hp,
                unit.MaxHp,
                (unit.Mover.IsMoving && unit.CanAct) || match.PullsNow(unit),
                team ? DetailOf(match, unit, Mine(unit.Side), side) : null,
                ConditionsOf(match, unit, team),
                unit.Conditions.Armour,
                unit.Conditions.SightLimit)
            {
                Goal = unit.Neutral?.Goal.Kind,
                Load = match.Stores == null ? null : LoadOf(unit),
            });
        }

        List<BuildingView> buildings = new();
        foreach (BuildingState building in match.Buildings)
        {
            if (!building.IsAlive)
            {
                continue;
            }

            bool team = IsTeam(match, side, building.Side);
            bool seen = team || fog.IsVisibleTo(side!.Value, building.Id);
            if (seen)
            {
                buildings.Add(new BuildingView(
                    building.Id,
                    building.Side,
                    building.Definition,
                    building.Position,
                    building.Yaw,
                    building.Footprint,
                    false,
                    building.Hp,
                    building.MaxHp,
                    building.IsUnderConstruction,
                    building.ConstructionProgress,
                    building.IsDeconstructing,
                    building.DeconstructProgress,
                    team ? DetailOf(match, building, ownGoods: building.Side != SideId.Neutral && Mine(building.Side), side) : null,
                    ConditionsOf(match, building, side),
                    SwitchOf(building),
                    UpgradeOf(match, building),
                    FoldingOf(match, building, team))
                {
                    Stores = StoresOf(match, building, team),
                    Power = PowerOf(match, building, team),
                    Commons = CommonsViewOf(match, building, team),
                    Guests = GuestsAt(match, building),
                    Tier = match.TierShownAt(building),
                    Post = PostOf(match, building),
                    KnowHow = KnowHowOf(match, building, team, side),
                    Learning = LearningOf(match, building),
                    Way = team ? building.Way : [],
                });
            }
            else if (teamFog != null && teamFog.TryGetRememberedBuilding(building.Id, out RememberedBuilding memory))
            {
                buildings.Add(Remembered(building.Id, memory));
            }
        }

        // Found buildings destroyed out of the Team's sight still show as it remembers them.
        if (teamFog != null)
        {
            bool added = false;
            foreach (EntityId id in teamFog.DiscoveredBuildings)
            {
                if ((!match.TryGetBuilding(id, out BuildingState live) || !live.IsAlive)
                    && teamFog.TryGetRememberedBuilding(id, out RememberedBuilding memory))
                {
                    buildings.Add(Remembered(id, memory));
                    added = true;
                }
            }

            if (added)
            {
                buildings.Sort(static (a, b) => a.Id.CompareTo(b.Id));
            }
        }

        List<DepositView> deposits = new();
        foreach (DepositState deposit in match.Deposits)
        {
            if (side == null || !fog.Enabled)
            {
                deposits.Add(Shown(deposit, deposit.RemainingYield, isVisible: true, deposit.Youth, deposit.StandsEmpty, match.IsBurning(deposit.Id)));
                continue;
            }

            if ((!deposit.IsDepleted || teamFog!.HasDiscoveredDeposit(deposit.Id)) && fog.SeesPlaceOf(side.Value, deposit))
            {
                deposits.Add(Shown(deposit, deposit.RemainingYield, isVisible: true, deposit.Youth, deposit.StandsEmpty, match.IsBurning(deposit.Id)));
            }
            else if (teamFog!.HasDiscoveredDeposit(deposit.Id))
            {
                int yield = teamFog.TryGetLastSeenYield(deposit.Id, out int seen) ? seen : deposit.MaxYield;
                deposits.Add(Shown(deposit, yield, isVisible: false, teamFog.LastSeenYouthOf(deposit.Id), deposit.MaxYield == 0 && !teamFog.RemembersGone(deposit.Id)));
            }
        }

        return new MatchView(
            match.Tick,
            match.ViewEpoch,
            viewer,
            [.. sides],
            [.. units],
            [.. buildings],
            [.. deposits],
            teamFog,
            match.Outcome)
        {
            Areas = AreasFor(match, fog, side),
            Piles = PilesFor(match, side),
            Borders = BordersFor(match, side),
            Ears = EarsFor(match, Mine),
            Ports = PortsFor(match, side),
            Assembly = AssemblyOf(match),
            Wounded = WoundedFor(match, side),
            Roads = RoadsFor(match, side),
            Carts = CartsFor(match, side),
            Links = LinksFor(match, side),
            ClearOrders = ClearOrdersOf(match, side),
            Smokes = side is SideId watching ? match.SmokeSeenBy(watching) : [],
            BrokenBeams = BrokenBeamsFor(match, side),
            GoneRocks = match.GoneRocks,
            Weather = WeatherViewOf(match, side),
            Ground = GroundViewOf(match),
            Patience = match.PatienceViewOf(),
            ComingDeposits = ComingFor(match, side),
            BoughtDeposits = match.BoughtDeposits(),
            StrangePlaces = StrangePlacesFor(match, side),
            CarriedBuildings = CarriedBuildingsFor(match, side),
            Market = MarketOf(match, seat),
            Land = LandOf(match, side),
            Fences = FencesOf(match, seat),
            Controlled = seat is SideId ordering ? [.. match.Control.SidesOf(ordering)] : [],
            Buyouts = BuyoutsOf(match),
            BackMarket = BackMarketOf(match),
            Cards = CardsOf(match, side, seat),
            Tells = TellsOf(match, seat),
            AuctionHouse = AuctionHouseOf(match, seat),
            Shocks = ShocksOf(match, seat),
            Events = MapEventsOf(match, seat),
            Peoples = PeoplesOf(match, seat),
            Glades = GladesOf(match, side),
        };
    }

    private static List<TickEvent> Filter(
        IEnumerable<TickEvent> events,
        Viewer viewer,
        MatchView? before,
        int epoch,
        System.Func<EntityId, bool> seesNow,
        System.Func<Vector3, bool> seesPlace,
        System.Func<TickEvent, bool> knowsPlace,
        System.Func<Vector3, bool> knowsInside,
        System.Func<SideId, bool> isTeam,
        System.Func<EntityId, SideId?> sideOf)
    {
        System.ArgumentNullException.ThrowIfNull(events);
        List<TickEvent> visible = new();
        if (viewer.IsSpectator)
        {
            visible.AddRange(events);
            return visible;
        }

        bool Saw(EntityId id) => !id.IsNone && (seesNow(id) || (before != null && before.Epoch == epoch && before.Sees(id)));
        foreach (TickEvent tickEvent in events)
        {
            switch (tickEvent)
            {
                case ShotFired shot:
                    if (Saw(shot.Shooter))
                    {
                        visible.Add(Saw(shot.Target) ? shot : IntoTheFog(shot));
                    }
                    else if (Saw(shot.Target) && sideOf(shot.Target) is SideId targetSide)
                    {
                        visible.Add(new UnseenShot(shot.Tick, targetSide, shot.TargetPoint, shot.Target, shot.Result, shot.BlastRadius));
                    }

                    break;
                case EntityDamaged damaged:
                    if (Saw(damaged.Target))
                    {
                        visible.Add(damaged.Source.IsNone || Saw(damaged.Source) ? damaged : damaged with { Source = EntityId.None });
                    }

                    break;
                case EntityDestroyed destroyed:
                    // Its own Team's Units die inside buildings too, where no view lists them.
                    if (Saw(destroyed.Entity) || isTeam(destroyed.Side))
                    {
                        visible.Add(destroyed);
                    }

                    break;
                case StudiesLost or CombatStopped or SiteWayLost or HqDamaged or UnitProduced or CardStarted or ClosingInsured or RobberyStarted or TierTakenOver or BatteryLow or RobotFlat or GladeGoodsBrought or AirLow or OutOfAir or UnitsWashedAshore or BuildingBuried or BellRung or StormPassed or PeopleWalkedOut or WishGranted or PeopleLeft or PeopleJoined or UnitsSeized or UnitsGoOn or EnemySighted or BorderCrossed or GladeAsked or RelicRang or RelicStolen:
                    if (isTeam(tickEvent.Side))
                    {
                        visible.Add(tickEvent);
                    }

                    break;
                case GoodsStolen or BatchSpoiled or OfferMade or OfferEnded or DealEnded or BreakthroughMade or HearsayGained or KnowledgeGained or EarNews:
                    // A Stockpile is private and so is what a Side agrees with another or learns, so not even an ally hears of it.
                    if (tickEvent.Side == viewer.Side)
                    {
                        visible.Add(tickEvent);
                    }

                    break;
                case TestHeard heard:
                    // Everybody hears where it is; what it is, who sees the building.
                    visible.Add(isTeam(heard.Side) || Saw(heard.Range) ? heard : heard with { Range = EntityId.None, Good = null });
                    break;
                case TechnologyFinished finished:
                    visible.Add(finished.Side == viewer.Side ? finished : AsRivalsHear(finished));
                    break;
                case StudyBegan study:
                    visible.Add(study.Side == viewer.Side ? study : study with { Position = default });
                    break;
                case StatecraftNews or LevyCalled or TierUpgradeBegan or TierReached:
                    visible.Add(isTeam(tickEvent.Side) || knowsPlace(tickEvent) ? tickEvent : WithoutPlace(tickEvent));
                    break;
                case BuildingExploded exploded:
                    if (isTeam(exploded.Side) || Saw(exploded.Building))
                    {
                        visible.Add(exploded);
                    }

                    break;
                case PostTaken taken:
                    if (isTeam(taken.Side) || isTeam(taken.By) || Saw(taken.Post))
                    {
                        visible.Add(taken);
                    }

                    break;
                case CartTaken robbed:
                    if (isTeam(robbed.Side) || isTeam(robbed.By) || Saw(robbed.Cart))
                    {
                        visible.Add(robbed);
                    }

                    break;
                case DriveInDanger danger:
                    if (isTeam(danger.Side) || Saw(danger.Building))
                    {
                        visible.Add(danger);
                    }

                    break;
                case GroundStruck struck:
                    visible.Add(isTeam(struck.Side) ? struck : FromAfar(struck));
                    break;
                case LeverPulled pulled:
                    visible.Add(isTeam(pulled.Side) || Saw(pulled.Engine) ? pulled : pulled with { Engine = EntityId.None });
                    break;
                case PitFellIn fell:
                    if (isTeam(fell.Side) || Saw(fell.Pit))
                    {
                        visible.Add(fell);
                    }

                    break;
                case AccumulatorBurst or BuildingBurned:
                    if (isTeam(tickEvent.Side) || Saw(tickEvent is BuildingBurned burned ? burned.Building : ((AccumulatorBurst)tickEvent).Building))
                    {
                        visible.Add(tickEvent);
                    }

                    break;
                case NetworkBurnedOut network:
                    if (isTeam(network.Side) || Saw(network.Building))
                    {
                        visible.Add(network);
                    }

                    break;
                case LightningStruck strike:
                    if ((strike.Side != SideId.Neutral && isTeam(strike.Side)) || Saw(strike.Target) || seesPlace(strike.Position))
                    {
                        visible.Add(strike);
                    }

                    break;
                case AbilityBlast blast:
                    if ((blast.IsKnownToTeam && isTeam(blast.Side)) || seesPlace(blast.Position))
                    {
                        visible.Add(isTeam(blast.Side) || Saw(blast.Caster) ? blast : blast with { Caster = EntityId.None, From = blast.Position });
                    }

                    break;
                case ConstructionFinished finished:
                    if (isTeam(finished.Side) || Saw(finished.Building))
                    {
                        visible.Add(finished);
                    }

                    break;
                case AbilityCast cast:
                    if (isTeam(cast.Side) || (!cast.IsSecret && Saw(cast.Caster)))
                    {
                        // Where it was cast shows only with what it was cast on.
                        visible.Add(isTeam(cast.Side) || cast.Target.IsNone || Saw(cast.Target)
                            ? cast
                            : cast with { Target = EntityId.None, Point = cast.Position });
                    }

                    break;
                case ForbiddenNews { Kind: ForbiddenNewsKind.GladeWoke or ForbiddenNewsKind.CoverClosed or ForbiddenNewsKind.GuardianHungry or ForbiddenNewsKind.GuardianTurned } told:
                    // Which Glades are open and who keeps a guardian where is no public matter, unlike the rest of this news. Whoever sees a Glade wake up knows it.
                    if (isTeam(told.Side) || (told.Kind is ForbiddenNewsKind.GladeWoke or ForbiddenNewsKind.CoverClosed && seesPlace(told.Position)))
                    {
                        visible.Add(told);
                    }

                    break;
                case GladeOpened or GladeAnswered:
                    if (tickEvent is GladeOpened { IsLoud: true } or GladeAnswered { IsLoud: true } || isTeam(tickEvent.Side) || seesPlace(tickEvent.Position))
                    {
                        visible.Add(tickEvent);
                    }

                    break;
                case ForbiddenNews { Kind: ForbiddenNewsKind.DangerEnded } danger:
                    // It is about another Glade, and what is in that one only some know.
                    visible.Add(knowsInside(danger.Position) ? danger : danger with { Thing = null });
                    break;
                case PeopleTurned people:
                    // What peoples think of whom is public. A complaint is between two Sides.
                    if (people.News is not (PeopleNews.Accused or PeopleNews.CaseWon or PeopleNews.CaseLost or PeopleNews.Settled or PeopleNews.Withdrawn or PeopleNews.EnvoyRefused) || isTeam(people.Side))
                    {
                        visible.Add(tickEvent);
                    }

                    break;
                case MapEventTurned:
                    // The Call and the Close are for everybody. A Rumour is no event: who may hear it is up to MapEventsOf.
                    visible.Add(tickEvent);
                    break;
                default:
                    // Defeats, the bells of an upgrade, a Shelter somebody broke open and the match's end are public.
                    visible.Add(tickEvent);
                    break;
            }
        }

        return visible;
    }

    /// <summary><paramref name="deposit"/> with what the viewer knows of what can change about it.</summary>
    private static DepositView Shown(DepositState deposit, int yield, bool isVisible, DepositYouth youth, bool standsEmpty, bool isBurning = false) =>
        new(deposit.Id, deposit.Good, deposit.Position, deposit.MaxYield, yield, isVisible, deposit.Kind)
        {
            Footprint = deposit.Footprint,
            Fill = deposit.Fill?.Id,
            IsForStations = deposit.IsForStations,
            IsFixed = deposit.Fill is { IsFixed: true },
            IsBurning = isBurning,
            Youth = youth,
            StandsEmpty = standsEmpty,
            ClearedPercent = isVisible ? deposit.ClearedPercent : 0,
        };

    private static BuildingView Remembered(EntityId id, RememberedBuilding memory) =>
        new(id, memory.Side, memory.Definition, memory.Position, memory.Yaw, memory.Footprint, true, null, memory.MaxHp, null, null, null, null, null) { Tier = memory.Tier };

    private static UnitDetail DetailOf(Match match, UnitState unit, bool withRoute, SideId? viewer)
    {
        GatheringState? gathering = unit.Gathering;
        BuilderState? builder = unit.Builder;
        WeaponState? combat = unit.Weapon;
        return new UnitDetail(
            gathering?.Phase,
            gathering?.CargoType ?? unit.Stolen?.Good ?? unit.Hero?.CargoType,
            gathering?.CargoAmount ?? unit.Stolen?.Amount ?? unit.Hero?.CargoAmount ?? 0,
            match.CargoCapacityOf(unit),
            builder?.Phase,
            combat?.Order,
            combat?.Stop ?? CombatStop.None,
            combat is { HasMagazine: true } ? combat.Ammo : null,
            combat?.MagazineCapacity ?? 0,
            combat?.AutoRearm ?? false,
            unit.Queue.Count,
            withRoute ? RouteOf(match, unit, viewer) : null,
            ActivityOf(match, unit, viewer),
            TargetsOf(match, unit, viewer),
            match.IsUnitIdle(unit.Id) && !match.IsHauler(unit.Id) && unit.Hurt == null,
            match.EndsWithLoopingOrder(unit.Id),
            gathering?.IsOneTimeDelivery ?? false,
            builder != null && match.IsActivelyBuilding(unit.Id, builder.ConstructionSite),
            match.JobAfterOrdersOf(unit),
            HeroPartOf(match, unit, isOwn: withRoute))
        {
            HaulsFor = match.Stores?.DepotOfHauler(unit.Id) ?? EntityId.None,
            Battery = BatteryOf(match, unit),
            Air = AirOf(unit),
            Supply = SupplyOf(match, unit),
            CanRearm = match.CanRearm(unit),
        };
    }

    /// <summary>What <paramref name="unit"/>'s Order works on, naming only what the viewer may know.</summary>
    private static OrderTargets TargetsOf(Match match, UnitState unit, SideId? viewer)
    {
        EntityId Known(EntityId id) => TryLocate(match, id, viewer, out _) ? id : EntityId.None;
        return new OrderTargets(
            Known(unit.Gathering?.Station ?? EntityId.None),
            KnownDeposit(match, unit.Gathering?.Deposit ?? EntityId.None, viewer),
            Known(unit.Builder?.ConstructionSite ?? EntityId.None),
            unit.Weapon is { Target: { IsLive: true } target } ? Known(target.Id) : EntityId.None,
            Known(unit.Weapon?.RearmStation ?? EntityId.None));
    }

    /// <summary><paramref name="id"/> when the viewer sees that Deposit or its Team found it; otherwise none.</summary>
    private static EntityId KnownDeposit(Match match, EntityId id, SideId? viewer)
    {
        if (id.IsNone || !match.TryGetDeposit(id, out _))
        {
            return EntityId.None;
        }

        FogOfWar fog = match.Fog;
        return viewer is not SideId side || !fog.Enabled || fog.IsDepositVisible(side, id) || fog.TeamOf(side).HasDiscoveredDeposit(id)
            ? id
            : EntityId.None;
    }
}

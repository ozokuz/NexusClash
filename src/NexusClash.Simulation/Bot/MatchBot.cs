using System;
using System.Collections.Generic;
using NexusClash.Simulation.Bot.Business;
using NexusClash.Simulation.Bot.Field;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Units;

namespace NexusClash.Simulation.Bot;

/// <summary>
/// The single-difficulty Bot: an order source for one Side that plays by the same placement,
/// Stockpile, production, order and sight rules as a player, since every order it gives goes through
/// <see cref="Match.Submit"/>. It acts in the tick's Bot step: it answers damage to its HQs every
/// tick and decides once its decision interval has passed. Its own state (Reserve, wave, timers,
/// ground-path fields) is not match state: neither keyframed nor hashed. In a Match mode that is won on the Market it
/// thinks with <see cref="BusinessMind"/> and as its <see cref="Character"/> instead.
/// </summary>
public sealed class MatchBot : IOrderSource
{
    private readonly float _decisionInterval;
    private readonly BotGroundPaths _paths = new();
    private readonly BotPlacementPlanner _placement = new();
    private readonly BotEconomyDirector _economy;
    private readonly BotCombatDirector _combat;
    private readonly BotHeroDirector _hero;
    private readonly BotOathDirector _oaths = new();
    private readonly BotHoardDirector _hoard = new();
    private readonly BotThiefDirector _thieves = new();
    private readonly BotJams _jams = new();
    private readonly WayCutter _cutter = new();
    private readonly List<EntityId> _autoRearmOffUnits = new();
    private BotRoster? _roster;
    private BusinessMind? _business;
    private FieldMind? _field;
    private float _decisionAccumulator;

    /// <summary>
    /// A Bot for <paramref name="side"/>; a positive <paramref name="decisionInterval"/> overrides the tuning's. Its <paramref name="character"/> counts in a Match mode
    /// with characters, where it is the first of them when none is named.
    /// </summary>
    public MatchBot(SideId side, float decisionInterval = 0f, DefinitionId? character = null)
    {
        Side = side;
        Character = character;
        _decisionInterval = decisionInterval;
        _economy = new BotEconomyDirector(_placement, _oaths, _hoard);
        _hero = new BotHeroDirector(_oaths);
        _combat = new BotCombatDirector(_hero, _oaths, _hoard);
    }

    public SideId Side { get; }

    /// <summary>The character it was given (<see cref="BotCharacterRecord"/>); null for none.</summary>
    public DefinitionId? Character { get; }

    /// <summary>False stops the Bot deciding; it gives no orders until enabled again.</summary>
    public bool Enabled { get; set; } = true;

    public IReadOnlyList<EntityId> ReserveUnits => _combat.ReserveUnits;
    public IReadOnlyList<EntityId> AttackGroup => _combat.AttackGroup;

    /// <summary>Match time the Bot has decided over, in seconds.</summary>
    public float MatchElapsedSeconds { get; private set; }
    public float FirstAttackLaunchSeconds => _combat.FirstAttackLaunchSeconds;
    public int LaunchCount => _combat.LaunchCount;
    public bool FallbackTimerRunning => _combat.FallbackTimerRunning;
    public float FallbackTimerElapsed => _combat.FallbackTimerElapsed;
    public bool IsHqRecallActive => _combat.IsHqRecallActive;
    public bool IsAwaitingRegroup => _combat.IsAwaitingRegroup;

    /// <summary>True once the last decision found the opening build order of its Faction's plan done.</summary>
    public bool IsOpeningComplete => _economy.IsOpeningComplete;

    /// <summary>True when every Reserve slot holds a fully loaded fighting Unit.</summary>
    public bool HasFullReserve(Match match) => _combat.HasFullReserve(World(match, new RefusingSink()));

    public void Produce(Match match, MatchOrderPhase phase, IOrderSink sink)
    {
        ArgumentNullException.ThrowIfNull(match);
        ArgumentNullException.ThrowIfNull(sink);
        if (phase != MatchOrderPhase.Bots || !Enabled || match.Outcome.IsOver || match.IsDefeated(Side))
        {
            return;
        }

        if (match.Mode.BusinessBot is BusinessBotRecord business)
        {
            if (IsMyTurn(match, business))
            {
                MatchElapsedSeconds = (float)TickRate.SecondsOf(match.Tick);
                DoBusiness(match, business, sink);
            }

            return;
        }

        BotWorld w = World(match, sink);
        AnswerHqDamage(w);

        _decisionAccumulator += TickRate.TickSeconds;
        float configured = _decisionInterval > 0f ? _decisionInterval : w.Tuning.DecisionInterval;
        if (_decisionAccumulator >= SimMath.Max(0.05f, configured))
        {
            float step = _decisionAccumulator;
            _decisionAccumulator = 0f;
            Decide(w, step);
        }
    }

    /// <summary>Makes one decision now over <paramref name="deltaTime"/> seconds, whatever the interval; for tests.</summary>
    public void Decide(Match match, IOrderSink sink, float deltaTime)
    {
        ArgumentNullException.ThrowIfNull(match);
        ArgumentNullException.ThrowIfNull(sink);
        if (!Enabled || match.Outcome.IsOver)
        {
            return;
        }

        if (match.Mode.BusinessBot is BusinessBotRecord business)
        {
            MatchElapsedSeconds += deltaTime;
            DoBusiness(match, business, sink);
            return;
        }

        Decide(World(match, sink), deltaTime);
    }

    /// <summary>
    /// True once in each decision interval. The Bots take turns within it and the first of one interval is not the first of the next: all of them buy from the same Shelves, and when they
    /// chose in Seat order the last Seat found the opening Wood gone.
    /// </summary>
    private bool IsMyTurn(Match match, BusinessBotRecord rules)
    {
        int interval = SimMath.Max(1, (int)SimMath.Round((_decisionInterval > 0f ? _decisionInterval : rules.DecisionSeconds) * TickRate.TicksPerSecond));
        IReadOnlyList<SideId> sides = MatchFormats.Sides(match.Settings.Format);
        long turn = match.Tick / interval;
        for (int i = 0; i < sides.Count; i++)
        {
            turn += sides[i] == Side ? i : 0;
        }

        return match.Tick % interval == turn % sides.Count % interval;
    }

    private void DoBusiness(Match match, BusinessBotRecord rules, IOrderSink sink)
    {
        if (rules.CharacterOrDefault(Character) is BotCharacterRecord character)
        {
            _business ??= new BusinessMind(rules, character, _paths);
            _business.Decide(match, Side, sink);
        }
    }

    /// <summary>
    /// Answers damage to the Bot's HQ <paramref name="hq"/> now: what the Bot does for a shot at it,
    /// for damage dealt outside a shot, which raises no tick event.
    /// </summary>
    public void HearHqDamaged(Match match, IOrderSink sink, EntityId hq)
    {
        ArgumentNullException.ThrowIfNull(match);
        ArgumentNullException.ThrowIfNull(sink);
        BotWorld w = World(match, sink);
        if (Enabled && !match.Outcome.IsOver && w.Building(hq) is BuildingState building && building.Side == Side && w.IsHq(building))
        {
            _combat.OnHqDamaged(w, building, MatchElapsedSeconds);
        }
    }

    private BotWorld World(Match match, IOrderSink sink)
    {
        if (_roster?.IsFor(match, Side) != true)
        {
            _roster = new BotRoster(match.Definitions, match.FactionOf(Side), HeroPick(match.Settings.MapSeed, Side));
        }

        if (match.Mode.FieldBot is FieldBotRecord field)
        {
            _field ??= new FieldMind(field, field.LevelOrDefault(Character), MatchRandom.ForBot(match.Settings.MapSeed, Side));
            return new BotWorld(match, Side, sink, _paths, _roster) { Abroad = _field.Abroad, Foremost = _field.Foremost, Guards = _field.Guards };
        }

        return new BotWorld(match, Side, sink, _paths, _roster);
    }

    private void Decide(BotWorld w, float deltaTime)
    {
        if (deltaTime > 0f)
        {
            MatchElapsedSeconds += deltaTime;
            _combat.AdvanceTimers(deltaTime);
        }

        if (w.Hq is not { IsAlive: true })
        {
            return;
        }

        _combat.PruneDead(w);
        w.LeaveClosingGround();
        KeepAutoRearmOn(w);
        _oaths.Tick(w, _combat);
        _hoard.Tick(w, _combat);
        BotEconomyDirector.TickBell(w);
        BotEconomyDirector.TickMainSwitch(w);
        BotEconomyDirector.TickFires(w);
        _economy.DeconstructDepletedStations(w);
        _economy.TickEconomyAndConstruction(w, _combat.HasFullReserve(w));
        _field?.Tick(w, _combat);
        _jams.Tick(w);
        _economy.TickClosedWays(w, _cutter);
        _economy.TickWrecks(w);
        _economy.TickBuried(w);
        BotEconomyDirector.TickDoomed(w);
        BotEconomyDirector.TickPatience(w);
        _economy.TickWorkers(w);
        _economy.TickFood(w);
        _economy.TickRoads(w);
        BotEconomyDirector.TickMood(w);
        _economy.TickCare(w);
        BotEconomyDirector.TickOffers(w);
        BotEconomyDirector.TickAssembly(w);
        _economy.TickCrews(w);
        _economy.TickUnitProduction(w, _combat.HasFullReserve(w));
        _economy.TickRetraining(w, _combat.HasFullReserve(w));
        _economy.TickEliteTraining(w, _combat);
        _economy.TickExtraCrews(w, _combat.HasFullReserve(w));
        _economy.TickCranks(w);
        _economy.TickPaidArrivals(w);
        _combat.TickCombatAndDefense(w, deltaTime, MatchElapsedSeconds);
        _hero.Tick(w, _combat, deltaTime);
        _thieves.Tick(w, deltaTime);
    }

    /// <summary>A number from the Map seed and the Side alone, so a Bot plays the same Hero whenever a Map is played again.</summary>
    private static uint HeroPick(int mapSeed, SideId side)
    {
        uint mixed = unchecked(((uint)mapSeed * 2654435761u) + (((uint)side + 1u) * 2246822519u));
        return mixed >> 16;
    }

    /// <summary>Damage to one of its HQs since the last tick recalls the Bot's Units to it: the last HQ hit, once.</summary>
    private void AnswerHqDamage(BotWorld w)
    {
        BuildingState? damagedHq = null;
        foreach (TickEvent tickEvent in w.Match.TickEvents)
        {
            if (tickEvent is EntityDamaged { Amount: > 0 } damaged
                && damaged.Side == Side
                && w.Building(damaged.Target) is BuildingState building
                && w.IsHq(building))
            {
                damagedHq = building;
            }
        }

        if (damagedHq != null)
        {
            _combat.OnHqDamaged(w, damagedHq, MatchElapsedSeconds);
        }
    }

    /// <summary>Turns Auto-rearm on, in one Order, for every live Unit of the Side with a Magazine that has it off.</summary>
    private void KeepAutoRearmOn(BotWorld w)
    {
        _autoRearmOffUnits.Clear();
        foreach (UnitState unit in w.Units)
        {
            if (unit.IsAlive && unit.Weapon is { HasMagazine: true, AutoRearm: false })
            {
                _autoRearmOffUnits.Add(unit.Id);
            }
        }

        if (_autoRearmOffUnits.Count > 0)
        {
            w.SetAutoRearm(_autoRearmOffUnits);
        }
    }

    /// <summary>A sink for queries that give no orders.</summary>
    private sealed class RefusingSink : IOrderSink
    {
        public OrderOutcome Submit(SideId issuer, MatchOrder order) => OrderOutcome.Refuse(OrderTag.None, order.Kind, OrderRejection.None, 0);
    }
}

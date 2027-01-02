using System;
using System.Collections.Generic;
using System.Numerics;
using NexusClash.Simulation.Combat;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Heroes;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Navigation;
using NexusClash.Simulation.Power;
using NexusClash.Simulation.Production;

namespace NexusClash.Simulation.Buildings;

/// <summary>
/// A building or Construction site in a <see cref="Match"/>: its Side, definition, place, HP and
/// recovery, its construction (progress kept when builders leave, ADR 0003; builders by Unit id),
/// a running Deconstruct, its factory production, its arrivals and a Turret's weapon.
/// </summary>
public sealed class BuildingState
{
    private const float HealRoundingEpsilon = 0.0001f;

    private readonly SortedSet<EntityId> _builders = new();
    private EntityId _id;
    private SideId _side;
    private DefinitionId _definition;
    private Vector3 _position;
    private BuildPlacement _placement;
    private Vector2 _footprint;
    private int _maxHp;
    private int _hp;
    private float _secondsSinceLastDamage;
    private float _healRemainder;
    private int _paidToMend;
    private bool _isRemoved;
    private bool _isUnderConstruction;
    private float _constructionDuration;
    private float _constructionElapsed;
    private bool _isDeconstructing;
    private float _deconstructDuration;
    private float _deconstructElapsed;
    private float _underAttackRemaining;
    private bool _isClosedToUnits;
    private float _repairRemainder;
    private bool _isDemolished;
    private bool _isCranked;
    private float _wear;

    /// <summary>What a view last said about why it stands still, and at which tick (<see cref="Match.ShownReasonOf"/>). Only views read it, so it is in no Keyframe.</summary>
    internal (long At, Reasons.Standstill? Reason)? ShownReason { get; set; }

    internal BuildingState()
    {
    }

    internal BuildingState(EntityId id, SideId side, BuildingRecord record, BuildPlacement placement, Vector3 position, bool underConstruction)
    {
        _id = id;
        _side = side;
        _definition = record.Id;
        IsSolid = record.KnowHow?.Roof == null;
        _placement = placement;
        _position = position;
        _footprint = BuildGrid.FootprintOf(record, placement.Rotation);
        Post.PassWidth = record.Gate?.PassWidth ?? 0f;
        _maxHp = SimMath.Max(1, record.MaxHp);
        _hp = _maxHp;
        _constructionDuration = underConstruction ? SimMath.Max(0f, record.ConstructionSeconds) : 0f;
        _isUnderConstruction = _constructionDuration > 0f;
        ProductionBuilding = record.IsProductionBuilding ? new ProductionBuildingState() : null;
        AutomaticFactory = record.IsAutomaticFactory ? new AutomaticFactoryState() : null;
        Arrivals = record.Arrivals != null ? new ArrivalState() : null;
        Turret = record.WeaponDamage > 0 ? new TurretState(record.Magazine) : null;
    }

    /// <summary>True for a Construction site on pieces of a fill, until its Workers have cleared them: it is in no navmesh yet and doesn't grow. The match walks it, only where it has a fill.</summary>
    public bool WaitsForGround { get; internal set; }

    /// <summary>
    /// The pieces of a fill that its Workers fell to get here, the first one first, besides those on its own ground. Empty where somebody can walk here, and once it no longer
    /// <see cref="WaitsForGround"/>. The match walks it, only where it has a fill.
    /// </summary>
    public ValueList<EntityId> Way { get; internal set; } = [];

    /// <summary>A Turret's weapon; null for a building without one.</summary>
    public TurretState? Turret { get; private set; }

    public EntityId Id => _id;
    public SideId Side => _side;
    public DefinitionId Definition => _definition;

    /// <summary>The centre of the footprint on the ground.</summary>
    public Vector3 Position => _position;

    /// <summary>Where it stands on the Build grid: its footprint's lowest cell and its quarter turn.</summary>
    public BuildPlacement Placement => _placement;

    /// <summary>The turn about the vertical axis, in radians: its <see cref="BuildRotation"/>.</summary>
    public float Yaw => _placement.Rotation.Yaw();

    /// <summary>The ground the footprint covers once turned, X by Z in metres (whole Build grid cells).</summary>
    public Vector2 Footprint => _footprint;

    public int MaxHp => _maxHp;
    public int Hp => _hp;
    public float SecondsSinceLastDamage => _secondsSinceLastDamage;
    public float HealRemainder => _healRemainder;

    /// <summary>True until the building is destroyed or taken out of the match by a Deconstruct.</summary>
    public bool IsAlive => _hp > 0 && !_isRemoved;

    /// <summary>True once its HP reached zero.</summary>
    public bool IsDestroyed => _hp <= 0;

    /// <summary>True once a Deconstruct took it out of the match (it did not die).</summary>
    public bool IsRemoved => _isRemoved;

    /// <summary>True once its owner Demolished it: it leaves the match destroyed, but as no wreck.</summary>
    internal bool IsDemolished { get => _isDemolished; set => _isDemolished = value; }

    /// <summary>True while its player has its Crank on.</summary>
    public bool IsCranked => _isCranked;

    /// <summary>True while it works faster, doesn't heal and explodes at 0 HP: Cranked by its player, or for a while by a Hero.</summary>
    public bool RunsCranked => _isCranked || Conditions.IsKicked;

    public bool IsDamaged => IsAlive && _hp < _maxHp;
    public bool IsUnderConstruction => _isUnderConstruction;

    /// <summary>True for a finished building that isn't being taken down or broken, and whose ground is open. It does its work unless it is closed (<see cref="IsShut"/>).</summary>
    public bool IsStanding => IsAlive && !_isUnderConstruction && !_isDeconstructing && !Conditions.IsBroken && !IsOnClosedGround;

    /// <summary>True while its ground is closed (<see cref="Definitions.TimedGroundRecord"/>) and nothing holds it above that, or while it is buried (<see cref="Definitions.MovingFillRecord"/>). It follows from the clock of the match, so it isn't walked.</summary>
    public bool IsOnClosedGround { get; internal set; }

    /// <summary>True while it does what it is for: stores, heals, shelters, makes and fires.</summary>
    public bool IsOperational => IsStanding && !IsShut;

    /// <summary>True for an HQ that is closed until it has its next Tier. The match keeps it with the Tiers of its Side, so it isn't walked here.</summary>
    public bool IsShut { get; internal set; }

    public float ConstructionDuration => _constructionDuration;
    public float ConstructionElapsed => _constructionElapsed;
    public float ConstructionProgress => _constructionDuration <= 0f ? 1f : SimMath.Clamp(_constructionElapsed / _constructionDuration, 0f, 1f);

    /// <summary>The Units assigned to build this Construction site, by id.</summary>
    public IReadOnlyCollection<EntityId> Builders => _builders;

    public bool IsDeconstructing => _isDeconstructing;
    public float DeconstructDuration => _deconstructDuration;
    public float DeconstructElapsed => _deconstructElapsed;
    public float DeconstructProgress => _deconstructDuration <= 0f ? 0f : SimMath.Clamp(_deconstructElapsed / _deconstructDuration, 0f, 1f);

    /// <summary>Seconds left until enemy damage no longer blocks a Deconstruct or Demolish; 0 when not under attack.</summary>
    public float UnderAttackRemaining => _underAttackRemaining;

    /// <summary>True after it was evacuated, until its HP is high enough again: no Unit can go in.</summary>
    public bool IsClosedToUnits { get => _isClosedToUnits; internal set => _isClosedToUnits = value; }

    /// <summary>What it keeps for the rules of a mode with an economy.</summary>
    public WorksState Works { get; } = new();

    /// <summary>What it keeps for its watch.</summary>
    public PostState Post { get; } = new();

    /// <summary>For how many more ticks of breathing the last Good it made air of lasts. The match walks it only in a world without air, for a building that makes some.</summary>
    public int AirTicks { get; internal set; }

    /// <summary>How cold it is, and its fire; always the same in a world without cold.</summary>
    public WarmthState Warmth { get; } = new();

    /// <summary>What it keeps for the rules of a mode with power.</summary>
    public PowerState Power { get; } = new();

    /// <summary>What it keeps for the ways of working that research opens.</summary>
    public KnowHowState KnowHow { get; } = new();

    /// <summary>What it keeps for how people learn there.</summary>
    public LearningState Learning { get; } = new();

    /// <summary>What Heroes' abilities do to it for now.</summary>
    public BuildingConditions Conditions { get; } = new();

    /// <summary>The Production queue of a Production building; null for any other building.</summary>
    public ProductionBuildingState? ProductionBuilding { get; private set; }

    /// <summary>The cycle of an automatic factory; null for any other building.</summary>
    public AutomaticFactoryState? AutomaticFactory { get; private set; }

    /// <summary>The countdown to the next Unit it brings; null for a building that brings none.</summary>
    public ArrivalState? Arrivals { get; private set; }

    /// <summary>False for a roof on posts (<see cref="RoofRecord"/>): it is in nobody's way, and other buildings stand under it. It follows from the definition, so it is in no Keyframe.</summary>
    public bool IsSolid { get; internal set; }

    /// <summary>The hole the footprint cuts in the navmesh: its cells, so no yaw (a quarter turn is already in <see cref="Footprint"/>).</summary>
    public NavFootprint NavFootprint => new(_position, _footprint, PassWidth: Post.PassWidth, Keeper: Post.Keeper);

    /// <summary>How fast construction goes with <paramref name="activeBuilders"/> at work: 0 with none, then towards the rules' maximum.</summary>
    public static float ConstructionSpeedMultiplier(int activeBuilders, MatchRulesRecord rules)
    {
        if (activeBuilders <= 0)
        {
            return 0f;
        }

        float max = rules.ConstructionMaxSpeedMultiplier;
        return max - (max - 1f) * (float)SimMath.Pow(rules.ConstructionAdditionalBuilderDecay, activeBuilders - 1);
    }

    /// <summary>Puts it on another place, as it is.</summary>
    internal void MoveTo(BuildPlacement placement, Vector3 position, Vector2 footprint)
    {
        _placement = placement;
        _position = position;
        _footprint = footprint;
    }

    internal bool AddBuilder(EntityId unit) => _isUnderConstruction && IsAlive && _builders.Add(unit);

    internal bool RemoveBuilder(EntityId unit) => _builders.Remove(unit);

    /// <summary>Takes <paramref name="amount"/> HP; opens the under-attack window. True when this hit destroyed it.</summary>
    internal bool TakeDamage(int amount, float underAttackSeconds)
    {
        if (amount <= 0 || !IsAlive)
        {
            return false;
        }

        _underAttackRemaining = SimMath.Max(_underAttackRemaining, underAttackSeconds);
        _hp = SimMath.Max(0, _hp - amount);
        _secondsSinceLastDamage = 0f;
        _healRemainder = 0f;
        if (_hp > 0)
        {
            return false;
        }

        _builders.Clear();
        _isDeconstructing = false;
        return true;
    }

    /// <summary>Advances construction by one tick with <paramref name="activeBuilders"/> at work; true when it finished.</summary>
    internal bool AdvanceConstruction(float tickSeconds, int activeBuilders, MatchRulesRecord rules)
    {
        if (!_isUnderConstruction || _isDeconstructing || !IsAlive || tickSeconds <= 0f || activeBuilders <= 0)
        {
            return false;
        }

        _constructionElapsed += tickSeconds * ConstructionSpeedMultiplier(activeBuilders, rules);
        return _constructionElapsed >= _constructionDuration && FinishConstruction();
    }

    internal bool FinishConstruction()
    {
        if (!_isUnderConstruction || !IsAlive)
        {
            return false;
        }

        _isUnderConstruction = false;
        _constructionElapsed = _constructionDuration;
        _builders.Clear();
        return true;
    }

    /// <summary>Recovers HP after the recovery delay, as a share of max HP per second; a Construction site doesn't.</summary>
    internal void AdvanceRecovery(float tickSeconds, MatchRulesRecord rules)
    {
        if (!IsAlive || tickSeconds <= 0f)
        {
            return;
        }

        float eligible = AdvanceRecoveryTimer(tickSeconds, rules.RecoveryDelaySeconds);
        float regen = rules.BuildingRegenFractionPerSecond;
        if (_isUnderConstruction || !IsDamaged || eligible <= 0f || regen <= 0f)
        {
            if (_isUnderConstruction || !IsDamaged)
            {
                _healRemainder = 0f;
            }

            return;
        }

        _healRemainder += _maxHp * regen * eligible;
        int whole = (int)SimMath.Floor(_healRemainder + HealRoundingEpsilon);
        if (whole <= 0)
        {
            return;
        }

        _healRemainder = SimMath.Max(0f, _healRemainder - whole);
        _hp = SimMath.Min(_maxHp, _hp + whole);
        if (_hp >= _maxHp)
        {
            _healRemainder = 0f;
        }
    }

    /// <summary>
    /// Mends as <see cref="AdvanceRecovery"/> does, but for <paramref name="share"/> of its HP a second and only as far as it is paid for:
    /// <paramref name="pay"/> takes a Good and returns the HP that is worth, 0 when there is none.
    /// </summary>
    internal void AdvanceMending(float tickSeconds, float delaySeconds, float share, Func<int> pay)
    {
        if (!IsAlive)
        {
            return;
        }

        float eligible = AdvanceRecoveryTimer(tickSeconds, delaySeconds);
        if (_isUnderConstruction || !IsDamaged)
        {
            _healRemainder = 0f;
            return;
        }

        _healRemainder += _maxHp * share * eligible;
        for (; _healRemainder + HealRoundingEpsilon >= 1f && IsDamaged; _healRemainder = SimMath.Max(0f, _healRemainder - 1f))
        {
            _paidToMend = _paidToMend > 0 ? _paidToMend : pay();
            if (_paidToMend <= 0)
            {
                _healRemainder = 0f;
                return;
            }

            _paidToMend--;
            _hp++;
        }
    }

    /// <summary>Its shelf, which only a finished Commons uses: ask the match for it. The match walks it only there, in a mode with people.</summary>
    internal People.CommonsState Commons { get; set; } = new();

    /// <summary>True while it asks its haulers for something to mend with. The match walks it only in a mode with supply, as what it has paid for.</summary>
    internal bool AsksToMend { get; set; }

    internal void WalkMending(IStateWalker walker)
    {
        bool asks = AsksToMend;
        walker.Walk(ref asks);
        AsksToMend = asks;
        walker.Walk(ref _paidToMend);
    }

    /// <summary>A builder puts <paramref name="hp"/> back, whole points at a time.</summary>
    internal void Repair(float hp)
    {
        _repairRemainder += hp;
        int whole = (int)SimMath.Floor(_repairRemainder + HealRoundingEpsilon);
        if (whole > 0)
        {
            _repairRemainder = SimMath.Max(0f, _repairRemainder - whole);
            _hp = SimMath.Min(_maxHp, _hp + whole);
        }
    }

    /// <summary>Counts down the under-attack window and, unless it was open, advances a running Deconstruct; true when the Deconstruct finished.</summary>
    internal bool AdvanceDeconstruct(float tickSeconds, bool matchEnded)
    {
        if (!IsAlive)
        {
            return false;
        }

        bool wasUnderAttack = _underAttackRemaining > 0f;
        if (wasUnderAttack)
        {
            _underAttackRemaining = SimMath.Max(0f, _underAttackRemaining - tickSeconds);
        }

        if (!_isDeconstructing || wasUnderAttack || matchEnded)
        {
            return false;
        }

        _deconstructElapsed += tickSeconds;
        return _deconstructElapsed >= _deconstructDuration;
    }

    internal void StartDeconstruct(float duration)
    {
        _isDeconstructing = true;
        _deconstructElapsed = 0f;
        _deconstructDuration = duration;
    }

    internal bool CancelDeconstruct()
    {
        if (!_isDeconstructing)
        {
            return false;
        }

        _isDeconstructing = false;
        _deconstructElapsed = 0f;
        _deconstructDuration = 0f;
        return true;
    }

    internal void SetCranked(bool cranked)
    {
        _isCranked = cranked;
        _wear = 0f;
    }

    /// <summary>Ends whatever Cranks it: its owner takes it down, or is Defeated.</summary>
    internal void StopCrank()
    {
        SetCranked(false);
        Conditions.Kick(0f);
    }

    /// <summary>Wears it by <paramref name="share"/> of its full HP; returns the whole points that come off now.</summary>
    internal int WearDown(float share)
    {
        _wear += _maxHp * share;
        int whole = (int)SimMath.Floor(_wear + HealRoundingEpsilon);
        _wear = SimMath.Max(0f, _wear - whole);
        return whole;
    }

    /// <summary>A Construction site loses <paramref name="share"/> of its whole construction, as far as it got.</summary>
    internal void LoseProgress(float share) => _constructionElapsed = SimMath.Max(0f, _constructionElapsed - (_constructionDuration * share));

    /// <summary>It belongs to <paramref name="side"/> now. The match does the rest (<see cref="Match"/>.ChangeOwner).</summary>
    internal void PassTo(SideId side)
    {
        _side = side;
        _builders.Clear();
        Power.Use = null; // Its new Side's Faction may use another amount, or none.
        ShownReason = null; // It named the people of the Side that had it.
    }

    internal void MarkRemoved()
    {
        _isDeconstructing = false;
        _isRemoved = true;
        _builders.Clear();
    }

    private float AdvanceRecoveryTimer(float tickSeconds, float delaySeconds)
    {
        float previous = _secondsSinceLastDamage;
        _secondsSinceLastDamage += tickSeconds;
        float required = SimMath.Max(0f, delaySeconds);
        if (_secondsSinceLastDamage < required)
        {
            _healRemainder = 0f;
            return 0f;
        }

        return previous >= required ? tickSeconds : SimMath.Max(0f, _secondsSinceLastDamage - required);
    }

    /// <summary>Visits every field, for the keyframe and the state hash alike.</summary>
    internal void Walk(IStateWalker walker)
    {
        int id = _id.Value;
        walker.Walk(ref id);
        _id = new EntityId(id);
        int side = (int)_side;
        walker.Walk(ref side);
        _side = (SideId)side;
        walker.Walk(ref _definition);
        walker.Walk(ref _position);
        int gridX = _placement.GridX;
        int gridZ = _placement.GridZ;
        int rotation = (int)_placement.Rotation;
        walker.Walk(ref gridX);
        walker.Walk(ref gridZ);
        walker.Walk(ref rotation);
        _placement = new BuildPlacement(gridX, gridZ, (BuildRotation)rotation);
        Vector3 footprint = new(_footprint.X, 0f, _footprint.Y);
        walker.Walk(ref footprint);
        _footprint = new Vector2(footprint.X, footprint.Z);
        walker.Walk(ref _maxHp);
        walker.Walk(ref _hp);
        walker.Walk(ref _secondsSinceLastDamage);
        walker.Walk(ref _healRemainder);
        walker.Walk(ref _isRemoved);
        walker.Walk(ref _isUnderConstruction);
        walker.Walk(ref _constructionDuration);
        walker.Walk(ref _constructionElapsed);
        walker.Walk(ref _isDeconstructing);
        walker.Walk(ref _deconstructDuration);
        walker.Walk(ref _deconstructElapsed);
        walker.Walk(ref _underAttackRemaining);
        walker.Walk(ref _isClosedToUnits);
        walker.Walk(ref _repairRemainder);
        walker.Walk(ref _isDemolished);
        walker.Walk(ref _isCranked);
        walker.Walk(ref _wear);
        Conditions.Walk(walker);
        bool hasTurret = Turret != null;
        walker.Walk(ref hasTurret);
        if (walker.IsReading)
        {
            Turret = hasTurret ? new TurretState() : null;
        }

        Turret?.Walk(walker);

        WalkFactories(walker);
        int builderCount = _builders.Count;
        walker.Walk(ref builderCount);
        if (walker.IsReading)
        {
            _builders.Clear();
            for (int i = 0; i < builderCount; i++)
            {
                int builder = 0;
                walker.Walk(ref builder);
                _builders.Add(new EntityId(builder));
            }

            return;
        }

        foreach (EntityId builder in _builders)
        {
            int value = builder.Value;
            walker.Walk(ref value);
        }
    }

    private void WalkFactories(IStateWalker walker)
    {
        bool hasProductionBuilding = ProductionBuilding != null;
        walker.Walk(ref hasProductionBuilding);
        if (walker.IsReading)
        {
            ProductionBuilding = hasProductionBuilding ? new ProductionBuildingState() : null;
        }

        ProductionBuilding?.Walk(walker);
        bool hasAutomaticFactory = AutomaticFactory != null;
        walker.Walk(ref hasAutomaticFactory);
        if (walker.IsReading)
        {
            AutomaticFactory = hasAutomaticFactory ? new AutomaticFactoryState() : null;
        }

        AutomaticFactory?.Walk(walker);
        bool hasArrivals = Arrivals != null;
        walker.Walk(ref hasArrivals);
        if (walker.IsReading)
        {
            Arrivals = hasArrivals ? new ArrivalState() : null;
        }

        Arrivals?.Walk(walker);
    }
}

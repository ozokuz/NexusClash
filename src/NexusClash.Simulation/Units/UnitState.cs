using System.Numerics;
using NexusClash.Simulation.Combat;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Heroes;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Movement;
using NexusClash.Simulation.People;
using NexusClash.Simulation.Weather;

namespace NexusClash.Simulation.Units;

/// <summary>
/// A Unit in a <see cref="Match"/>: its Side, definition, place and facing, HP and recovery at an
/// HQ, its movement, its Order queue, and one part for each ability its definition gives it:
/// <see cref="Gathering"/>, <see cref="Builder"/> and <see cref="Weapon"/>. A Unit has a single
/// current Order, so at most one part is busy at a time (ADR 0011).
/// </summary>
public sealed class UnitState
{
    private const float HealRoundingEpsilon = 0.0001f;

    private EntityId _id;
    private SideId _side;
    private DefinitionId _definition;
    private Vector3 _position;
    private float _yaw;
    private float _speed;
    private float _radius;
    private float _height;
    private int _maxHp;
    private int _hp;
    private float _secondsSinceLastDamage;
    private float _healRemainder;
    private float _repathCooldown;
    private int _inside;
    private int _crewing;
    private bool _hasAura;
    private int _served;
    private int _post;
    private RefugeState? _refuge;
    private HurtState? _hurt;
    private NeedTrip? _needTrip;
    private readonly PlaceCount _places;

    internal UnitState(PlaceCount places)
    {
        _places = places;
        places.Change();
        Mover = new UnitMover(this);
    }

    internal UnitState(PlaceCount places, EntityId id, SideId side, UnitRecord record, Vector3 position, float yaw)
        : this(places)
    {
        _id = id;
        _side = side;
        _position = position;
        _yaw = yaw;
        TakeDefinition(record);
        _hp = _maxHp;
    }

    /// <summary>
    /// Makes it a <paramref name="record"/> with the parts and values that gives, keeping its id and its
    /// share of HP, rounded down so a change never heals. Orders belong to the old parts: clear them first.
    /// </summary>
    internal void Become(UnitRecord record)
    {
        int hp = _hp;
        int maxHp = _maxHp;
        TakeDefinition(record);
        _hp = SimMath.Max(1, (int)((long)hp * _maxHp / maxHp));
        _healRemainder = 0f;
    }

    /// <summary>
    /// Makes a Hero a <paramref name="record"/> with <paramref name="hp"/>, or all of its HP without: another body for the same Hero,
    /// which keeps its Hero part, its Orders, its Pack and its conditions.
    /// </summary>
    internal void ChangeBody(UnitRecord record, int? hp = null)
    {
        HeroState? hero = Hero;
        WeaponState? weapon = Weapon;
        PackState? pack = Pack;
        TakeDefinition(record);
        Hero = hero;
        Pack = pack ?? Pack;
        if (weapon != null && record.Weapon is WeaponRecord values)
        {
            weapon.Take(values, record.InteractionReach);
            Weapon = weapon;
        }

        _hp = SimMath.Clamp(hp ?? _maxHp, 1, _maxHp);
        _healRemainder = 0f;
    }

    /// <summary>Changes its maximum HP and keeps its share of HP, to the nearest whole one, so going up and back changes nothing.</summary>
    internal void ResizeHp(int maxHp)
    {
        if (maxHp == _maxHp || !IsAlive)
        {
            return;
        }

        _hp = SimMath.Clamp((int)SimMath.Floor((_hp * (maxHp / (double)_maxHp)) + 0.5), 1, maxHp);
        _maxHp = maxHp;
    }

    private void TakeDefinition(UnitRecord record)
    {
        _definition = record.Id;
        _speed = SimMath.Max(0.1f, record.Speed);
        _radius = record.Radius;
        _height = record.Height;
        _maxHp = SimMath.Max(1, record.MaxHp);
        Gathering = record.Gathering != null ? new GatheringState() : null;
        Builder = record.CanBuild ? new BuilderState() : null;
        Stealing = record.Stealing != null ? new StealingState() : null;
        if (record.Battery is not BatteryRecord battery || _side == SideId.Neutral)
        {
            Battery = null;
        }
        else if (Battery == null || !Battery.IsOf(battery))
        {
            Battery = new BatteryState(battery);
        }

        _hasAura = record.Aura != null;
        Escort = _hasAura && record.Weapon == null ? new EscortState() : null;
        Weapon = record.Weapon is WeaponRecord weapon ? new WeaponState(weapon, record.InteractionReach) : null;
        Hero = record.Hero != null ? new HeroState() : null;
        Pack = record.Pack is PackRecord pack && _side != SideId.Neutral ? Pack ?? new PackState(pack) : null;
        if (Pack != null && Weapon != null)
        {
            // Hundreds of fighters that each wait to be told to eat would be no fun.
            Weapon.AutoRearm = true;
        }
    }

    public EntityId Id => _id;
    public SideId Side => _side;
    public DefinitionId Definition => _definition;

    /// <summary>What its abilities stand under: its definition, or for a Hero on foot the body it lost.</summary>
    public DefinitionId HeroDefinition => Hero?.LostBody ?? _definition;

    /// <summary>Where it stands, on the ground.</summary>
    public Vector3 Position { get => _position; set => _position = value; }

    /// <summary>The way it faces: the turn about the vertical axis, in radians (0 faces +z).</summary>
    public float Yaw { get => _yaw; set => _yaw = value; }

    /// <summary>Metres per second, with its conditions.</summary>
    public float Speed => _speed * Conditions.MoveFactor;

    /// <summary>Its radius for avoidance, picking and reach, in metres.</summary>
    public float Radius => _radius;

    /// <summary>Its height, which sets how far destinations are sampled onto the navmesh.</summary>
    public float Height => _height;

    /// <summary>The radius other entities measure their reach against: at least 0.25 m.</summary>
    public float CollisionRadius => SimMath.Max(0.25f, _radius);

    public int MaxHp => _maxHp;
    public int Hp => _hp;
    public float SecondsSinceLastDamage => _secondsSinceLastDamage;
    public float HealRemainder => _healRemainder;
    public bool IsAlive => _hp > 0;
    public bool IsDamaged => IsAlive && _hp < _maxHp;

    public UnitMover Mover { get; }

    public UnitOrderQueue Queue { get; } = new();

    /// <summary>Its gathering Order and cargo; null when it can't gather.</summary>
    public GatheringState? Gathering { get; private set; }

    /// <summary>Its Build Order; null when it can't build.</summary>
    public BuilderState? Builder { get; private set; }

    /// <summary>Its Order to steal; null when it can't.</summary>
    public StealingState? Stealing { get; private set; }

    /// <summary>Its battery; null for a Unit without one, and in a Match mode that has none. It keeps it through a change of job. The match walks it only in a mode that has them.</summary>
    public BatteryState? Battery { get; internal set; }

    /// <summary>Its tank in a world without air; null for one that needs none, and in every other world. The match gives it one, and walks it, only there.</summary>
    public AirState? Air { get; internal set; }

    /// <summary>The building it has a post at and comes back to (<see cref="Definitions.PostFighters"/>); none for most.</summary>
    public EntityId Post { get => new(_post); internal set => _post = value.Value; }

    /// <summary>
    /// The Cart it pulled or the HQ or Depot it hauled for when it left that to charge or for air, or went flat; none for one that did neither. Its Orders wait in its
    /// <see cref="Queue"/> meanwhile, where its player sees them and can add to them. The match walks it only with a battery or a tank.
    /// </summary>
    internal EntityId Served { get => new(_served); set => _served = value.Value; }

    /// <summary>True for one whose battery is empty or that has seized: it stands where it stopped and does nothing.</summary>
    public bool IsFlat => HasSeized || Battery is { IsFlat: true };

    /// <summary>What it stole and carries; null when nothing. It keeps it through a change of job.</summary>
    public StolenGoods? Stolen { get; internal set; }

    /// <summary>Its weapon, Magazine and combat Orders; null when it can't attack.</summary>
    public WeaponState? Weapon { get; private set; }

    /// <summary>What it has to eat; null for one that doesn't fight, and in a Match mode without supply. The match walks it only in a mode with supply.</summary>
    public PackState? Pack { get; private set; }

    /// <summary>Its Attack-move behind the Units it strengthens; null unless it does that without a weapon.</summary>
    public EscortState? Escort { get; private set; }

    /// <summary>Its goal; null for a Side's Unit, and never for a neutral one.</summary>
    public NeutralState? Neutral { get; internal set; }

    /// <summary>Its abilities' state as a Hero; null for any other Unit.</summary>
    public HeroState? Hero { get; private set; }

    /// <summary>What abilities, Units and buildings do to it for now.</summary>
    public UnitConditions Conditions { get; } = new();

    /// <summary>What moves it against its own way now.</summary>
    public ForcedMove Forced { get; } = new();

    /// <summary>True while it is up in the air, over woods and rock fields. A charge at an enemy (<see cref="FlyAtUnit"/>) is a leap too, but keeps to the ground.</summary>
    public bool IsAloft => Forced.IsLeap && Hero is not { FlightTarget.IsNone: false };

    /// <summary>False while it is stunned, flat or in the middle of a leap: it can't walk, attack, work or cast.</summary>
    public bool CanAct => !Conditions.IsStunned && !Forced.IsLeap && !IsFlat;

    /// <summary>False while something pushes or drags it too: its gathering, building and the like wait.</summary>
    internal bool CanWork => CanAct && !Forced.IsActive;

    /// <summary>False for a Hero standing as a wall and for one in the middle of a leap.</summary>
    internal bool CanBeForced => IsAlive && !Forced.IsLeap && Hero is not { IsWall: true };

    /// <summary>False for a dead one, one in flight (<see cref="ForcedMoveKind.Flight"/>) and one among white stones (<see cref="RingKind"/>): no enemy can target it, and nothing that strikes where it is reaches it.</summary>
    internal bool CanBeHit => IsAlive && !Forced.IsFlight && Ring != RingKind.WhiteStones;

    /// <summary>The ring of a Map event it stands in. The match marks it every tick, and keeps who that is with the event.</summary>
    internal RingKind Ring { get; set; }

    /// <summary>What it goes back to; null unless a Hero gave it another job for a while.</summary>
    public MusterState? Muster { get; internal set; }

    /// <summary>Its Retrain Order; null without one.</summary>
    public RetrainState? Retraining { get; internal set; }

    /// <summary>The building it is on its way to crew; none without a Crew Order, and once it is inside.</summary>
    public EntityId Crewing { get => new(_crewing); internal set => _crewing = value.Value; }

    /// <summary>The building it is inside; none while it stands on the ground.</summary>
    public EntityId Inside
    {
        get => new(_inside);
        internal set
        {
            _inside = value.Value;
            _places.Change();
        }
    }

    /// <summary>What the bell called it away from, and where to; null for everyone else. The match walks it only in a mode with a Weather cycle.</summary>
    internal RefugeState? Refuge
    {
        get => _refuge;
        set
        {
            _refuge = value;
            _places.Change();
        }
    }

    /// <summary>What it left because the ground closes, and waits to take up again; null for everyone else. The match walks it only where ground does that.</summary>
    internal AshoreState? Ashore { get; set; }

    /// <summary>How it is hurt; null while it is well. The match walks it only in a mode where Units get hurt.</summary>
    public HurtState? Hurt
    {
        get => _hurt;
        internal set
        {
            _hurt = value;
            _places.Change();
        }
    }

    /// <summary>Gives it, hurt as it is, a bed in <paramref name="building"/>, or with none takes the one it had.</summary>
    internal void TakeBed(EntityId building)
    {
        _hurt!.Bed = building;
        _places.Change();
    }

    /// <summary>True for one that lies wounded or is carried (<see cref="HurtState.IsWounded"/>).</summary>
    internal bool IsWounded => _hurt is { IsWounded: true };

    /// <summary>A hit took its last HP, but it isn't dead yet.</summary>
    internal void LieWounded()
    {
        _hp = 1;
        _places.Change();
    }

    /// <summary>True for a patient: it is where its bed is.</summary>
    internal bool IsPatient => _hurt is { Bed.IsNone: false } hurt && hurt.Bed == Inside;

    /// <summary>For one inside a building, true when the building is there for it: it is neither a patient nor somebody the bell called in.</summary>
    internal bool IsOfCrew => _refuge == null && !IsPatient;

    /// <summary>How long it still has to rest after long shifts, in ticks: as long as it overworked. The match walks it only in a mode with long shifts.</summary>
    public int TicksToRest { get; internal set; }

    /// <summary>In how many ticks it wants its next meal; negative once that is late. The match walks and counts it only in a mode with people.</summary>
    public int TicksToMeal { get; internal set; }

    /// <summary>Its break for what it needs; null while it takes none.</summary>
    public NeedTrip? NeedTrip
    {
        get => _needTrip;
        internal set
        {
            _needTrip = value;
            _places.Change();
        }
    }

    /// <summary>For how many ticks it is still looked after, where its Faction wants that (<see cref="NeedKind.Care"/>); negative once that is over. The match walks it only in a mode with people.</summary>
    public int TicksOfCare { get; internal set; }

    /// <summary>True for one that stopped because its Side was at the lowest step for too long. The match walks it only in a mode with people.</summary>
    public bool HasSeized { get; internal set; }

    /// <summary>Its part in a Walkout, in which it takes no Orders; null for everyone else. The match walks it only in a mode with people.</summary>
    internal ProtestState? Protest { get; set; }

    /// <summary>True when it fights by itself.</summary>
    public bool PicksTargets => Weapon is { PicksTargets: true };

    /// <summary>True when it strengthens the Units near it.</summary>
    public bool HasAura => _hasAura;

    /// <summary>True when it fights by itself or helps those who do: enemies fire at it by themselves, and an Attack-move fights it first. A flat one is no danger to anybody.</summary>
    public bool DrawsFire => (PicksTargets || _hasAura) && !IsFlat;

    /// <summary>True when fighting is its main job; false for a Hero.</summary>
    public bool IsCombatUnit => Hero == null && (PicksTargets || _hasAura);

    /// <summary>True when it has a Magazine to Rearm.</summary>
    public bool HasMagazine => Weapon is { HasMagazine: true };

    /// <summary>True while it gathers, delivers, builds, steals, Retrains, goes to crew a building, to shelter or to a bed in one, waits for ground to open, takes a break for what it needs or has walked out: its weapon then picks no targets.</summary>
    public bool IsWorking => Gathering is { Phase: not GatheringPhase.Idle } || Builder is { Phase: not BuilderPhase.Idle }
        || Stealing is { IsUnderWay: true } || Retraining != null || !Crewing.IsNone || Refuge != null || Ashore != null || NeedTrip != null || Protest != null || Hurt is { Bed.IsNone: false };

    /// <summary>Seconds until its current Order may look for a path again, whichever part runs it.</summary>
    internal float RepathCooldown { get => _repathCooldown; set => _repathCooldown = value; }

    /// <summary>The nearest point of its circle to <paramref name="from"/>, at its own height.</summary>
    public Vector3 ClosestEdgePoint(Vector3 from) => EdgeTowards(_position, CollisionRadius, from);

    /// <summary>The nearest point to <paramref name="from"/> of a circle of <paramref name="radius"/> round <paramref name="center"/>, at the height of that.</summary>
    internal static Vector3 EdgeTowards(Vector3 center, float radius, Vector3 from)
    {
        float dx = from.X - center.X;
        float dz = from.Z - center.Z;
        float distanceSquared = dx * dx + dz * dz;
        if (distanceSquared <= radius * radius || distanceSquared < 0.00001f)
        {
            return new Vector3(from.X, center.Y, from.Z);
        }

        float distance = SimMath.Sqrt(distanceSquared);
        return new Vector3(center.X + dx / distance * radius, center.Y, center.Z + dz / distance * radius);
    }

    /// <summary>Takes <paramref name="amount"/> HP. True when this hit killed it.</summary>
    internal bool TakeDamage(int amount)
    {
        if (amount <= 0 || !IsAlive)
        {
            return false;
        }

        _hp = SimMath.Max(0, _hp - amount);
        _secondsSinceLastDamage = 0f;
        _healRemainder = 0f;
        if (_hp > 0)
        {
            return false;
        }

        _places.Change();
        return true;
    }

    /// <summary>A hit its armour took whole: it still counts as one, so the Unit doesn't recover.</summary>
    internal void NoteHit()
    {
        _secondsSinceLastDamage = 0f;
        _healRemainder = 0f;
    }

    internal int Heal(int amount)
    {
        if (amount <= 0 || !IsAlive || _hp >= _maxHp)
        {
            return 0;
        }

        int before = _hp;
        _hp = SimMath.Min(_maxHp, _hp + amount);
        if (_hp >= _maxHp)
        {
            _healRemainder = 0f;
        }

        return _hp - before;
    }

    /// <summary>Counts time since the last hit; returns the part of <paramref name="dt"/> past the recovery delay.</summary>
    internal float AdvanceRecoveryTimer(float dt, float delaySeconds)
    {
        if (!IsAlive || dt <= 0f)
        {
            return 0f;
        }

        float previous = _secondsSinceLastDamage;
        _secondsSinceLastDamage += dt;
        float required = SimMath.Max(0f, delaySeconds);
        if (_secondsSinceLastDamage < required)
        {
            _healRemainder = 0f;
            return 0f;
        }

        return previous >= required ? dt : SimMath.Max(0f, _secondsSinceLastDamage - required);
    }

    internal int ApplyFractionalHealing(float hpDelta)
    {
        if (!IsAlive || !IsDamaged || hpDelta <= 0f)
        {
            _healRemainder = 0f;
            return 0;
        }

        _healRemainder += hpDelta;
        int whole = (int)SimMath.Floor(_healRemainder + HealRoundingEpsilon);
        if (whole <= 0)
        {
            return 0;
        }

        _healRemainder = SimMath.Max(0f, _healRemainder - whole);
        return Heal(whole);
    }

    internal void ClearHealRemainder() => _healRemainder = 0f;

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
        walker.Walk(ref _yaw);
        walker.Walk(ref _speed);
        walker.Walk(ref _radius);
        walker.Walk(ref _height);
        walker.Walk(ref _maxHp);
        walker.Walk(ref _hp);
        walker.Walk(ref _secondsSinceLastDamage);
        walker.Walk(ref _healRemainder);
        walker.Walk(ref _repathCooldown);
        Mover.Walk(walker);
        Queue.Walk(walker);
        bool gathers = Gathering != null;
        bool builds = Builder != null;
        bool armed = Weapon != null;
        walker.Walk(ref gathers);
        walker.Walk(ref builds);
        walker.Walk(ref armed);
        walker.Walk(ref _hasAura);
        if (walker.IsReading)
        {
            Gathering = gathers ? new GatheringState() : null;
            Builder = builds ? new BuilderState() : null;
            Weapon = armed ? new WeaponState() : null;
            Escort = _hasAura && !armed ? new EscortState() : null;
        }

        Gathering?.Walk(walker);
        Builder?.Walk(walker);
        Weapon?.Walk(walker);
        Escort?.Walk(walker);
        walker.Walk(ref _inside);
        walker.Walk(ref _crewing);
        bool retrains = Retraining != null;
        walker.Walk(ref retrains);
        if (walker.IsReading)
        {
            Retraining = retrains ? new RetrainState() : null;
        }

        Retraining?.Walk(walker);
        bool isHero = Hero != null;
        bool mustered = Muster != null;
        walker.Walk(ref isHero);
        walker.Walk(ref mustered);
        if (walker.IsReading)
        {
            Hero = isHero ? new HeroState() : null;
            Muster = mustered ? new MusterState() : null;
        }

        Hero?.Walk(walker);
        Muster?.Walk(walker);
        Conditions.Walk(walker);
        Forced.Walk(walker);
        WalkStealing(walker);
        if (_side == SideId.Neutral)
        {
            Neutral = walker.IsReading ? new NeutralState() : Neutral;
            Neutral!.Walk(walker);
        }
    }

    /// <summary>What it keeps in a match with research: its post, and what it served before it was called to arms.</summary>
    internal void WalkPost(IStateWalker walker)
    {
        walker.Walk(ref _post);
        walker.Walk(ref _served);
    }

    internal void WalkServed(IStateWalker walker) => walker.Walk(ref _served);

    internal void WalkPack(IStateWalker walker)
    {
        bool has = Pack != null;
        walker.Walk(ref has);
        Pack = !has ? null : walker.IsReading ? new PackState() : Pack;
        Pack?.Walk(walker);
    }

    private void WalkStealing(IStateWalker walker)
    {
        bool steals = Stealing != null;
        walker.Walk(ref steals);
        if (walker.IsReading)
        {
            Stealing = steals ? new StealingState() : null;
        }

        Stealing?.Walk(walker);
        DefinitionId? good = Stolen?.Good;
        int amount = Stolen?.Amount ?? 0;
        int victim = (int)(Stolen?.Victim ?? default);
        walker.Walk(ref good);
        walker.Walk(ref amount);
        walker.Walk(ref victim);
        if (walker.IsReading)
        {
            Stolen = good is DefinitionId stolen ? new StolenGoods(stolen, amount, (SideId)victim) : null;
        }
    }
}

using System;
using System.Collections.Generic;
using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Navigation;

namespace NexusClash.Simulation.Heroes;

/// <summary>The Hero part of a Unit: its abilities' cooldowns, the wall it stands as, its drum and rhythm, what it strikes and how often in a row, whom it flies at, where it was, whether it was in a fight, and what it hauls and smells. What its abilities do stands in its definition.</summary>
public sealed class HeroState
{
    private readonly float[] _cooldowns = new float[Enum.GetValues<AbilitySlot>().Length];
    private bool _isWall;
    private Vector3 _wallCenter;
    private Vector3 _wallSize;
    private float _wallYaw;
    private int _focusTarget;
    private float _focusSeconds;
    private DefinitionId? _cargoType;
    private int _cargoAmount;
    private float _haulSeconds;
    private DefinitionId? _lostBody;
    private int _lostBodyHp;
    private int _goodsToRebuild;
    private int _strippedSite;
    private float _strippedGoods;
    private float _gutSeconds;
    private float _fightSeconds;
    private bool _isSwinging;
    private readonly List<int> _kicked = [];
    private float _drumFactor;
    private int _lastCast;
    private float _lastCastBonus;
    private float _rhythmSeconds;
    private float _awaySeconds;
    private float _noseSeconds;
    private readonly List<Scent> _scents = [];
    private int _hitTarget;
    private int _hitsInARow;
    private float _hitSeconds;
    private int _flightTarget;
    private Vector3 _flightStart;

    /// <summary>Seconds until the ability in <paramref name="slot"/> can be used again.</summary>
    public float CooldownOf(AbilitySlot slot) => _cooldowns[(int)slot];

    /// <summary>True while it stands as a wall (<see cref="StandAsWall"/>): it can't move or attack.</summary>
    public bool IsWall => _isWall;

    /// <summary>The ground the wall covers, while it is one.</summary>
    public NavFootprint Wall => new(_wallCenter, new Vector2(_wallSize.X, _wallSize.Z), _wallYaw);

    /// <summary>True while it drums (<see cref="DrumBeat"/>): it can't attack.</summary>
    public bool IsDrumming => _drumFactor > 0f;

    /// <summary>How fast those who hear its drum attack; 0 while it doesn't drum.</summary>
    internal float DrumFactor => _drumFactor;

    /// <summary>Seconds in which another cast than its last one is still stronger (<see cref="Rhythm"/>); 0 once a cast starts anew.</summary>
    public float RhythmSeconds => _rhythmSeconds;

    /// <summary>What it cast last, while that counts for its <see cref="Rhythm"/>; null otherwise.</summary>
    public AbilitySlot? RhythmSlot => _rhythmSeconds > 0f ? (AbilitySlot)_lastCast : null;

    /// <summary>What it struck last, while that is recent enough to count for <see cref="FocusDamage"/>; none otherwise.</summary>
    public EntityId FocusTarget => new(_focusSeconds > 0f ? _focusTarget : 0);

    /// <summary>The Raw resource it hauls; null while it carries none.</summary>
    public DefinitionId? CargoType => _cargoType;
    public int CargoAmount => _cargoAmount;

    /// <summary>What it is once it has its body back, while it goes on foot (<see cref="LeaveBody"/>); null while it has it.</summary>
    public DefinitionId? LostBody => _lostBody;

    /// <summary>How many Goods it still needs for that; 0 while it has its body.</summary>
    public int GoodsToRebuild => _goodsToRebuild;

    /// <summary>The enemy building it takes apart now: a Construction site (<see cref="StripSite"/>) or a finished one (<see cref="GutBuilding"/>); none while it doesn't.</summary>
    public EntityId StrippedSite => new(_strippedSite);
    public bool IsStripping => _strippedSite != 0;

    /// <summary>True while that is a finished building, which it breaks once it is done.</summary>
    internal bool IsGutting => IsStripping && _gutSeconds > 0f;

    /// <summary>True for a while after it hit an enemy or was hit by one; only for a Hero with a <see cref="Riposte"/>.</summary>
    internal bool IsFighting => _fightSeconds > 0f;

    /// <summary>How long until it counts as out of the fight.</summary>
    internal float FightSecondsLeft => _fightSeconds;

    /// <summary>True in the middle of a <see cref="SwingToEdge"/>.</summary>
    internal bool IsSwinging => _isSwinging;

    /// <summary>Seconds until it is back from the Deposit it flew to (<see cref="FetchFromDeposit"/>); 0 while it isn't away.</summary>
    public float AwaySeconds => _awaySeconds;
    public bool IsAway => _awaySeconds > 0f;

    /// <summary>What it smelled last (<see cref="DeliveryScent"/>), in Seat order of the Sides.</summary>
    public IReadOnlyList<Scent> Scents => _scents;

    /// <summary>The HP it gets back with its body.</summary>
    internal int LostBodyHp => _lostBodyHp;

    internal void LoseBody(DefinitionId? body, int hp, int goodsToRebuild)
    {
        _lostBody = body;
        _lostBodyHp = hp;
        _goodsToRebuild = goodsToRebuild;
    }

    /// <summary>Puts up to <paramref name="goods"/> into the body it lost; returns how many went in.</summary>
    internal int Rebuild(int goods)
    {
        int used = SimMath.Min(goods, _goodsToRebuild);
        _goodsToRebuild -= used;
        return used;
    }

    internal void RegainBody() => LoseBody(null, 0, 0);

    internal void StartCooldown(AbilitySlot slot, float seconds) => _cooldowns[(int)slot] = SimMath.Max(0f, seconds);

    internal void StandAsWall(Vector3 center, StandAsWall wall, float yaw)
    {
        _isWall = true;
        _wallCenter = center;
        _wallSize = new Vector3(wall.Width, 0f, wall.Depth);
        _wallYaw = yaw;
    }

    internal void PackUp() => _isWall = false;

    internal void StartDrum(float factor) => _drumFactor = factor;

    internal void StopDrum() => _drumFactor = 0f;

    /// <summary>How much stronger a cast of <paramref name="slot"/> is now, 0.2 for 20%.</summary>
    internal float BonusOf(AbilitySlot slot, Rhythm rhythm) =>
        RhythmSlot is AbilitySlot last && last != slot ? SimMath.Min(rhythm.MaxBonus, _lastCastBonus + rhythm.StepBonus) : 0f;

    /// <summary>Counts a cast of <paramref name="slot"/> that was <paramref name="bonus"/> stronger towards the next one.</summary>
    internal void NoteCast(AbilitySlot slot, float bonus, Rhythm rhythm)
    {
        _lastCast = (int)slot;
        _lastCastBonus = bonus;
        _rhythmSeconds = rhythm.WindowSeconds;
    }

    /// <summary>What it hit last, while that counts for its <see cref="GrowingHits"/>; none otherwise.</summary>
    internal EntityId HitTarget => new(_hitSeconds > 0f ? _hitTarget : 0);

    /// <summary>How much more its next hit on <paramref name="target"/> does.</summary>
    internal int HitBonusOn(EntityId target, GrowingHits growing) =>
        !target.IsNone && HitTarget == target ? SimMath.Min(growing.MaxBonus, _hitsInARow * growing.BonusPerHit) : 0;

    internal void NoteHit(EntityId target, GrowingHits growing)
    {
        _hitsInARow = HitTarget == target ? _hitsInARow + 1 : 1;
        _hitTarget = target.Value;
        _hitSeconds = growing.ResetSeconds;
    }

    /// <summary>The enemy it flies at now (<see cref="FlyAtUnit"/>), until it struck; none otherwise.</summary>
    public EntityId FlightTarget => new(_flightTarget);

    /// <summary>Where it took off for that.</summary>
    internal Vector3 FlightStart => _flightStart;

    /// <summary>Where it was lately, while that counts for <see cref="KnownWays"/>.</summary>
    public HeroTrail Trail { get; } = new();

    internal void FlyAt(EntityId target, Vector3 from)
    {
        _flightTarget = target.Value;
        _flightStart = from;
    }

    internal void EndFlight() => FlyAt(EntityId.None, default);

    internal void StartStripping(EntityId site)
    {
        _strippedSite = site.Value;
        _strippedGoods = 0f;
        _gutSeconds = 0f;
    }

    internal void StopStripping() => _strippedSite = 0;

    internal void StartGutting(float seconds) => _gutSeconds = seconds;

    /// <summary>Works <paramref name="seconds"/> on breaking the building; true once it is done, with a hair of slack for float drift.</summary>
    internal bool AdvanceGutting(float seconds)
    {
        _gutSeconds -= seconds;
        if (_gutSeconds > 1e-3f)
        {
            return false;
        }

        _gutSeconds = 0f;
        return true;
    }

    internal void NoteFight(float quietSeconds) => _fightSeconds = quietSeconds;

    internal void StartSwing()
    {
        _isSwinging = true;
        _kicked.Clear();
    }

    internal void EndSwing()
    {
        _isSwinging = false;
        _kicked.Clear();
    }

    /// <summary>True the first time its swing passes <paramref name="unit"/>, and never again on that swing.</summary>
    internal bool KicksFirstTime(EntityId unit)
    {
        if (_kicked.Contains(unit.Value))
        {
            return false;
        }

        _kicked.Add(unit.Value);
        return true;
    }

    /// <summary>Takes <paramref name="goods"/> out of the site; returns the whole ones it has together now.</summary>
    internal int Strip(float goods)
    {
        _strippedGoods += goods;

        // A hair of slack, so float drift doesn't keep the last one back.
        int whole = (int)SimMath.Floor(_strippedGoods + 1e-3f);
        _strippedGoods = SimMath.Max(0f, _strippedGoods - whole);
        return whole;
    }

    internal void Focus(EntityId target, float seconds)
    {
        _focusTarget = target.Value;
        _focusSeconds = seconds;
    }

    /// <summary>Works <paramref name="seconds"/> at a Deposit, fewer than passed where it gives slowly; true each time that makes one more Good.</summary>
    internal bool AdvanceHauling(float seconds, float secondsPerGood)
    {
        _haulSeconds += seconds;
        if (_haulSeconds < secondsPerGood)
        {
            return false;
        }

        _haulSeconds = 0f;
        return true;
    }

    internal void StopHauling() => _haulSeconds = 0f;

    internal void Load(DefinitionId good, int amount)
    {
        _cargoType = good;
        _cargoAmount += amount;
    }

    internal void Unload()
    {
        _cargoType = null;
        _cargoAmount = 0;
    }

    internal void FlyOff(float seconds) => _awaySeconds = seconds;

    /// <summary>Counts down the time it is away; true once that is over, with a hair of slack for float drift.</summary>
    internal bool AdvanceAway(float seconds)
    {
        _awaySeconds -= seconds;
        if (_awaySeconds > 1e-3f)
        {
            return false;
        }

        _awaySeconds = 0f;
        return true;
    }

    /// <summary>True when it smells again: at once, then every <paramref name="everySeconds"/>.</summary>
    internal bool AdvanceNose(float seconds, float everySeconds)
    {
        _noseSeconds -= seconds;
        if (_noseSeconds > 0f)
        {
            return false;
        }

        _noseSeconds += everySeconds;
        return true;
    }

    internal void Smell(List<Scent> scents)
    {
        _scents.Clear();
        _scents.AddRange(scents);
    }

    internal void Tick(float seconds)
    {
        for (int i = 0; i < _cooldowns.Length; i++)
        {
            _cooldowns[i] = SimMath.Max(0f, _cooldowns[i] - seconds);
        }

        _focusSeconds = SimMath.Max(0f, _focusSeconds - seconds);
        _rhythmSeconds = SimMath.Max(0f, _rhythmSeconds - seconds);
        _hitSeconds = SimMath.Max(0f, _hitSeconds - seconds);
        _fightSeconds = SimMath.Max(0f, _fightSeconds - seconds);
    }

    internal void Walk(IStateWalker walker)
    {
        for (int i = 0; i < _cooldowns.Length; i++)
        {
            walker.Walk(ref _cooldowns[i]);
        }

        walker.Walk(ref _isWall);
        walker.Walk(ref _wallCenter);
        walker.Walk(ref _wallSize);
        walker.Walk(ref _wallYaw);
        walker.Walk(ref _focusTarget);
        walker.Walk(ref _focusSeconds);
        walker.Walk(ref _cargoType);
        walker.Walk(ref _cargoAmount);
        walker.Walk(ref _haulSeconds);
        walker.Walk(ref _lostBody);
        walker.Walk(ref _lostBodyHp);
        walker.Walk(ref _goodsToRebuild);
        walker.Walk(ref _strippedSite);
        walker.Walk(ref _strippedGoods);
        walker.Walk(ref _drumFactor);
        walker.Walk(ref _lastCast);
        walker.Walk(ref _lastCastBonus);
        walker.Walk(ref _rhythmSeconds);
        walker.Walk(ref _hitTarget);
        walker.Walk(ref _hitsInARow);
        walker.Walk(ref _hitSeconds);
        walker.Walk(ref _flightTarget);
        walker.Walk(ref _flightStart);
        Trail.Walk(walker);
        walker.Walk(ref _awaySeconds);
        walker.Walk(ref _noseSeconds);
        walker.Walk(ref _gutSeconds);
        walker.Walk(ref _fightSeconds);
        walker.Walk(ref _isSwinging);
        WalkKicked(walker);
        WalkScents(walker);
    }

    private void WalkKicked(IStateWalker walker)
    {
        int count = _kicked.Count;
        walker.Walk(ref count);
        if (walker.IsReading)
        {
            _kicked.Clear();
        }

        for (int i = 0; i < count; i++)
        {
            int unit = walker.IsReading ? 0 : _kicked[i];
            walker.Walk(ref unit);
            if (walker.IsReading)
            {
                _kicked.Add(unit);
            }
        }
    }

    private void WalkScents(IStateWalker walker)
    {
        int count = _scents.Count;
        walker.Walk(ref count);
        if (walker.IsReading)
        {
            _scents.Clear();
        }

        for (int i = 0; i < count; i++)
        {
            Scent scent = walker.IsReading ? default : _scents[i];
            int side = (int)scent.Side;
            Vector3 position = scent.Position;
            DefinitionId good = scent.Good;
            walker.Walk(ref side);
            walker.Walk(ref position);
            walker.Walk(ref good);
            if (walker.IsReading)
            {
                _scents.Add(new Scent((SideId)side, position, good));
            }
        }
    }
}

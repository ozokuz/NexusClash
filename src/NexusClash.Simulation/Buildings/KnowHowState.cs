using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Power;
using NexusClash.Simulation.Production;

namespace NexusClash.Simulation.Buildings;

/// <summary>What a building keeps for the ways of working that research opens. The match walks it in a mode with research.</summary>
public sealed class KnowHowState
{
    private int _partner;
    private bool _restsForPartner;
    private int _ticksIdle;
    private bool _hadProps;
    private int _ticksWithoutProps;
    private int _drivenPercent;
    private bool _isLocked;
    private int _ticksWild;
    private bool _wantsRed;
    private int _pressureTicks;
    private int _ticksInRed;
    private int _ticksToBurst;
    private int _ticksTaken;
    private int _takenBy;
    private int _cellarPlaces;
    private int _ticksDigging;
    private int _caught;
    private int _caughtRest;
    private int _ticksEmptied;
    private long _placedAt;
    private int _strikes;
    private int _workDone;
    private int _digs;
    private int _posted;
    private bool _wasAttacked;
    private int _secondsGrown;
    private int _ticksRipe;
    private bool _isRotten;
    private bool _isCopy;
    private int _faultAt;
    private bool _isMasters;
    private int _master;
    private int _masterTicks;
    private int _masterAwayTicks;
    private bool _mastersNow;
    private bool _hasBill;
    private GoodAmounts _bill;

    /// <summary>The building it shares one crew with; none when it has its own.</summary>
    public EntityId Partner => new(_partner);

    internal EntityId? PartnerOrNull => _partner == 0 ? null : Partner;

    /// <summary>True while that crew is with its partner, so that it stands still.</summary>
    public bool RestsForPartner { get => _restsForPartner; internal set => _restsForPartner = value; }

    /// <summary>For how long the crew has had nothing to work on here, in ticks.</summary>
    internal int TicksIdle { get => _ticksIdle; set => _ticksIdle = value; }

    /// <summary>True for a pit that has had something to hold its roof up, which it needs from then on.</summary>
    internal bool HadProps { get => _hadProps; set => _hadProps = value; }

    /// <summary>For how long nothing has held the roof of a pit up, in ticks.</summary>
    internal int TicksWithoutProps { get => _ticksWithoutProps; set => _ticksWithoutProps = value; }

    /// <summary>How fast the drive beside it makes it go, in percent; 0 while none drives it.</summary>
    internal int DrivenPercent { get => _drivenPercent; set => _drivenPercent = value; }

    /// <summary>True for a drive that its player has locked: it drives nothing and no Storm turns it.</summary>
    internal bool IsLocked { get => _isLocked; set => _isLocked = value; }

    /// <summary>For how long a drive has run wild, in ticks.</summary>
    internal int TicksWild { get => _ticksWild; set => _ticksWild = value; }

    /// <summary>True when its player wants the pressure in the red.</summary>
    internal bool WantsRed { get => _wantsRed; set => _wantsRed = value; }

    /// <summary>The pressure, as the ticks it takes to rise there.</summary>
    internal int PressureTicks { get => _pressureTicks; set => _pressureTicks = value; }

    /// <summary>For how long it has been in the red since the last time that could have cracked it, in ticks.</summary>
    internal int TicksInRed { get => _ticksInRed; set => _ticksInRed = value; }

    /// <summary>How long a cracked one still holds, in ticks; 0 for one without a crack.</summary>
    internal int TicksToBurst { get => _ticksToBurst; set => _ticksToBurst = value; }

    /// <summary>For how long <see cref="TakenBy"/> has stood at a post that nobody defends, in ticks.</summary>
    internal int TicksTaken { get => _ticksTaken; set => _ticksTaken = value; }

    internal SideId TakenBy { get => (SideId)_takenBy; set => _takenBy = (int)value; }

    /// <summary>How many places the cellar under it has, from the moment somebody began to dig it; 0 for none.</summary>
    internal int CellarPlaces => _cellarPlaces;

    /// <summary>For how long people still dig, in ticks.</summary>
    internal int TicksDigging { get => _ticksDigging; set => _ticksDigging = value; }

    /// <summary>True once its cellar is dug.</summary>
    internal bool HasCellar => _cellarPlaces > 0 && _ticksDigging == 0;

    internal void BeginCellar(int places, int ticks) => (_cellarPlaces, _ticksDigging) = (places, ticks);

    /// <summary>What a catcher holds until somebody empties it (<see cref="Definitions.CatcherRecord.Room"/>).</summary>
    internal int Caught { get => _caught; set => _caught = value; }

    /// <summary>What has come of the next piece, in parts of a full Storm's minute.</summary>
    internal int CaughtRest { get => _caughtRest; set => _caughtRest = value; }

    /// <summary>For how long somebody has been emptying it, in ticks.</summary>
    internal int TicksEmptied { get => _ticksEmptied; set => _ticksEmptied = value; }

    /// <summary>The tick it was placed at.</summary>
    internal long PlacedAt { get => _placedAt; set => _placedAt = value; }

    /// <summary>How often its crew has struck the ground.</summary>
    internal int Strikes { get => _strikes; set => _strikes = value; }

    /// <summary>What the crew has done of the next strike or of what it digs, in thousandths of a tick of a full crew.</summary>
    internal int WorkDone { get => _workDone; set => _workDone = value; }

    /// <summary>The square of the Map with the Deposit that its crew digs open; null while it digs none.</summary>
    internal int? Digs { get => _digs == 0 ? null : _digs - 1; set => _digs = value + 1 ?? 0; }

    /// <summary>How many fighters have a post there.</summary>
    internal int Posted { get => _posted; set => _posted = value; }

    /// <summary>True from a hit by an enemy until that attack is over.</summary>
    internal bool WasAttacked { get => _wasAttacked; set => _wasAttacked = value; }

    /// <summary>What it costs its Side, where that isn't what its record says; null else. What comes back of it is a share of this.</summary>
    internal GoodAmounts? Bill
    {
        get => _hasBill ? _bill : null;
        set => (_hasBill, _bill) = (value != null, value ?? default);
    }

    /// <summary>True for one that was built after a pattern, from a kit.</summary>
    internal bool IsCopy { get => _isCopy; set => _isCopy = value; }

    /// <summary>The building of its type whose damage stops them all; none while they are whole enough.</summary>
    internal EntityId FaultAt { get => new(_faultAt); set => _faultAt = value.Value; }

    /// <summary>True for the one of its type that is named the Master's.</summary>
    internal bool IsMasters { get => _isMasters; set => _isMasters = value; }

    /// <summary>Who learns there or has the skill; none before anybody works there, and where nobody does.</summary>
    internal EntityId Master { get => new(_master); set => _master = value.Value; }

    /// <summary>For how long they have learned, up to what it takes, in ticks.</summary>
    internal int MasterTicks { get => _masterTicks; set => _masterTicks = value; }

    /// <summary>For how long others have worked there since they went, in ticks.</summary>
    internal int MasterAwayTicks { get => _masterAwayTicks; set => _masterAwayTicks = value; }

    /// <summary>Whether a master worked there in the last tick, by which its trays are sized.</summary>
    internal bool MastersNow { get => _mastersNow; set => _mastersNow = value; }

    /// <summary>For how many seconds of the Storm that is on a field has grown.</summary>
    internal int SecondsGrown { get => _secondsGrown; set => _secondsGrown = value; }

    /// <summary>For how long what lies ripe in a field still keeps, in ticks.</summary>
    internal int TicksRipe { get => _ticksRipe; set => _ticksRipe = value; }

    /// <summary>True for a field in which something rotted, until the next Storm.</summary>
    internal bool IsRotten { get => _isRotten; set => _isRotten = value; }

    /// <summary>What turns a drive, looked up once. No part of the state.</summary>
    internal DriveSpot? Spot { get; set; }

    internal void Tie(EntityId partner, bool rests)
    {
        _partner = partner.Value;
        _restsForPartner = rests;
        _ticksIdle = 0;
    }

    internal void Walk(IStateWalker walker)
    {
        walker.Walk(ref _partner);
        walker.Walk(ref _restsForPartner);
        walker.Walk(ref _ticksIdle);
        walker.Walk(ref _hadProps);
        walker.Walk(ref _ticksWithoutProps);
        walker.Walk(ref _drivenPercent);
        walker.Walk(ref _isLocked);
        walker.Walk(ref _ticksWild);
        walker.Walk(ref _wantsRed);
        walker.Walk(ref _pressureTicks);
        walker.Walk(ref _ticksInRed);
        walker.Walk(ref _ticksToBurst);
        walker.Walk(ref _ticksTaken);
        walker.Walk(ref _takenBy);
        walker.Walk(ref _cellarPlaces);
        walker.Walk(ref _ticksDigging);
        walker.Walk(ref _caught);
        walker.Walk(ref _caughtRest);
        walker.Walk(ref _ticksEmptied);
        walker.Walk(ref _placedAt);
        walker.Walk(ref _strikes);
        walker.Walk(ref _workDone);
        walker.Walk(ref _digs);
        walker.Walk(ref _posted);
        walker.Walk(ref _wasAttacked);
        walker.Walk(ref _secondsGrown);
        walker.Walk(ref _ticksRipe);
        walker.Walk(ref _isRotten);
        walker.Walk(ref _isCopy);
        walker.Walk(ref _faultAt);
        walker.Walk(ref _isMasters);
        walker.Walk(ref _master);
        walker.Walk(ref _masterTicks);
        walker.Walk(ref _masterAwayTicks);
        walker.Walk(ref _mastersNow);
        walker.Walk(ref _hasBill);
        if (_hasBill)
        {
            ProductionWalks.Walk(walker, ref _bill);
        }
    }
}

using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;

namespace NexusClash.Simulation.Glades;

/// <summary>
/// A Glade of a match. Where it is, its Cover and its danger follow from the Map and are no secret. What is inside comes from the Event seed and is one until somebody sees it, is told or names it: who knows what is asked of the
/// match alone (Match.GladeKnowledge.cs).
/// </summary>
internal sealed class GladeState
{
    private const long Never = -1;

    private int _id;
    private DefinitionId _content;
    private int _heard;
    private int _named;
    private int _seen;
    private int _knownOpen;
    private int _keepsPerMille = 1000;
    private long _openedAt = Never;
    private int _openedBy = (int)SideId.Neutral;
    private long _clockEndsAt = Never;
    private bool _hasClockRun;
    private bool _isOver;
    private int _surveyWork;
    private bool _hasCentre = true;
    private bool _hasWay;
    private bool _isGateBroken;
    private int _gateBrokenTo;
    private int _shutCuts;
    private long _shutUntil;
    private bool _needsCreature;
    private int _verses;
    private int _harmed;
    private bool _isAsleep;
    private bool _isRoused;
    private GladeParts _parts;
    private int _twin;
    private long _closesAt = Never;

    public GladeState(EntityId id, CoverScreen screen, DefinitionId cover, GladeDanger danger, ValueList<SideId> isFor, DefinitionId content, int sides)
    {
        _id = id.Value;
        Screen = screen;
        Cover = cover;
        Danger = danger;
        For = isFor;
        _content = content;
        KnownCuts = new bool[sides][];
    }

    public EntityId Id => new(_id);

    /// <summary>What still stands of the Cover.</summary>
    public CoverScreen Screen { get; }

    public DefinitionId Cover { get; }

    public GladeDanger Danger { get; }

    /// <summary>Which matched set of the Map it belongs to; null for one that was put down by itself.</summary>
    public int? Set { get; init; }

    /// <summary>The Sides it is fair for.</summary>
    public ValueList<SideId> For { get; }

    /// <summary>What is inside: a secret.</summary>
    public DefinitionId Content => _content;

    /// <summary>What it is put together from beside that: as secret.</summary>
    public GladeParts Parts => _parts;

    /// <summary>All of that together. It follows from <see cref="Content"/> and <see cref="Parts"/>, so it is no state; null until somebody asks.</summary>
    public WholeGlade? Whole { get; set; }

    /// <summary>The Glade that is one with it; none for most.</summary>
    public EntityId Twin { get => new(_twin); set => _twin = value.Value; }

    /// <summary>When its Cover closes again; null for never, and once it did.</summary>
    public long? ClosesAt { get => _closesAt == Never ? null : _closesAt; set => _closesAt = value ?? Never; }

    /// <summary>The cells of the gate in its Cover, from outside to inside; empty without one.</summary>
    public ValueList<int> Gate { get; init; } = [];

    /// <summary>True once some of the gate was taken down with the Cover: nobody shuts it any more.</summary>
    public bool IsGateBroken { get => _isGateBroken; set => _isGateBroken = value; }

    /// <summary>True once <paramref name="side"/> has seen that nobody can shut the gate again.</summary>
    public bool IsGateBrokenTo(SideId side) => (_gateBrokenTo & (1 << (int)side)) != 0;

    public void NoteGateBrokenTo(SideId side) => _gateBrokenTo |= 1 << (int)side;

    /// <summary>True while there is a gate that somebody opened.</summary>
    public bool IsGateOpen => Gate.Count > 0 && !_isGateBroken && !Screen[Gate[0]];

    /// <summary>The cells of which somebody may believe that they are gone: those that are, and those of a gate that was shut again.</summary>
    public IEnumerable<int> CellsEverGone => Gate.Count == 0 ? Cuts : Cuts.Concat(Gate.Where(cell => !Cuts.Contains(cell)));

    /// <summary>The cells taken away, in the order they were.</summary>
    public List<int> Cuts { get; } = [];

    /// <summary>The cells each Seat's Team knows to be gone; null for one that knows of none.</summary>
    public bool[]?[] KnownCuts { get; }

    public List<GladeLane> Lanes { get; } = [];

    public List<GladeCamp> Camps { get; } = [];

    /// <summary>The Choices somebody gave, and who, in the order they did.</summary>
    public List<GladeAnswer> Answers { get; } = [];

    /// <summary>What Survey parties put down for Choices that Sides pay for together, in the order they did (<see cref="GladeChoiceRecord.LeastShare"/>).</summary>
    public List<GladePayment> Payments { get; } = [];

    /// <summary>What a Choice still gives here, in thousandths: less once the inside burnt.</summary>
    public int KeepsPerMille { get => _keepsPerMille; set => _keepsPerMille = value; }

    public Vector3 Position => Screen.Position;

    /// <summary>True once one can walk in.</summary>
    public bool IsOpen => _openedAt != Never;
    public long OpenedAt => _openedAt;
    public SideId OpenedBy => (SideId)_openedBy;

    /// <summary>The tick in which its clock runs out; null without one, and once it did.</summary>
    public long? ClockEndsAt { get => _clockEndsAt == Never ? null : _clockEndsAt; set => _clockEndsAt = value ?? Never; }

    /// <summary>True once its clock ran out: only what that leaves can still be chosen.</summary>
    public bool HasClockRun { get => _hasClockRun; set => _hasClockRun = value; }

    /// <summary>True once there is nothing left to choose.</summary>
    public bool IsOver { get => _isOver; set => _isOver = value; }

    /// <summary>True while it is open and doesn't know it: its clock doesn't run and nothing that opening it brings has begun (Match.GladeCrews.cs).</summary>
    public bool IsAsleep { get => _isAsleep; set => _isAsleep = value; }

    /// <summary>True once somebody broke into it: its clock goes on after the last answer.</summary>
    public bool IsRoused { get => _isRoused; set => _isRoused = value; }

    /// <summary>When it is called for Survey parties, and when everybody hears of that; null in a mode without them. The match works both out when it begins, so they are no state.</summary>
    public long? CallAt { get; set; }

    /// <summary>See <see cref="CallAt"/>.</summary>
    public long? NoticeAt { get; set; }

    /// <summary>For how many ticks the first Survey party has been opening it.</summary>
    public int SurveyWork { get => _surveyWork; set => _surveyWork = value; }

    /// <summary>True while what stands in its middle stands there.</summary>
    public bool HasCentre { get => _hasCentre; set => _hasCentre = value; }

    /// <summary>True once a straight way leads through all of it (<see cref="GladeWay"/>): then what stands in its middle stands beside or over that.</summary>
    public bool HasWay { get => _hasWay; set => _hasWay = value; }

    /// <summary>How far fighters are with an answer by force, in the order they began.</summary>
    public List<GladeForce> Forces { get; } = [];

    /// <summary>What goes on in it again and again, in the order it began.</summary>
    public List<GladeBeat> Beats { get; } = [];

    /// <summary>How many verses of a song that grows were sung.</summary>
    public int Verses { get => _verses; set => _verses = value; }

    /// <summary>How many of the first <see cref="Cuts"/> nobody gets through now, as something stands in the lane. One sees through, and another lane helps.</summary>
    public int ShutCuts => _shutCuts;

    /// <summary>Until when that is.</summary>
    public long ShutUntil => _shutUntil;

    /// <summary>True when the lanes are open again as soon as no creature of the Glade is left.</summary>
    public bool ShutNeedsCreature => _needsCreature;

    public void ShutLanes(long until, bool needsCreature) => (_shutCuts, _shutUntil, _needsCreature) = (Cuts.Count, until, needsCreature);

    /// <summary>The Cover stands on <paramref name="cell"/> again. The lanes that something stands in stay the same.</summary>
    public void PutBack(int cell)
    {
        Screen.Set(cell, true);
        int at = Cuts.IndexOf(cell);
        if (at >= 0)
        {
            Cuts.RemoveAt(at);
            _shutCuts -= at < _shutCuts ? 1 : 0;
        }
    }

    public void OpenLanes() => (_shutCuts, _shutUntil, _needsCreature) = (0, 0, false);

    public void Open(long tick, SideId by)
    {
        _openedAt = tick;
        _openedBy = (int)by;
    }

    /// <summary>True when somebody of <paramref name="side"/> heard the second sign.</summary>
    public bool WasHeardBy(SideId side) => Has(_heard, side);

    public void NoteHeard(SideId side) => _heard |= Bit(side);

    /// <summary>True when <paramref name="side"/> was told exactly what is inside.</summary>
    public bool WasNamedTo(SideId side) => Has(_named, side);

    public void NoteNamed(SideId side) => _named |= Bit(side);

    /// <summary>True when <paramref name="side"/> looked inside.</summary>
    public bool WasSeenBy(SideId side) => Has(_seen, side);

    public void NoteSeen(SideId side) => _seen |= Bit(side);

    /// <summary>True when <paramref name="side"/> saw a way in.</summary>
    public bool IsKnownOpenTo(SideId side) => Has(_knownOpen, side);

    public void NoteOpenTo(SideId side) => _knownOpen |= Bit(side);

    /// <summary>True when somebody of <paramref name="side"/> was hurt in it since it was opened.</summary>
    public bool WasHarmed(SideId side) => Has(_harmed, side);

    public void NoteHarmed(SideId side) => _harmed |= Bit(side);

    /// <summary>Puts <paramref name="content"/> and <paramref name="parts"/> inside, as the match begins or for whoever stages one.</summary>
    public void Stage(DefinitionId content, GladeParts parts = default) => (_content, _parts, Whole) = (content, parts, null);

    public GladeCamp? CampAt(EntityId building) => Camps.Find(camp => camp.Building == building);

    private static int Bit(SideId side) => side == SideId.Neutral ? 0 : 1 << (int)side;

    private static bool Has(int mask, SideId side) => (mask & Bit(side)) != 0;

    /// <summary>What changes about it. The rest follows from the Map.</summary>
    public void Walk(IStateWalker walker)
    {
        walker.Walk(ref _id);
        walker.Walk(ref _content);
        walker.Walk(ref _heard);
        walker.Walk(ref _named);
        walker.Walk(ref _seen);
        walker.Walk(ref _knownOpen);
        walker.Walk(ref _keepsPerMille);
        walker.Walk(ref _openedAt);
        walker.Walk(ref _openedBy);
        walker.Walk(ref _clockEndsAt);
        walker.Walk(ref _hasClockRun);
        walker.Walk(ref _isOver);
        walker.Walk(ref _surveyWork);
        walker.Walk(ref _hasCentre);
        walker.Walk(ref _hasWay);
        walker.Walk(ref _isGateBroken);
        walker.Walk(ref _gateBrokenTo);
        walker.Walk(ref _shutCuts);
        walker.Walk(ref _shutUntil);
        walker.Walk(ref _needsCreature);
        walker.Walk(ref _verses);
        walker.Walk(ref _harmed);
        walker.Walk(ref _isAsleep);
        walker.Walk(ref _isRoused);
        _parts = GladeParts.Walk(walker, _parts);
        walker.Walk(ref _twin);
        walker.Walk(ref _closesAt);
        Whole = walker.IsReading ? null : Whole;
        Match.WalkList<GladeBeat>(walker, Beats, beat => GladeBeat.Walk(walker, beat));
        Match.WalkList<GladeForce>(walker, Forces, force => GladeForce.Walk(walker, force));
        Match.WalkList(walker, Cuts, cell =>
        {
            walker.Walk(ref cell);
            return cell;
        });
        if (walker.IsReading)
        {
            for (int cell = 0; cell < Screen.Count; cell++)
            {
                Screen.Set(cell, Screen.IsOfRing(cell));
            }

            Cuts.ForEach(cell => Screen.Set(cell, false));
        }

        int[] ever = [.. CellsEverGone];
        for (int side = 0; side < KnownCuts.Length; side++)
        {
            bool knows = KnownCuts[side] != null;
            walker.Walk(ref knows);
            KnownCuts[side] = knows ? KnownCuts[side] ?? new bool[Screen.Count] : null;
            for (int i = 0; knows && i < ever.Length; i++)
            {
                walker.Walk(ref KnownCuts[side]![ever[i]]);
            }
        }

        Match.WalkList<GladeLane>(walker, Lanes, lane => GladeLane.Walk(walker, lane));
        Match.WalkList<GladeCamp>(walker, Camps, camp => GladeCamp.Walk(walker, camp));
        Match.WalkList<GladeAnswer>(walker, Answers, answer => GladeAnswer.Walk(walker, answer));
        Match.WalkList<GladePayment>(walker, Payments, payment => GladePayment.Walk(walker, payment));
    }
}

/// <summary>What <paramref name="Side"/> chose in a Glade, by itself or with <paramref name="Partner"/>, and whether <paramref name="IsByWay"/> it had learned (<see cref="AddGladeWay"/>).</summary>
public readonly record struct GladeAnswer(DefinitionId Choice, SideId Side, SideId? Partner, bool IsByWay = false)
{
    internal static GladeAnswer Walk(IStateWalker walker, GladeAnswer answer)
    {
        DefinitionId choice = answer.Choice;
        int side = (int)answer.Side;
        int partner = answer.Partner is SideId other ? (int)other : int.MinValue;
        walker.Walk(ref choice);
        walker.Walk(ref side);
        bool isByWay = answer.IsByWay;
        walker.Walk(ref partner);
        walker.Walk(ref isByWay);
        return new GladeAnswer(choice, (SideId)side, partner == int.MinValue ? null : (SideId)partner, isByWay);
    }
}

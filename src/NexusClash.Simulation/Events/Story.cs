using System.Collections.Generic;
using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;

namespace NexusClash.Simulation.Events;

/// <summary>What was done at a step of a chain. Sent and saved in Keyframes: append only.</summary>
public enum StoryDeed
{
    EggHauledHome = 0,
    EggSold = 1,
    EggLeftAlone = 2,
    ChildStayed = 3,
    ChildLuredAway = 4,
    EggBoughtBack = 5,
    NobodyBoughtEgg = 6,
    WentNearChild = 7,
    NobodyWentNearChild = 8,
    MotherThankful = 9,
    MotherAngry = 10,
    MotherGotEggBack = 11,
    MotherTookChildHome = 12,

    /// <summary>Whoever had it is out of the match: it went back to where it came from.</summary>
    WentBackAlone = 13,

    HeirSupported = 14,
    HeirCalledFraud = 15,
    NobodySupportedHeir = 16,
    HeirCrowned = 17,
    HeirMovedIn = 18,
    HeirOpenedShop = 19,
    TitleBought = 20,

    /// <summary>The envoys knew the Heir, and so everybody knows it now.</summary>
    HeirWasReal = 21,
    HeirWasFraud = 22,
    EnvoysPaidHost = 23,
    HeirLeftInTheNight = 24,
    EnvoysInsulted = 25,
    HeirRetired = 26,

    /// <summary>Whoever stood by the Heir is out of the match.</summary>
    HeirOnTheirOwn = 27,

    PlotSold = 28,
    NobodySoldPlot = 29,
    CompanyTownOpened = 30,
    ShopsOpened = 31,
    CompanyBankrupt = 32,

    /// <summary>A workshop went to whoever bid most.</summary>
    WorkshopSold = 33,

    /// <summary>The landowner paid double to have it back.</summary>
    PlotBoughtBack = 34,

    /// <summary>Somebody else bought a plot, with the shop on it.</summary>
    PlotSoldOn = 35,
    ShopGivenUp = 36,
    CompanyLeft = 37,

    /// <summary>All who signed are out of the match.</summary>
    SignersGone = 38,
}

/// <summary>One line of the history that the next card repeats.</summary>
/// <param name="By">Who did it; null for nobody, or for all of them.</param>
public readonly record struct StoryNote(DefinitionId Event, StoryDeed Deed, SideId? By);

/// <summary>
/// The chain of a match as far as it went (Match.Stories.cs). It lives on between the events of its steps, whatever becomes of whoever began it, and says which card is next. What it knows that players don't stays here:
/// a view gets only its <see cref="Notes"/> and what one can see on the ground.
/// </summary>
internal abstract class Story
{
    private int _step;
    private int _dueAt;

    /// <summary>How many steps are over.</summary>
    public int Step => _step;

    /// <summary>True when the event that is on brought it to an end, though something had already turned it to another step.</summary>
    public virtual bool IsOver => false;

    /// <summary>What was done so far, the oldest first.</summary>
    public List<StoryNote> Notes { get; } = [];

    /// <summary>The event of the next step; null before the first one and after the last.</summary>
    public abstract DefinitionId? Next { get; }

    /// <summary>In whose hands it is now; null for nobody's.</summary>
    public virtual SideId? Owner => null;

    /// <summary>True when the next step can come as the event after the first <paramref name="played"/>.</summary>
    public bool IsDue(int played) => Next != null && played >= _dueAt;

    /// <summary>A step is over as event number <paramref name="played"/>, and <paramref name="between"/> others come before the next.</summary>
    public void Turn(int played, int between) => (_step, _dueAt) = (_step + 1, played + between);

    /// <summary>Puts it where it is before <paramref name="next"/>, one of its later steps, as if <paramref name="owner"/> had begun it at <paramref name="place"/>: for tests, tools and stagings.</summary>
    public abstract void Stage(IEventHost host, DefinitionId next, SideId owner, Vector3 place);

    protected void StageStep(int step) => (_step, _dueAt) = (step, 0);

    public void Note(DefinitionId mapEvent, StoryDeed deed, SideId? by = null) => Notes.Add(new StoryNote(mapEvent, deed, by));

    /// <summary>The same, but only the first time <paramref name="by"/> does it at this event.</summary>
    public void NoteOnce(DefinitionId mapEvent, StoryDeed deed, SideId by)
    {
        if (!Notes.Contains(new StoryNote(mapEvent, deed, by)))
        {
            Note(mapEvent, deed, by);
        }
    }

    /// <summary>What goes on between and during its steps, once a second.</summary>
    public virtual void Tick(IEventHost host)
    {
    }

    /// <summary>A Weather cycle is over.</summary>
    public virtual void EndCycle(IEventHost host)
    {
    }

    /// <summary><paramref name="side"/> is out of the match. The story has to end well all the same.</summary>
    public virtual void Leave(IEventHost host, SideId side)
    {
    }

    /// <summary>Where something of it stands in the way of Carts, and how far around; null when nothing does.</summary>
    public virtual (Vector3 Place, float Reach)? BlocksRoad(IEventHost host) => null;

    /// <summary>The Side whose town no Storm reaches now; null for none.</summary>
    public virtual (SideId Owner, float Reach)? Sheltered => null;

    /// <summary>True while the people of <paramref name="side"/> are proud of what it brought them: that lifts their mood by a step.</summary>
    public virtual bool IsProud(SideId side) => false;

    /// <summary>What of a load of <paramref name="amount"/> <paramref name="good"/> that a Cart of <paramref name="side"/> brings home goes to another Side, and to whom; null for nothing.</summary>
    public virtual (int Crates, SideId To)? Tax(IEventHost host, SideId side, DefinitionId good, int amount) => null;

    /// <summary>The squares of ground that belong to it, by their middle, and how many cells each is wide: nobody builds there.</summary>
    public virtual (ValueList<Vector3> Centers, int Cells) Grounds => ([], 0);

    /// <summary>True for a Worker that goes to a job it gives, and takes no Orders any more.</summary>
    public virtual bool IsHired(EntityId unit) => false;

    /// <summary>The Workers of <paramref name="side"/> that are out of the match while they work for it: they come back, so their places stay taken.</summary>
    public virtual IEnumerable<DefinitionId> WorkersAway(SideId side) => [];

    /// <summary>True when it shows whoever looks for a Side that is a <paramref name="viewer"/> what lies in the Stockpile of <paramref name="other"/>.</summary>
    public virtual bool ShowsStockpile(SideId other, System.Func<SideId, bool> viewer) => false;

    /// <summary>What everybody can see of it on the ground, and how hungry it is.</summary>
    public virtual (EntityId Unit, int Hungry) Seen => default;

    public void Walk(IStateWalker walker)
    {
        walker.Walk(ref _step);
        walker.Walk(ref _dueAt);
        Match.WalkList<StoryNote>(walker, Notes, note =>
        {
            (DefinitionId mapEvent, StoryDeed deed, SideId? by) = note;
            int what = (int)deed;
            int side = (int)(by ?? SideId.Neutral);
            walker.Walk(ref mapEvent);
            walker.Walk(ref what);
            walker.Walk(ref side);
            return new StoryNote(mapEvent, (StoryDeed)what, side == (int)SideId.Neutral ? null : (SideId)side);
        });
        WalkMore(walker);
    }

    protected abstract void WalkMore(IStateWalker walker);

    internal static void WalkSides(IStateWalker walker, List<SideId> sides) => Match.WalkList<SideId>(walker, sides, side =>
    {
        walker.Walk(ref side);
        return side;
    });
}

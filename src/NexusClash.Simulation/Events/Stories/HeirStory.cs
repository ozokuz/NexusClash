using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;

namespace NexusClash.Simulation.Events.Stories;

/// <summary>
/// The Heir, Probably: supported by at least half of all Sides they are crowned and tax every road, supported by fewer they move in with one of those, and supported by nobody they open a shop. At last envoys come who know
/// whether they are real, which was decided before the match.
/// </summary>
/// <param name="Heir">Who they are on the Map.</param>
/// <param name="Then">The second step when they were crowned, when they have a host, and when nobody supported them.</param>
/// <param name="Last">The third for each of these.</param>
/// <param name="TaxEvery">Of how many crates that Carts bring somewhere the ruler takes one.</param>
/// <param name="Food">What a guest eats: of these what their host has most of.</param>
/// <param name="Meals">How much of that in each Weather cycle.</param>
/// <param name="ProudCycles">For how many cycles people are proud of a new title, by one step of mood.</param>
public sealed record HeirStoryRules(
    DefinitionId Id, DefinitionId First, int LeastBetween, int MostBetween, DefinitionId Heir, DefinitionId Hen, HeirCards Then, HeirCards Last, int TaxEvery, ValueList<DefinitionId> Food, int Meals, int ProudCycles)
    : StoryRules(Id, First, LeastBetween, MostBetween)
{
    public override IEnumerable<DefinitionId> Later => [.. Then.All, .. Last.All];

    internal override IEnumerable<DefinitionId> Units => [Heir, Hen];

    internal override Story Create() => new HeirStory(this);

    private protected override bool IsSaneIn(MatchModeRecord mode) => mode.Events?.Open != null && TaxEvery >= 2 && Food.Count > 0 && Meals >= 1 && ProudCycles >= 0;
}

/// <summary>One card for each thing that can have become of the Heir.</summary>
public sealed record HeirCards(DefinitionId Crowned, DefinitionId Guest, DefinitionId Ignored)
{
    internal IEnumerable<DefinitionId> All => [Crowned, Guest, Ignored];
}

/// <summary>What became of the Heir.</summary>
internal enum HeirFate
{
    Asks = 0,
    Crowned = 1,
    Guest = 2,
    Ignored = 3,
}

/// <summary>Whether the Heir is real, which leaves this class only through what a clue says and through the envoys; who stood by them, and what that cost and brought.</summary>
internal sealed class HeirStory(HeirStoryRules rules) : Story, IForesees
{
    private const int Clues = 3;

    /// <summary>Where the hen walks, from where they are.</summary>
    private static readonly Vector3 _besideThem = new(1.2f, 0f, 0.6f);

    private int _fate;
    private bool _isReal;
    private int _wrongClue;
    private EntityId _heir;
    private EntityId _hen;
    private bool _taxes;
    private bool _isFed;
    private bool _hasCrowns;
    private bool _isJudged;
    private int _nextPaid;
    private DefinitionId? _foreseen;
    private int _foreseenAs;

    /// <summary>What Carts of each Side brought since the last crate that was taken, by its number.</summary>
    private readonly int[] _untaxed = new int[(int)SideId.Neutral];
    private readonly int[] _paid = new int[(int)SideId.Neutral];
    private readonly int[] _titles = new int[(int)SideId.Neutral];

    /// <summary>For how many cycles the people of each Side are still proud of their title.</summary>
    private readonly int[] _proud = new int[(int)SideId.Neutral];

    /// <summary>What each supporter got of the taxes, Good by Good.</summary>
    private readonly List<TaxShare> _got = [];

    /// <summary>What the guest ate, with what the host gave them at first.</summary>
    private readonly List<GoodAmount> _eaten = [];

    private readonly record struct TaxShare(SideId Side, DefinitionId Good, int Amount);

    public HeirFate Fate => (HeirFate)_fate;

    public bool IsReal => _isReal;

    /// <summary>Those who gave all they were asked for, the first to do so first.</summary>
    public List<SideId> Supporters { get; } = [];

    /// <summary>Those who called them a fraud.</summary>
    public List<SideId> Accusers { get; } = [];

    /// <summary>True once each Side has a crown of paper.</summary>
    public bool HasCrowns => _hasCrowns;

    /// <summary>What the host spent on them.</summary>
    public IReadOnlyList<GoodAmount> Spent => _eaten;

    public override SideId? Owner => Fate == HeirFate.Guest && Next != null && Supporters.Count > 0 ? Supporters[0] : null;

    public override (EntityId Unit, int Hungry) Seen => (_heir, Fate == HeirFate.Guest && !_isFed ? 1 : 0);

    public bool HasListener => Owner != null && Step >= 1 && _isFed;

    public DefinitionId? Foreseen { get => _foreseen; set => _foreseen = value; }

    public int ForeseenAs { get => _foreseenAs; set => _foreseenAs = value; }

    public int TitlesOf(SideId side) => _titles[(int)side];

    public int TaxPaidBy(SideId side) => _paid[(int)side];

    public int TaxGotBy(SideId side) => _got.Where(share => share.Side == side).Sum(share => share.Amount);

    /// <summary>The envoys come only once, also when whoever stood by the Heir left while they were on their way.</summary>
    public override bool IsOver => _isJudged;

    /// <summary>The envoys said who the Heir is.</summary>
    public void Judge() => _isJudged = true;

    public override DefinitionId? Next => (Step, Fate) switch
    {
        (1, HeirFate.Crowned) => rules.Then.Crowned,
        (1, HeirFate.Guest) => rules.Then.Guest,
        (1, HeirFate.Ignored) => rules.Then.Ignored,
        (2, HeirFate.Crowned) => rules.Last.Crowned,
        (2, HeirFate.Guest) => rules.Last.Guest,
        (2, HeirFate.Ignored) => rules.Last.Ignored,
        _ => null,
    };

    public override void Stage(IEventHost host, DefinitionId next, SideId owner, Vector3 place)
    {
        bool isLast = rules.Last.All.Contains(next);
        HeirCards cards = isLast ? rules.Last : rules.Then;
        Arrive(host, place, place + _besideThem);
        SideId[] supporters = next == cards.Ignored ? [] : [owner];
        SideId[] accusers = [.. host.Sides.Where(side => side != owner)];
        foreach (SideId side in supporters)
        {
            Note(rules.First, StoryDeed.HeirSupported, side);
        }

        Decide(host, supporters, accusers, next == cards.Crowned, []);
        if (isLast)
        {
            _taxes = next == cards.Crowned;
            _isFed = next == cards.Guest;
        }

        StageStep(isLast ? 2 : 1);
    }

    /// <summary>They put their suitcase down at <paramref name="place"/>, and their hen is at <paramref name="hen"/>. Everything there is to know about them was decided long before.</summary>
    public void Arrive(IEventHost host, Vector3 place, Vector3 hen)
    {
        MatchRandom random = host.StoryRandom;
        _isReal = random.Next(0, 2) == 0;
        _wrongClue = random.Next(0, Clues);
        _heir = host.BringUp(rules.Heir, place);
        _hen = host.BringUp(rules.Hen, hen);
    }

    /// <summary>What clue <paramref name="clue"/> says. One of them is wrong, so that two that agree tell the truth.</summary>
    public bool SaysReal(int clue) => _isReal != (clue == _wrongClue);

    /// <summary>Everybody has answered. <paramref name="gift"/> is what each supporter gave.</summary>
    public void Decide(IEventHost host, IReadOnlyList<SideId> supporters, IReadOnlyList<SideId> accusers, bool isCrowned, IReadOnlyList<GoodAmount> gift)
    {
        Supporters.AddRange(supporters);
        Accusers.AddRange(accusers);
        _fate = (int)(supporters.Count == 0 ? HeirFate.Ignored : isCrowned ? HeirFate.Crowned : HeirFate.Guest);
        if (Fate == HeirFate.Guest)
        {
            foreach (GoodAmount each in gift)
            {
                Spend(each);
            }
        }
        else if (Fate == HeirFate.Ignored)
        {
            Note(rules.First, StoryDeed.NobodySupportedHeir);
        }
    }

    /// <summary>They walk to <paramref name="place"/> with their hen. Whoever killed them killed a coat: they come back.</summary>
    public void GoTo(IEventHost host, Vector3 place)
    {
        _heir = Send(host, _heir, rules.Heir, place);
        _hen = Send(host, _hen, rules.Hen, place + _besideThem);
    }

    private static EntityId Send(IEventHost host, EntityId who, DefinitionId unit, Vector3 place)
    {
        if (host.PlaceOf(who) == null)
        {
            return host.BringUp(unit, place);
        }

        host.Direct(who, NeutralGoal.Stand(host.OpenPlaceNear(place)));
        return who;
    }

    public Vector3? PlaceOfHeir(IEventHost host) => host.PlaceOf(_heir);

    /// <summary>From now on every road has its price.</summary>
    public void Crown() => _taxes = true;

    public void GiveTitle(SideId side)
    {
        _titles[(int)side]++;
        _proud[(int)side] = rules.ProudCycles;
    }

    public override bool IsProud(SideId side) => _proud[(int)side] > 0;

    /// <summary>They sit at the table of their host.</summary>
    public void MoveIn() => _isFed = true;

    /// <summary>How many of <paramref name="amount"/> crates that <paramref name="side"/> just brought somewhere are the ruler's, and who gets them; null for nobody.</summary>
    public override (int Crates, SideId To)? Tax(IEventHost host, SideId side, DefinitionId good, int amount)
    {
        SideId[] takers = !_taxes ? [] : [.. Supporters.Where(each => !host.IsOut(each))];
        if (takers.Length == 0)
        {
            return null;
        }

        ref int untaxed = ref _untaxed[(int)side];
        untaxed += amount;

        // The last crate always arrives. What is due then is due next time.
        int crates = SimMath.Min(untaxed / rules.TaxEvery, amount - 1);
        if (crates <= 0)
        {
            return null;
        }

        untaxed -= crates * rules.TaxEvery;
        _paid[(int)side] += crates;
        SideId to = takers[_nextPaid++ % takers.Length];
        int index = _got.FindIndex(share => share.Side == to && share.Good == good);
        if (index < 0)
        {
            _got.Add(new TaxShare(to, good, crates));
        }
        else
        {
            _got[index] = _got[index] with { Amount = _got[index].Amount + crates };
        }

        return (crates, to);
    }

    /// <summary>The ruler was none: the taxes end, each supporter pays back <paramref name="times"/> times what it got as far as it has that, and those who said so from the start share it.</summary>
    /// <returns>How many crates each Side gave, below 0, or got.</returns>
    public IReadOnlyDictionary<SideId, int> PayBack(IEventHost host, int times)
    {
        _taxes = false;
        SideId[] right = [.. Accusers.Where(side => !host.IsOut(side))];
        Dictionary<SideId, int> moved = [];
        int next = 0;
        foreach (TaxShare share in _got.Where(share => !host.IsOut(share.Side)))
        {
            int taken = host.TakeGoods(share.Side, share.Good, share.Amount * times);
            moved[share.Side] = moved.GetValueOrDefault(share.Side) - taken;
            for (int i = 0; i < right.Length; i++)
            {
                // Whoever comes first gets what doesn't divide, and that is somebody else each time.
                int part = (taken + right.Length - 1 - i) / right.Length;
                SideId to = right[(next + i) % right.Length];
                host.GiveGoods(to, share.Good, part);
                moved[to] = moved.GetValueOrDefault(to) + part;
            }

            next++;
        }

        return moved;
    }

    /// <summary>Nobody sees them again, but maybe the hen.</summary>
    public void Vanish(IEventHost host, bool leavesHen)
    {
        host.SendAway(_heir);
        _heir = EntityId.None;
        _isFed = false;
        if (!leavesHen)
        {
            host.SendAway(_hen);
            _hen = EntityId.None;
        }
    }

    public void LeaveCrowns() => _hasCrowns = true;

    private void Spend(GoodAmount spent)
    {
        int index = _eaten.FindIndex(each => each.Good == spent.Good);
        if (index < 0)
        {
            _eaten.Add(spent);
        }
        else
        {
            _eaten[index] = spent with { Amount = _eaten[index].Amount + spent.Amount };
        }
    }

    public override void EndCycle(IEventHost host)
    {
        for (int i = 0; i < _proud.Length; i++)
        {
            _proud[i] = SimMath.Max(0, _proud[i] - 1);
        }

        if (Owner is not SideId owner || Step < 2)
        {
            return;
        }

        int left = rules.Meals;
        foreach (DefinitionId food in rules.Food.Where(host.HasGood).OrderByDescending(food => host.AmountOf(owner, food)).ToArray())
        {
            int eaten = host.TakeGoods(owner, food, left);
            left -= eaten;
            if (eaten > 0)
            {
                Spend(new GoodAmount(food, eaten));
            }
        }

        // Nobody gives good advice on an empty stomach.
        _isFed = left == 0;
    }

    public override void Leave(IEventHost host, SideId side)
    {
        Accusers.Remove(side);
        bool wasHost = Owner == side;
        if (!Supporters.Remove(side) || Next == null)
        {
            return;
        }

        // What they told their host is no word for the next one.
        _foreseen = wasHost ? null : _foreseen;
        if (Supporters.Count > 0)
        {
            // A guest whose host is gone moves on to the next who believed in them.
            if (wasHost && Step >= 2 && host.HomeOf(Supporters[0]) is Vector3 home)
            {
                GoTo(host, home);
            }

            return;
        }

        _fate = (int)HeirFate.Ignored;
        (_taxes, _isFed) = (false, false);
        Note(rules.First, StoryDeed.HeirOnTheirOwn);
    }

    protected override void WalkMore(IStateWalker walker)
    {
        walker.Walk(ref _fate);
        walker.Walk(ref _isReal);
        walker.Walk(ref _wrongClue);
        walker.Walk(ref _heir);
        walker.Walk(ref _hen);
        walker.Walk(ref _taxes);
        walker.Walk(ref _isFed);
        walker.Walk(ref _hasCrowns);
        walker.Walk(ref _isJudged);
        walker.Walk(ref _nextPaid);
        walker.Walk(ref _foreseen);
        walker.Walk(ref _foreseenAs);
        for (int i = 0; i < _untaxed.Length; i++)
        {
            walker.Walk(ref _untaxed[i]);
            walker.Walk(ref _paid[i]);
            walker.Walk(ref _titles[i]);
            walker.Walk(ref _proud[i]);
        }

        Match.WalkList<TaxShare>(walker, _got, share =>
        {
            (SideId side, DefinitionId good, int amount) = share;
            walker.Walk(ref side);
            walker.Walk(ref good);
            walker.Walk(ref amount);
            return new TaxShare(side, good, amount);
        });
        Match.WalkList<GoodAmount>(walker, _eaten, each =>
        {
            (DefinitionId good, int amount) = (each.Good, each.Amount);
            walker.Walk(ref good);
            walker.Walk(ref amount);
            return new GoodAmount(good, amount);
        });
        WalkSides(walker, Supporters);
        WalkSides(walker, Accusers);
    }
}

using System;
using System.Collections.Generic;
using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Roads;

namespace NexusClash.Simulation.Carts;

/// <summary>
/// Who stands where on the roads (ADR 0027). Every cell has two files, one for each direction, of two half cells each; a crossing is one place
/// for all of it. A Cart holds the three half cells it stands on. It goes on by taking the next one, and into a crossing only by taking the
/// crossing and three free half cells behind it at once, so nobody ever stands still on one. Whoever stood too long gets off the road
/// and has the first claim on the place it needs. That is why no ring of Carts can lock itself.
/// It knows nothing of lines, Goods or Workers: the match says who can drive and where to.
/// </summary>
internal sealed class CartTraffic(RoadNetwork roads, CartsRecord rules)
{
    /// <summary>Half a cell, in metres.</summary>
    private const float StepLength = Buildings.BuildGrid.CellSize * 0.5f;

    // By place: eight for each cell, of which a crossing uses the first alone. Who holds each, and the turn in this tick of whoever it is kept for.
    // Worked out from the Carts, so not walked.
    private readonly int[] _holders = new int[roads.Codes.Length * PlacesPerCell];
    private readonly int[] _claims = new int[roads.Codes.Length * PlacesPerCell];
    private readonly List<int> _claimed = [];
    private readonly List<CartState> _asking = [];
    private readonly RoadSides[] _priorities = new RoadSides[roads.Codes.Length];
    private const int PlacesPerCell = 8;

    /// <summary>The flat Units on the road, by cell: nobody takes a place in such a cell. Set anew before each tick, so not walked.</summary>
    private readonly Dictionary<int, EntityId> _flat = [];

    /// <summary>The <see cref="RoadNetwork.Version"/> the places were worked out for.</summary>
    private int _roadVersion;

    /// <summary>True when the roads aren't what they were when the Carts took their places.</summary>
    public bool IsOutOfDate => _roadVersion != roads.Version;

    /// <summary>The Carts aren't where they were, as a Keyframe was restored: their places have to be worked out anew (<see cref="Rebuild"/>).</summary>
    public void Forget() => _roadVersion = -1;

    /// <summary>Which way goes first over each crossing with a sign, by cell; none for one without.</summary>
    public RoadSides PriorityAt(int cell) => _priorities[cell];

    public void SetPriority(int cell, RoadSides axis) => _priorities[cell] = axis;

    /// <summary>
    /// Where flat Units lie in this tick, whom nobody drives into. A Cart that already has a place there drives through: it must never have to
    /// stop on a crossing. Which of them somebody asked for is in <see cref="CartState.BehindRobot"/> then, and those don't stay for ever.
    /// </summary>
    public void ClearFlat() => _flat.Clear();

    public void AddFlat(int cell, EntityId unit) => _flat.TryAdd(cell, unit);

    /// <summary>
    /// Works out anew who holds what, after the roads changed or a Keyframe was restored, and adds to <paramref name="lost"/> the Carts that
    /// have no place on the road any more: it was torn up under them, or became a crossing. Nothing changes where the roads didn't.
    /// </summary>
    public void Rebuild(IReadOnlyList<CartState> carts, List<CartState> lost)
    {
        _roadVersion = roads.Version;
        Array.Clear(_holders);
        ForgetClaims();
        foreach (CartState cart in carts)
        {
            if (cart.Route.Count > 0 && !IsWhole(cart, SimMath.Max(0, cart.Front - CartState.Length + 1), cart.LastStep))
            {
                cart.NeedsRoute = true;
            }

            if (cart.IsOnRoad && !TryStandAgain(cart))
            {
                lost.Add(cart);
            }
        }
    }

    /// <summary>What the Weather made of the roads; null while they are dry. The match sets it before each tick, so it is no state.</summary>
    public MudRecord? Mud { get; set; }

    /// <summary>Where no Weather makes mud; null when it does everywhere. The match sets it before each tick, so it is no state.</summary>
    public Func<Vector3, bool>? StaysDry { get; set; }

    /// <summary>How fast Carts at most go over the cells with a gate that is shut for others, in metres a second; null when there are none. The match sets it before each tick, so it is no state.</summary>
    public IReadOnlyDictionary<int, float>? Gates { get; set; }

    /// <summary>
    /// One tick: every Cart that can drive goes on towards the last place it holds, then those that need the next one ask for it, in the
    /// order of <see cref="ComesFirst"/>. Calls <paramref name="passed"/> with each one that enters a crossing, before it forgets how long it stood.
    /// </summary>
    /// <param name="standsStill">Which Carts go nowhere in this Weather; null when all may.</param>
    /// <param name="mayJoin">Whether a Cart beside the road may drive onto it at all, asked for each that wants to; null when all may.</param>
    public void Tick(IReadOnlyList<CartState> carts, bool hasSigns, Action<CartState, int> passed, Func<CartState, bool>? standsStill = null, Func<CartState, bool>? mayJoin = null)
    {
        ForgetClaims();
        _asking.Clear();
        foreach (CartState cart in carts)
        {
            cart.Behind = cart.BehindRobot = EntityId.None;
            if (!cart.CanDrive || cart.Route.Count == 0 || standsStill?.Invoke(cart) == true)
            {
                continue;
            }

            if (cart.IsOnRoad && cart.Front < cart.Reserved)
            {
                Drive(cart);
            }

            if (cart.Front == cart.Reserved && cart.Front < cart.LastStep && !cart.NeedsRoute && (cart.IsOnRoad || IsSettled(cart)))
            {
                _asking.Add(cart);
            }
        }

        if (_asking.Count > 1)
        {
            _asking.Sort(hasSigns ? ComesFirstBySign : ComesFirst);
        }

        for (int i = 0; i < _asking.Count; i++)
        {
            Ask(_asking[i], turn: i + 1, hasSigns ? carts : null, passed, mayJoin);
        }
    }

    private void ForgetClaims()
    {
        foreach (int place in _claimed)
        {
            _claims[place] = 0;
        }

        _claimed.Clear();
    }

    /// <summary>Takes <paramref name="cart"/> off the road, with everything it holds there.</summary>
    public void Leave(CartState cart)
    {
        for (int step = SimMath.Max(0, cart.Front - CartState.Length + 1); cart.IsOnRoad && step <= cart.Reserved; step++)
        {
            int place = PlaceOf(cart, step);
            if (_holders[place] == cart.Id.Value)
            {
                _holders[place] = 0;
            }
        }

        cart.DropRoute();
    }

    /// <summary>The first crossing on the way ahead of <paramref name="cart"/>, by its place in the route; -1 when there is none.</summary>
    public int CrossingAhead(CartState cart)
    {
        for (int i = (cart.Front + 1) / 2; i < cart.Route.Count; i++)
        {
            if (roads.IsJunction(cart.Route[i]))
            {
                return i;
            }
        }

        return -1;
    }

    /// <summary>
    /// The first cell that <paramref name="cart"/> could go round: the one its queue ends in behind the crossings it waits for, or the next one.
    /// </summary>
    public int BlockedCell(CartState cart)
    {
        int i = (cart.Front + 1) / 2;
        while (i < cart.Route.Count - 1 && (i <= cart.Front / 2 || roads.IsJunction(cart.Route[i])))
        {
            i++;
        }

        return cart.Route[i];
    }

    /// <summary>True when a Cart that came to <paramref name="at"/> from <paramref name="before"/> can drive on to <paramref name="next"/> without turning round.</summary>
    public bool CanGoOn(int before, int at, int next) =>
        before != next && roads.CanLeave(at, before < 0 ? RoadSides.None : SideTowards(before, at), SideTowards(at, next));

    private static RoadSides SideTowards(int from, int to) => CartPath.SideTowards(from, to);

    private void Drive(CartState cart)
    {
        int cell = cart.Route[(cart.Front + 1) / 2];
        float left = roads.At(cell) is { Kind: not RoadKind.None } road
            ? SimMath.Min(
                SimMath.Min(rules.Speed * SimMath.Max(cart.LeastRoadSpeed, roads.Rules.Of(road.Kind).CartSpeed) * (road.Kind == Mud?.Road && StaysDry?.Invoke(cart.Position) != true ? Mud.CartSpeed : 1f), cart.MostSpeed),
                Gates?.GetValueOrDefault(cell, float.PositiveInfinity) ?? float.PositiveInfinity) * TickRate.TickSeconds
            : 0f;
        cart.BreakIn -= left;
        cart.Progress += left / StepLength;
        while (cart.Progress >= 1f && cart.Front < cart.Reserved)
        {
            cart.Progress -= 1f;
            cart.Front++;
            if (cart.Front >= CartState.Length)
            {
                Free(cart, cart.Front - CartState.Length);
            }
        }
    }

    private void Ask(CartState cart, int turn, IReadOnlyList<CartState>? othersWithSigns, Action<CartState, int> passed, Func<CartState, bool>? mayJoin)
    {
        int from = cart.Reserved + 1;
        int crossing = roads.IsJunction(cart.Route[from / 2]) ? cart.Route[from / 2] : -1;
        bool joins = !cart.IsOnRoad;
        if (joins && mayJoin?.Invoke(cart) == false)
        {
            cart.Waited++;
            return;
        }

        int to = joins || crossing >= 0 ? PlaceBehind(cart, from) : from;
        if (!IsWhole(cart, SimMath.Max(0, from - 1), to))
        {
            cart.NeedsRoute = true;
            return;
        }

        bool isUrgent = joins && cart.Waited >= PatienceTicks;
        bool mayGo = crossing < 0 || isUrgent || othersWithSigns == null || !HasToGiveWay(cart, crossing, othersWithSigns);
        if (mayGo && TryTake(cart, from, to, turn))
        {
            if (crossing >= 0)
            {
                passed(cart, crossing);
                cart.Stood = 0;
            }

            cart.Place = CartPlace.Road;
            cart.Reserved = to;
            cart.Waited = 0;
            cart.WaitsAt = -1;
            return;
        }

        if (isUrgent)
        {
            Claim(cart, from, to, turn);
        }

        cart.Progress = 0f;
        cart.Waited++;
        cart.Stood++;
        cart.WaitsAt = crossing;
    }

    /// <summary>How long a Cart stands still before it does something about it, in ticks.</summary>
    public int PatienceTicks { get; } = SimMath.Max(1, (int)(rules.PatienceSeconds * TickRate.TicksPerSecond));

    /// <summary>
    /// Who takes a place first: those beside the road who lost their patience, the longest waiting of them first. Then whoever has right of way,
    /// then the longest waiting. This order is total, so it doesn't matter in which one the Carts asked.
    /// </summary>
    private int ComesFirst(CartState a, CartState b)
    {
        int byUrgency = IsUrgent(b).CompareTo(IsUrgent(a));
        int byWait = b.Waited.CompareTo(a.Waited);
        return byUrgency != 0 ? byUrgency : byWait != 0 ? byWait : a.Id.CompareTo(b.Id);
    }

    private int ComesFirstBySign(CartState a, CartState b)
    {
        int byUrgency = IsUrgent(b).CompareTo(IsUrgent(a));
        int bySign = HasRightOfWay(b).CompareTo(HasRightOfWay(a));
        return byUrgency != 0 ? byUrgency : bySign != 0 ? bySign : ComesFirst(a, b);
    }

    private bool IsUrgent(CartState cart) => !cart.IsOnRoad && cart.Waited >= PatienceTicks;

    private bool HasRightOfWay(CartState cart)
    {
        int next = (cart.Reserved + 1) / 2;
        return HasGivenWay(cart) || HasRightOfWay(cart, next);
    }

    /// <summary>True when a Cart stood at a crossing for so long that no sign holds it back any more: one direction alone would keep the other out for good.</summary>
    private bool HasGivenWay(CartState cart) => cart.Waited >= rules.GiveWaySeconds * TickRate.TicksPerSecond;

    /// <summary>True when the sign at the cell that is number <paramref name="next"/> on its route lets <paramref name="cart"/> go first.</summary>
    private bool HasRightOfWay(CartState cart, int next) => (_priorities[cart.Route[next]] & HeadingAt(cart, next)) != 0;

    /// <summary>True when another Cart that has right of way over <paramref name="crossing"/> is about to get there.</summary>
    private bool HasToGiveWay(CartState cart, int crossing, IReadOnlyList<CartState> carts)
    {
        if (_priorities[crossing] == RoadSides.None || HasRightOfWay(cart))
        {
            return false;
        }

        foreach (CartState other in carts)
        {
            // One that stands still itself, or is stuck, keeps nobody waiting.
            if (!other.IsOnRoad || !other.CanDrive || other.Waited > 0 || other.Route.Count == 0)
            {
                continue;
            }

            int last = SimMath.Min(other.LastStep, other.Front + rules.GiveWayHalfCells);
            for (int i = (other.Reserved + 1) / 2; i <= last / 2; i++)
            {
                if (other.Route[i] == crossing && HasRightOfWay(other, i))
                {
                    return true;
                }
            }
        }

        return false;
    }

    private RoadSides HeadingAt(CartState cart, int index) =>
        index > 0 ? SideTowards(cart.Route[index - 1], cart.Route[index])
            : cart.Route.Count > 1 ? SideTowards(cart.Route[0], cart.Route[1]) : RoadSides.None;

    /// <summary>The half cell a Cart may stand still on when it goes on from <paramref name="from"/>: the first that has only road behind it for its whole length, no crossing. At the latest the end of its route, where it leaves the road.</summary>
    private int PlaceBehind(CartState cart, int from)
    {
        int free = 0;
        for (int step = from; step < cart.LastStep; step++)
        {
            free = roads.IsJunction(cart.Route[step / 2]) ? 0 : free + 1;
            if (free == CartState.Length)
            {
                return step;
            }
        }

        return cart.LastStep;
    }

    private bool TryTake(CartState cart, int from, int to, int turn = 0)
    {
        for (int step = from; step <= to; step++)
        {
            int place = PlaceOf(cart, step);
            if (_holders[place] is not 0 and int holder && holder != cart.Id.Value)
            {
                cart.Behind = new EntityId(holder);
                return false;
            }

            // Whoever has a place already keeps it, which is what turn 0 is for.
            if (turn > 0 && _flat.Count > 0 && _flat.TryGetValue(cart.Route[step / 2], out EntityId robot))
            {
                cart.BehindRobot = robot;
                return false;
            }

            if (_claims[place] is not 0 and int claimer && claimer != turn && !StandsInClaim(cart, claimer))
            {
                return false;
            }
        }

        for (int step = from; step <= to; step++)
        {
            _holders[PlaceOf(cart, step)] = cart.Id.Value;
        }

        return true;
    }

    /// <summary>
    /// True when <paramref name="cart"/> holds a place kept for whoever's turn is <paramref name="turn"/> or comes before: it has to get
    /// through to let that one in. If it waited for the later one too, two claims could wait for each other.
    /// </summary>
    private bool StandsInClaim(CartState cart, int turn)
    {
        for (int step = SimMath.Max(0, cart.Front - CartState.Length + 1); cart.IsOnRoad && step <= cart.Reserved; step++)
        {
            if (_claims[PlaceOf(cart, step)] is not 0 and int claimed && claimed <= turn)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Keeps the places a Cart beside the road needs for it, until they are free: nobody drives in any more, and whoever is there drives out.
    /// The crossings among them only once everything else is free:
    /// what blocks the rest may have to come through there first. Whoever is on a crossing leaves it by itself.
    /// </summary>
    private void Claim(CartState cart, int from, int to, int turn)
    {
        bool isRoadFree = true;
        for (int step = from; step <= to; step++)
        {
            if (roads.IsJunction(cart.Route[step / 2]))
            {
                continue;
            }

            int place = PlaceOf(cart, step);
            isRoadFree &= _holders[place] == 0 && _claims[place] == 0;
            ClaimPlace(place, turn);
        }

        for (int step = from; isRoadFree && step <= to; step++)
        {
            ClaimPlace(PlaceOf(cart, step), turn);
        }
    }

    private void ClaimPlace(int place, int turn)
    {
        if (_claims[place] == 0)
        {
            _claims[place] = turn;
            _claimed.Add(place);
        }
    }

    /// <summary>Lets go of <paramref name="step"/>, unless it is part of a place the Cart still needs, such as a crossing it is halfway over.</summary>
    private void Free(CartState cart, int step)
    {
        int place = PlaceOf(cart, step);
        for (int held = step + 1; held <= cart.Reserved; held++)
        {
            if (PlaceOf(cart, held) == place)
            {
                return;
            }
        }

        _holders[place] = 0;
    }

    /// <summary>Gives a Cart on the road the places it holds again; false when it can't stay there. On what is a crossing now it stays only with room to leave it.</summary>
    private bool TryStandAgain(CartState cart)
    {
        int first = SimMath.Max(0, cart.Front - CartState.Length + 1);
        if (cart.Route.Count == 0 || !IsWhole(cart, first, cart.Reserved))
        {
            return false;
        }

        int rest = cart.Front;
        for (int free = 0, step = first; free < CartState.Length && step <= cart.LastStep; step++)
        {
            free = roads.IsJunction(cart.Route[step / 2]) ? 0 : free + 1;
            rest = step;
        }

        int last = SimMath.Max(cart.Reserved, rest);
        if (!IsWhole(cart, first, last) || !TryTake(cart, first, last))
        {
            return false;
        }

        cart.Reserved = last;
        return true;
    }

    /// <summary>True when a road leads from each cell of the route to the next, between two half cells of it.</summary>
    private bool IsWhole(CartState cart, int from, int to)
    {
        for (int i = from / 2; i <= to / 2; i++)
        {
            if (roads.Codes[cart.Route[i]] == 0
                || (i + 1 <= to / 2 && !roads.CanLeave(cart.Route[i], i > 0 ? HeadingAt(cart, i) : RoadSides.None, SideTowards(cart.Route[i], cart.Route[i + 1]))))
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>The place that half cell <paramref name="step"/> of the route is: a whole crossing, or half of the file that leads out of the cell where the Cart goes on.</summary>
    private int PlaceOf(CartState cart, int step)
    {
        int index = step / 2;
        int cell = cart.Route[index];
        if (roads.IsJunction(cell))
        {
            return cell * PlacesPerCell;
        }

        RoadSides heading = HeadingAt(cart, index);
        RoadSides exit = heading;
        if (index + 1 < cart.Route.Count)
        {
            exit = SideTowards(cell, cart.Route[index + 1]);
        }
        else if (index > 0 && (roads.LinksOf(cell) & ~RoadLinks.Opposite(heading)) is not RoadSides.None and RoadSides on)
        {
            exit = on;
        }

        int file = exit switch
        {
            RoadSides.East => 1,
            RoadSides.South => 2,
            RoadSides.West => 3,
            _ => 0,
        };
        return (cell * PlacesPerCell) + (file * 2) + (step % 2);
    }

    /// <summary>True when a Cart beside the road stands where it should, so that it can drive off.</summary>
    private static bool IsSettled(CartState cart) => SimMath.DistanceSquared(cart.Position, cart.Spot) < 0.0001f;
}

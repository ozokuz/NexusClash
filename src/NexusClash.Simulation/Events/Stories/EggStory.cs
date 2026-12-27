using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Movement;

namespace NexusClash.Simulation.Events.Stories;

/// <summary>
/// The Egg: hauled home it hatches there, and its <paramref name="Child"/> eats <paramref name="Meal"/> in each Weather cycle and sits down in front of Carts until its mother comes. Sold it goes from owner to owner,
/// and the mother after it. Left alone it hatches in its crater.
/// </summary>
/// <param name="Egg">The Unit it is until it hatches.</param>
/// <param name="Hatches">The second step when it was hauled home, when it was sold, and when it was left alone.</param>
/// <param name="Returns">The third for each of these.</param>
/// <param name="FollowSeconds">How often the child looks for another Cart to follow.</param>
/// <param name="MostHungry">In how many cycles it may have gone hungry and still be well.</param>
/// <param name="RoadReach">How near a Cart the child sits down in front of it, in metres.</param>
/// <param name="ShelterReach">How far from the buildings of the town its mother lies round no Storm reaches, in metres.</param>
public sealed record EggStoryRules(
    DefinitionId Id, DefinitionId First, int LeastBetween, int MostBetween, DefinitionId Egg, DefinitionId Child, GoodAmount Meal, EggCards Hatches, EggCards Returns, int FollowSeconds, int MostHungry, float RoadReach, float ShelterReach)
    : StoryRules(Id, First, LeastBetween, MostBetween)
{
    public override IEnumerable<DefinitionId> Later => [.. Hatches.All, .. Returns.All];

    internal override IEnumerable<DefinitionId> Units => [Egg, Child];

    internal override Story Create() => new EggStory(this);

    private protected override bool IsSaneIn(MatchModeRecord mode) => mode.Events?.Open != null && Meal.Amount >= 1 && FollowSeconds >= 1 && MostHungry >= 0 && RoadReach > 0f && ShelterReach >= 0f;
}

/// <summary>One card for each thing that can have been done with the Egg.</summary>
public sealed record EggCards(DefinitionId Hauled, DefinitionId Sold, DefinitionId LeftAlone)
{
    internal IEnumerable<DefinitionId> All => [Hauled, Sold, LeftAlone];
}

/// <summary>What was done with it at first. Whoever goes on from there may still change it to <see cref="LeftAlone"/> by leaving the match.</summary>
internal enum EggFate
{
    Lies = 0,
    Hauled = 1,
    Sold = 2,
    LeftAlone = 3,
}

/// <summary>Where the Egg or its child is, who had it, and how well it is.</summary>
internal sealed class EggStory(EggStoryRules rules) : Story
{
    private int _fate;
    private Vector3 _crater;
    private EntityId _unit;
    private bool _isHatched;
    private bool _isFed;
    private int _hungry;
    private bool _isSheltered;

    public EggFate Fate => (EggFate)_fate;

    /// <summary>Everybody who had it, in that order. The last one has it, unless the Traders do.</summary>
    public List<SideId> Owners { get; } = [];

    /// <summary>Who went near the child in its crater.</summary>
    public List<SideId> Bold { get; } = [];

    public Vector3 Crater => _crater;

    /// <summary>The Unit that is the Egg or its child now; none while the Traders have it.</summary>
    public EntityId Unit => _unit;

    public bool IsHatched => _isHatched;

    /// <summary>True when the last cycle it ate all it wanted.</summary>
    public bool IsFed => _isFed;

    /// <summary>How many cycles it went hungry.</summary>
    public int Hungry => _hungry;

    public GoodAmount Meal => rules.Meal;

    /// <summary>What the mother makes of it when she comes. A dead child is not well.</summary>
    public bool IsWell(IEventHost host) => _isFed && _hungry <= rules.MostHungry && host.PlaceOf(_unit) != null;

    public override SideId? Owner => Fate == EggFate.Hauled || (Fate == EggFate.Sold && !_unit.IsNone) ? Owners[^1] : null;

    /// <summary>It went back to its crater since its owner is out, and its mother, who was on her way already, took it from there.</summary>
    public override bool IsOver => Fate is EggFate.Hauled or EggFate.LeftAlone && _unit.IsNone;

    public override DefinitionId? Next => (Step, Fate) switch
    {
        (1, EggFate.Hauled) => rules.Hatches.Hauled,
        (1, EggFate.Sold) => rules.Hatches.Sold,
        (1, EggFate.LeftAlone) => rules.Hatches.LeftAlone,
        (2, EggFate.Hauled) => rules.Returns.Hauled,
        (2, EggFate.Sold) => rules.Returns.Sold,
        (2, EggFate.LeftAlone) => rules.Returns.LeftAlone,
        _ => null,
    };

    public override void Stage(IEventHost host, DefinitionId next, SideId owner, Vector3 place)
    {
        bool isLast = rules.Returns.All.Contains(next);
        EggCards cards = isLast ? rules.Returns : rules.Hatches;
        Fall(host, place);
        if (next == cards.LeftAlone)
        {
            LeaveAlone();
            Note(rules.First, StoryDeed.EggLeftAlone);
        }
        else if (next == cards.Sold)
        {
            SellTo(host, owner);
            Note(rules.First, StoryDeed.EggSold, owner);
        }
        else
        {
            End(host);
            _unit = host.BringUp(rules.Egg, host.HomeOf(owner) ?? place);
            ComeHome(owner);
            Note(rules.First, StoryDeed.EggHauledHome, owner);
        }

        if (isLast && Fate != EggFate.Sold)
        {
            Hatch(host);
        }

        StageStep(isLast ? 2 : 1);
    }

    /// <summary>It fell from the sky at <paramref name="crater"/>.</summary>
    public void Fall(IEventHost host, Vector3 crater)
    {
        _crater = crater;
        _unit = host.BringUp(rules.Egg, crater);
    }

    public void ComeHome(SideId owner)
    {
        _fate = (int)EggFate.Hauled;
        Owners.Add(owner);
    }

    /// <summary>The Traders took it with them.</summary>
    public void SellTo(IEventHost host, SideId seller)
    {
        _fate = (int)EggFate.Sold;
        Owners.Add(seller);
        host.SendAway(_unit);
        _unit = EntityId.None;
    }

    /// <summary><paramref name="buyer"/> has it from the Traders, at its home.</summary>
    public void BuyBack(IEventHost host, SideId buyer, Vector3 home)
    {
        Owners.Remove(buyer);
        Owners.Add(buyer);
        _unit = host.BringUp(rules.Egg, home);
    }

    public void LeaveAlone() => _fate = (int)EggFate.LeftAlone;

    /// <summary>The shell breaks where the Egg is.</summary>
    public void Hatch(IEventHost host)
    {
        // One that somebody broke hatches where it fell all the same: it was only a shell.
        Vector3 place = host.PlaceOf(_unit) ?? _crater;
        host.SendAway(_unit);
        _unit = host.BringUp(rules.Child, place);
        (_isHatched, _isFed) = (true, true);
    }

    /// <summary>Its mother lies round the town of whoever has it, until <see cref="End"/>.</summary>
    public void Shelter() => _isSheltered = true;

    public override (SideId Owner, float Reach)? Sheltered => _isSheltered && Owner is SideId owner ? (owner, rules.ShelterReach) : null;

    public override (EntityId Unit, int Hungry) Seen => (_unit, _hungry);

    /// <summary>It lives with <paramref name="owner"/> from now on, who had more to eat for it.</summary>
    public void FollowTo(IEventHost host, SideId owner)
    {
        Owners.Add(owner);
        if (host.HomeOf(owner) is Vector3 home)
        {
            host.Direct(_unit, NeutralGoal.Stand(host.OpenPlaceNear(home)));
        }
    }

    /// <summary>Its mother has it, or it is over in another way.</summary>
    public void End(IEventHost host)
    {
        host.SendAway(_unit);
        (_unit, _isSheltered) = (EntityId.None, false);
    }

    public override void Tick(IEventHost host)
    {
        if (!_isHatched || Fate != EggFate.Hauled || host.Tick % (rules.FollowSeconds * TickRate.TicksPerSecond) != 0 || host.PlaceOf(_unit) is not Vector3 place)
        {
            return;
        }

        // It sits down before the next Cart, and once it has held one up for a while it goes home for a moment: so nobody waits for good.
        Vector3? cart = host.CartOnRoadNear(Owners[^1], place);
        Vector3? next = cart is Vector3 there && !IsInWay(place, there) ? there : host.HomeOf(Owners[^1]) is Vector3 home ? host.OpenPlaceNear(home) : null;
        if (next is Vector3 goal)
        {
            host.Direct(_unit, NeutralGoal.Stand(goal));
        }
    }

    public override void EndCycle(IEventHost host)
    {
        if (!_isHatched || Fate != EggFate.Hauled)
        {
            return;
        }

        _isFed = host.TakeGoods(Owners[^1], rules.Meal.Good, rules.Meal.Amount) >= rules.Meal.Amount;
        _hungry += _isFed ? 0 : 1;
    }

    public override void Leave(IEventHost host, SideId side)
    {
        SideId? owner = Owner;
        Owners.RemoveAll(each => each == side);
        if (Fate is not (EggFate.Hauled or EggFate.Sold) || Next == null || (owner != side && Owners.Count > 0))
        {
            return;
        }

        // It goes back to where it fell, and the story on as if nobody had touched it.
        _fate = (int)EggFate.LeftAlone;
        Note(rules.First, StoryDeed.WentBackAlone);
        if (host.PlaceOf(_unit) == null)
        {
            _unit = host.BringUp(_isHatched ? rules.Child : rules.Egg, _crater);
        }
        else
        {
            host.Direct(_unit, NeutralGoal.Stand(_crater));
        }
    }

    public override (Vector3 Place, float Reach)? BlocksRoad(IEventHost host) => _isHatched && Fate == EggFate.Hauled && host.PlaceOf(_unit) is Vector3 place ? (place, rules.RoadReach) : null;

    /// <summary>True when a Cart at <paramref name="cart"/> can't get past the child at <paramref name="child"/>.</summary>
    private bool IsInWay(Vector3 child, Vector3 cart) => UnitMover.FlatDistance(child, cart) <= rules.RoadReach;

    protected override void WalkMore(IStateWalker walker)
    {
        walker.Walk(ref _fate);
        walker.Walk(ref _crater);
        walker.Walk(ref _unit);
        walker.Walk(ref _isHatched);
        walker.Walk(ref _isFed);
        walker.Walk(ref _hungry);
        walker.Walk(ref _isSheltered);
        WalkSides(walker, Owners);
        WalkSides(walker, Bold);
    }
}

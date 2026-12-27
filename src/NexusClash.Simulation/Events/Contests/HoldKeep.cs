using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Weather;

namespace NexusClash.Simulation.Events.Contests;

/// <summary>
/// A roof for <paramref name="Places"/> people within <paramref name="Radius"/> metres: the first that come have a dry place there as long as they stay, and the Storm harms everybody else as anywhere. A Team that has somebody
/// inside when the Storm breaks, and nobody else beside it when the Storm is over, holds the keep: <paramref name="HoldRenown"/> for each of its Sides that were there at both times, and a <paramref name="Toll"/> on the ground
/// every <paramref name="TollSeconds"/> until the next Storm. In an empty keep <paramref name="Bandits"/> of <paramref name="Bandit"/> move in. They take <paramref name="Crate"/> of its load from every Cart that comes within
/// <paramref name="RobRadius"/>, and when they are dead, all of it lies there.
/// </summary>
/// <param name="BanditReach">How far from the keep bandits go for people, in metres.</param>
/// <param name="BanditChase">How far they follow them, in metres.</param>
public sealed record HoldKeep(float Radius, int Places, int HoldRenown, GoodAmounts Toll, int TollSeconds, DefinitionId Bandit, int Bandits, float RobRadius, int Crate, float BanditReach, float BanditChase) : ContestRules
{
    internal override IEnumerable<DefinitionId> Walkers => [Bandit];

    internal override IEnumerable<GoodAmount> Goods => Toll;

    internal override Contest Create() => new HoldKeepContest(this);

    internal override ContestRules WithPrize(int perMille) => this with { HoldRenown = Prize.Of(HoldRenown, perMille), Toll = Prize.Of(Toll, perMille) };

    internal override void RequireSane(string owner, MatchModeRecord mode) => Require(
        mode is { Events.Open: not null, Weather: not null } && Radius > 0f && Places >= 1 && HoldRenown >= 0 && TollSeconds >= 1 && Bandits >= 0 && RobRadius > 0f && Crate >= 1 && BanditReach >= 0f && BanditChase >= BanditReach, owner);
}

/// <summary>How far a <see cref="HoldKeep"/> is.</summary>
public enum KeepPhase
{
    Omen = 0,

    /// <summary>The last one in which it counts who is inside.</summary>
    Storm = 1,

    /// <summary>Somebody was in it alone when the sky cleared.</summary>
    Held = 2,

    /// <summary>Nobody was, and bandits moved in.</summary>
    Robbers = 3,

    Empty = 4,
}

/// <summary>Its one part is the keep: how many are inside and the most, and whose alone they are. A Side's score is how many it has inside, and what it said, that it was there when the Storm broke. With bandits in it the count is what they took.</summary>
internal sealed class HoldKeepContest(HoldKeep rules) : FieldContest
{
    private const int Omen = (int)KeepPhase.Omen;

    /// <summary>The last phase in which it counts who is inside.</summary>
    public const int Storm = (int)KeepPhase.Storm;

    private const int Held = (int)KeepPhase.Held;
    private const int Robbers = (int)KeepPhase.Robbers;
    private const int Empty = (int)KeepPhase.Empty;
    private const int WasThere = 1;

    private readonly List<EntityId> _inside = [];
    private readonly List<EntityId> _bandits = [];

    /// <summary>The Carts that paid already and are still near.</summary>
    private readonly List<EntityId> _paid = [];
    private readonly List<GoodAmount> _loot = [];
    private bool _hasCleared;

    public override bool IsDecided => Phase == Empty;

    private Vector3 Place => Parts[0].Place;

    public override void Open(IEventHost host) => Parts.Add(new FieldPart(host.Places[0], Most: rules.Places));

    public override void Tick(IEventHost host)
    {
        switch (Phase)
        {
            case Omen:
            case Storm:
                LetIn(host);
                if (Phase == Omen && host.Sky == WeatherPhase.Storm)
                {
                    Begin(host, Storm);
                    foreach (FieldSide side in Sides.Where(side => side.Score > 0).ToArray())
                    {
                        Set(side with { Said = WasThere });
                    }
                }

                break;
            case Held:
                CollectToll(host);
                break;
            case Robbers:
                Rob(host);
                break;
        }
    }

    private void LetIn(IEventHost host)
    {
        IReadOnlyList<PersonNear> near = host.PeopleNear(Place, rules.Radius);
        _inside.RemoveAll(unit => !near.Any(person => person.Unit == unit));
        _inside.AddRange(near.Select(person => person.Unit).Where(unit => !_inside.Contains(unit)).Take(rules.Places - _inside.Count).ToArray());
        host.KeepDry(_inside);
        SideId[] sides = [.. near.Where(person => _inside.Contains(person.Unit)).Select(person => person.Side)];
        foreach (SideId side in host.Sides)
        {
            int count = sides.Count(each => each == side);
            if (Of(side).Score != count)
            {
                Set(Of(side) with { Score = count });
            }
        }

        bool isOneTeam = sides.Select(host.TeamOf).Distinct().Count() == 1;
        Parts[0] = Parts[0] with { Count = _inside.Count, Side = isOneTeam ? sides.GroupBy(side => side).OrderByDescending(side => side.Count()).ThenBy(side => side.Key).First().Key : null };
    }

    /// <summary>The sky clears.</summary>
    public override void Close(IEventHost host)
    {
        host.KeepDry([]);
        if (_inside.Count == 0)
        {
            MoveIn(host);
            return;
        }

        FieldSide[] holders = Parts[0].Side == null ? [] : [.. Sides.Where(side => side is { Score: > 0, Said: WasThere })];
        Begin(host, holders.Length > 0 ? Held : Empty, rules.TollSeconds);
        foreach (FieldSide holder in holders)
        {
            Honour(host, holder.Side, rules.HoldRenown);
        }
    }

    private void CollectToll(IEventHost host)
    {
        if (IsOver(host))
        {
            Begin(host, Empty);
        }
        else if (IsPhaseOver(host))
        {
            host.Lay(rules.Toll, Place);
            Begin(host, Held, rules.TollSeconds);
        }
    }

    /// <summary>True once the next Storm breaks: the one in which this is asked first is still that of the event.</summary>
    private bool IsOver(IEventHost host)
    {
        _hasCleared |= host.Sky != WeatherPhase.Storm;
        return _hasCleared && host.Sky == WeatherPhase.Storm;
    }

    private void MoveIn(IEventHost host)
    {
        Begin(host, rules.Bandits > 0 ? Robbers : Empty);
        Parts[0] = Parts[0] with { Count = 0, Most = 0, Side = null };
        for (int i = 0; i < rules.Bandits; i++)
        {
            float turn = (float)(i * 2f * SimMath.Pi / rules.Bandits);
            Vector3 post = Place + (SimMath.Direction(turn) * (rules.Radius * 0.6f));
            _bandits.Add(host.SendOut(rules.Bandit, post));
            host.Direct(_bandits[^1], NeutralGoal.Guard(rules.BanditReach, rules.BanditChase, post));
        }
    }

    private void Rob(IEventHost host)
    {
        _bandits.RemoveAll(bandit => host.PlaceOf(bandit) == null);
        if (_bandits.Count == 0 || IsOver(host))
        {
            if (_bandits.Count == 0 && _loot.Count > 0)
            {
                host.Lay(GoodAmounts.Create([.. _loot]), Place);
            }

            Begin(host, Empty);
            return;
        }

        IReadOnlyList<EntityId> carts = host.LoadedCartsNear(Place, rules.RobRadius);
        _paid.RemoveAll(cart => !carts.Contains(cart));
        foreach (EntityId cart in carts.Where(cart => !_paid.Contains(cart)))
        {
            _paid.Add(cart);
            if (host.RobCart(cart, rules.Crate) is GoodAmount taken)
            {
                int known = _loot.FindIndex(each => each.Good == taken.Good);
                if (known >= 0)
                {
                    _loot[known] = taken with { Amount = _loot[known].Amount + taken.Amount };
                }
                else
                {
                    _loot.Add(taken);
                }

                Parts[0] = Parts[0] with { Count = Parts[0].Count + taken.Amount };
            }
        }
    }

    protected override void WalkMore(IStateWalker walker)
    {
        WalkIds(walker, _inside);
        WalkIds(walker, _bandits);
        WalkIds(walker, _paid);
        Match.WalkList<GoodAmount>(walker, _loot, each =>
        {
            DefinitionId good = each.Good;
            int amount = each.Amount;
            walker.Walk(ref good);
            walker.Walk(ref amount);
            return new GoodAmount(good, amount);
        });
        walker.Walk(ref _hasCleared);
    }
}

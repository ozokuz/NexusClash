using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Movement;

namespace NexusClash.Simulation.Events.Contests;

/// <summary>
/// An old dam with <paramref name="Cracks"/> cracks, <paramref name="Apart"/> metres from one another. Each takes <paramref name="Amount"/> of <paramref name="Good"/>, and is the work of the Team that began it: one Team mends only one.
/// When all are mended everybody who gave at least <paramref name="LeastHelp"/> gets <paramref name="MendRenown"/>, and the lake becomes a Deposit of <paramref name="Lake"/>. Otherwise the water comes at the Close: along its
/// way, <paramref name="FloodRadius"/> metres to both sides, it washes away roads and what lies there, spoils the fields and damages buildings by <paramref name="Damage"/> without felling any. For
/// <paramref name="MudSeconds"/> people there go at <paramref name="MudFactor"/> of their pace. Then the valley has <paramref name="FreshCount"/> new Deposits of <paramref name="Fresh"/>.
/// </summary>
public sealed record MendDam(
    int Cracks, float Apart, DefinitionId Good, int Amount, int PerTrip, int LeastHelp, int MendRenown, DefinitionId Lake, float FloodRadius, int Damage, int MudSeconds, float MudFactor, DefinitionId Fresh, int FreshCount) : ContestRules
{
    internal override IEnumerable<GoodAmount> Goods => [new(Lake, 1), new(Fresh, 1)];

    internal override bool CanBeMet(IReadOnlySet<DefinitionId> goods) => goods.Contains(Good);

    public override bool AsksForHelp => true;

    internal override (ValueList<DefinitionId> Goods, int PerTrip) Helps => ([Good], PerTrip);

    internal override Contest Create() => new MendDamContest(this);

    internal override ContestRules WithPrize(int perMille) => this with { MendRenown = Prize.Of(MendRenown, perMille) };

    internal override void RequireSane(string owner, MatchModeRecord mode) => Require(
        mode.Events?.Open != null && Cracks >= 2 && Apart > 0f && Amount >= 1 && PerTrip >= 1 && LeastHelp >= 1 && MendRenown >= 0 && FloodRadius > 0f && Damage >= 0 && MudSeconds >= 1 && MudFactor is > 0f and <= 1f && FreshCount >= 0, owner);
}

/// <summary>How the dam of a <see cref="MendDam"/> is.</summary>
public enum DamPhase
{
    /// <summary>It still can be mended.</summary>
    Leaks = 0,

    Holds = 1,

    /// <summary>The water is in the valley.</summary>
    Flooded = 2,

    Dry = 3,
}

/// <summary>Its parts are the cracks: state 1 for one that is mended.</summary>
internal sealed class MendDamContest(MendDam rules) : FieldContest, ITakesDeliveries, IAsksForHelp
{
    private const int Leaks = (int)DamPhase.Leaks;
    private const int Holds = (int)DamPhase.Holds;
    private const int Flooded = (int)DamPhase.Flooded;
    private const int Dry = (int)DamPhase.Dry;
    private const int Mended = 1;

    /// <summary>How far apart the points are at which the water does what it does, in metres. How fine the flood is reckoned, and no tuning.</summary>
    private const float FloodStep = 3f;

    public override bool IsDecided => Phase is Holds or Dry;

    public override bool GoesOn => Phase == Flooded;

    public bool NeedsHelp => Phase == Leaks;

    public int PerTrip => rules.PerTrip;

    public override void Open(IEventHost host)
    {
        Vector3 middle = host.Places[0];
        IReadOnlyList<Vector3> across = host.WayAcross(middle);
        Way.AddRange([middle, .. across.Skip(across.Count / 2 + 1)]);
        Vector3 along = Way.Count > 1 ? Vector3.Normalize((Way[1] - middle) with { Y = 0f }) : Vector3.UnitX;
        Vector3 beside = new(-along.Z, 0f, along.X);
        for (int i = 0; i < rules.Cracks; i++)
        {
            Parts.Add(new FieldPart(host.OnGround(middle + (beside * (rules.Apart * (i - ((rules.Cracks - 1) * 0.5f))))), Good: rules.Good, Most: rules.Amount));
        }
    }

    public bool Wants(IEventHost host, DefinitionId good) => Phase == Leaks && good == rules.Good;

    public int RoomFor(IEventHost host, SideId side, DefinitionId good) => CrackOf(host, side) is >= 0 and int at ? rules.Amount - Parts[at].Count : 0;

    /// <summary>The crack of <paramref name="side"/>'s Team, or the first that nobody began; negative without one.</summary>
    private int CrackOf(IEventHost host, SideId side)
    {
        int own = Parts.FindIndex(part => part.Side is SideId other && host.TeamOf(other) == host.TeamOf(side));
        return own >= 0 ? own : Parts.FindIndex(part => part.Side == null);
    }

    public void Take(IEventHost host, SideId side, DefinitionId good, int amount)
    {
        int at = CrackOf(host, side);
        int count = Parts[at].Count + amount;
        Parts[at] = Parts[at] with { Side = Parts[at].Side ?? side, Count = count, State = count >= rules.Amount ? Mended : 0 };
        Score(side, amount);
    }

    /// <summary>A crack that a Side which is out began is there for anybody, with what is in it, unless a partner goes on.</summary>
    public override void Leave(IEventHost host, SideId side)
    {
        for (int i = 0; i < Parts.Count; i++)
        {
            if (host.IsOut(side) && Parts[i].Side == side && Parts[i].State != Mended)
            {
                SideId? partner = Sides.Where(each => each.Side != side && each.Score > 0 && !host.IsOut(each.Side) && host.TeamOf(each.Side) == host.TeamOf(side)).Select(each => (SideId?)each.Side).FirstOrDefault();
                Parts[i] = Parts[i] with { Side = partner };
            }
        }
    }

    public override void Tick(IEventHost host)
    {
        if (Phase == Leaks && Parts.TrueForAll(part => part.State == Mended))
        {
            Begin(host, Holds);
            host.PutDeposit(rules.Lake, Parts[0].Place);
            foreach (FieldSide side in Sides.Where(side => side.Score >= rules.LeastHelp).ToArray())
            {
                Honour(host, side.Side, rules.MendRenown);
            }
        }
        else if (Phase == Flooded)
        {
            if (IsPhaseOver(host))
            {
                Begin(host, Dry);
                for (int i = 0; i < rules.FreshCount; i++)
                {
                    host.PutDeposit(rules.Fresh, PointAt((i + 1f) / (rules.FreshCount + 1)));
                }
            }
            else if (host.Tick % TickRate.TicksPerSecond == 0)
            {
                host.SlowPeople(Way, rules.FloodRadius, rules.MudFactor, 1.5f);
            }
        }
    }

    /// <summary>The water waits for nobody.</summary>
    public override void Close(IEventHost host)
    {
        if (Phase != Leaks)
        {
            return;
        }

        Begin(host, Flooded, rules.MudSeconds);
        List<Vector3> wet = [];
        for (int i = 0; i + 1 < Way.Count; i++)
        {
            int steps = SimMath.Max(1, (int)(UnitMover.FlatDistance(Way[i], Way[i + 1]) / FloodStep));
            wet.AddRange(Enumerable.Range(1, steps).Select(step => Vector3.Lerp(Way[i], Way[i + 1], (float)step / steps)));
        }

        host.Flood(wet, rules.FloodRadius, rules.Damage, rules.MudSeconds);
    }

    private Vector3 PointAt(float share)
    {
        float way = share * Way.Zip(Way.Skip(1), UnitMover.FlatDistance).Sum();
        for (int i = 0; i + 1 < Way.Count; i++)
        {
            float leg = UnitMover.FlatDistance(Way[i], Way[i + 1]);
            if (way <= leg && leg > 0f)
            {
                return Vector3.Lerp(Way[i], Way[i + 1], way / leg);
            }

            way -= leg;
        }

        return Way[^1];
    }

    protected override void WalkMore(IStateWalker walker)
    {
    }
}

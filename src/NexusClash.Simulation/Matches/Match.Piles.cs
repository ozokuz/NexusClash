using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Units;

namespace NexusClash.Simulation.Matches;

/// <summary>
/// Piles: Goods that lie on the ground for a while. Every wreck near a Side whose Faction has a
/// <see cref="WreckageRecord"/> leaves one where it stood, at the tick's removal point; near is measured to
/// what still stands then, and the wreck itself counts when it is that Side's own. A Hero leaves nothing,
/// and neither does a building its owner takes down.
/// </summary>
public sealed partial class Match
{
    private readonly List<GroundPile> _piles = new();

    /// <summary>Everything lying on the ground, in entity-id order.</summary>
    public IReadOnlyList<GroundPile> Piles => _piles;

    /// <summary>Puts a Pile of <paramref name="good"/> on the ground at <paramref name="position"/> (staging and tests).</summary>
    public EntityId AddPile(DefinitionId good, Vector3 position, int amount, float seconds)
    {
        GroundPile pile = new(AllocateId(), Definitions.GetGood(good).Id, position with { Y = GroundHeightAt(position) }, SimMath.Max(1, amount), seconds);
        _piles.Add(pile);
        _stores?.Note(GoodsFlow.Deposited, [new GoodAmount(pile.Good, pile.Amount)]);
        return pile.Id;
    }

    public bool TryGetPile(EntityId id, [System.Diagnostics.CodeAnalysis.NotNullWhen(true)] out GroundPile? pile)
    {
        pile = _piles.Find(candidate => candidate.Id == id);
        return pile != null;
    }

    private void LeaveWreckOf(UnitState unit)
    {
        if (unit.Hero == null)
        {
            LeaveWreck(unit.Side, unit.Position, rule => SimMath.Max(rule.UnitMinimum, ShareOf(CostOf(unit), rule.UnitShare)));
        }
    }

    private void LeaveWreckOf(BuildingState building)
    {
        if (!building.IsDemolished)
        {
            DropBeam(building);
            GoodAmounts cost = Definitions.GetBuilding(building.Definition).Cost;
            TryGetOwnHeroNear(building, out _, out RicherWrecks? richer, static effect => effect.Radius);
            LeaveWreck(building.Side, building.Position, rule =>
                (int)SimMath.Floor(ShareOf(cost, rule.BuildingShare * building.ConstructionProgress) * (richer?.Good == rule.Good ? richer.Factor : 1f)));
        }
    }

    /// <summary>One Pile of each Good the rules of the Sides near <paramref name="at"/> name.</summary>
    private void LeaveWreck(SideId owner, Vector3 at, System.Func<WreckageRecord, int> amountUnder)
    {
        HashSet<DefinitionId> left = [];
        for (int i = 0; i < _sides.Count; i++)
        {
            if (Factions[i].Wreckage is WreckageRecord rule && !left.Contains(rule.Good) && (_sides[i] == owner || StandsNear(_sides[i], at, rule.Range)))
            {
                left.Add(rule.Good);
                DropPile(rule.Good, at, amountUnder(rule), rule.Seconds);
            }
        }
    }

    /// <summary>Puts <paramref name="amount"/> of <paramref name="good"/> on the ground: into the fresh Pile at that very spot (those killed in a building with it), or as a new one.</summary>
    private void DropPile(DefinitionId good, Vector3 at, int amount, float seconds)
    {
        if (amount <= 0)
        {
            return;
        }

        _stores?.Note(GoodsFlow.Deposited, [new GoodAmount(good, amount)]);
        if (_piles.Find(pile => pile.Good == good && pile.Position == at && pile.SecondsLeft >= seconds) is GroundPile fresh)
        {
            fresh.Add(amount);
        }
        else
        {
            _piles.Add(new GroundPile(AllocateId(), good, at, amount, seconds));
        }
    }

    private bool StandsNear(SideId side, Vector3 at, float range) =>
        _units.Any(unit => unit.Side == side && unit.IsAlive && UnitEdgeDistance(unit, at) <= range)
        || _buildings.Any(building => building.Side == side && building.IsAlive && DistanceToEdge(building, at) <= range);

    /// <summary>What <paramref name="unit"/> cost: to build, or the Retrain its Side's Faction offers to become one. With a job for a while, what it goes back to counts.</summary>
    private GoodAmounts CostOf(UnitState unit)
    {
        DefinitionId job = unit.Muster?.From ?? unit.Definition;
        GoodAmounts built = Definitions.GetUnit(job).BuildCost;
        if (built.Count > 0 || unit.Side == SideId.Neutral)
        {
            return built;
        }

        FactionRecord faction = FactionOf(unit.Side);
        foreach (DefinitionId building in faction.Buildings.Prepend(faction.Hq))
        {
            foreach (RetrainRecord change in Definitions.GetBuilding(building).Retrains)
            {
                if (change.To == job)
                {
                    return change.Cost;
                }
            }
        }

        return [];
    }

    /// <summary><paramref name="share"/> of all the Goods in <paramref name="cost"/> together, rounded down.</summary>
    private static int ShareOf(GoodAmounts cost, float share)
    {
        int total = 0;
        foreach (GoodAmount amount in cost)
        {
            total += amount.Amount;
        }

        // Ignores float noise just below a whole number.
        return (int)SimMath.Floor((total * (double)share) + 1e-4);
    }

    private void TickPiles()
    {
        RollPiles();
        foreach (GroundPile pile in _piles)
        {
            pile.Tick(TickRate.TickSeconds);
            if (pile.IsGone && pile.Amount > 0)
            {
                _stores?.Note(GoodsFlow.LostOnGround, [new GoodAmount(pile.Good, pile.Amount)]);
            }
        }

        _piles.RemoveAll(static pile => pile.IsGone);
    }

    private void WalkPiles(IStateWalker walker)
    {
        int count = _piles.Count;
        walker.Walk(ref count);
        if (walker.IsReading)
        {
            _piles.Clear();
            for (int i = 0; i < count; i++)
            {
                _piles.Add(new GroundPile());
            }
        }

        foreach (GroundPile pile in _piles)
        {
            pile.Walk(walker);
        }
    }
}

using System.Collections.Generic;
using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Movement;
using NexusClash.Simulation.Units;

namespace NexusClash.Simulation.Matches;

/// <summary>
/// Crates: what a destroyed building or Cart, a building taken down or a dead carrier held, on the ground as Piles that anyone may take. Only
/// in a Match mode with <see cref="LogisticsKind.LocalStores"/>, where a Unit takes a Pile by the armful, whatever Good it is. Haulers take
/// those in the circle of their Depot by themselves; everybody else needs an Order.
/// </summary>
public sealed partial class Match
{
    /// <summary>The golden angle, which spreads any number of crates evenly.</summary>
    private const float CrateTurn = 2.39996f;

    /// <summary>How far before an HQ presents lie, in metres: clear of its footprint, so no tuning.</summary>
    private const float BeforeHq = 5f;

    /// <summary>How far a crate lies from the next one, in metres.</summary>
    private const float CrateSpacing = 0.7f;

    /// <summary>Those who took hold of Goods this tick and get them once every Side has had its turn (<see cref="HandOutTakings"/>). Empty between ticks.</summary>
    private readonly List<UnitState> _takers = [];

    /// <summary>Drops <paramref name="share"/> of each of <paramref name="goods"/> on the ground round <paramref name="at"/>; the rest is lost as <paramref name="rest"/> says.</summary>
    private void Spill(GoodAmounts goods, Vector3 at, float share = 1f, GoodsFlow rest = GoodsFlow.LostOnGround)
    {
        if (_stores is not LocalStores stores)
        {
            return;
        }

        int dropped = 0;
        foreach (GoodAmount held in goods)
        {
            int left = (int)SimMath.Floor((held.Amount * (double)share) + 0.5);
            stores.Note(rest, [new GoodAmount(held.Good, held.Amount - left)]);
            if (left > 0)
            {
                float away = CrateSpacing * SimMath.Sqrt(dropped);
                Vector3 spot = at + new Vector3(away * (float)SimMath.Cos(dropped * CrateTurn), 0f, away * (float)SimMath.Sin(dropped * CrateTurn));
                _piles.Add(new GroundPile(AllocateId(), held.Good, spot with { Y = GroundHeightAt(spot) }, left, stores.Rules.CrateSeconds));
                dropped++;
            }
        }
    }

    /// <summary>True when Workers can take <paramref name="good"/> off the ground: any Good where Goods lie in stores, else only what they gather.</summary>
    private bool CanTakePile(GatheringRecord record, DefinitionId good) => _stores != null || record.Gathers(good) || ComesHere(good);

    /// <summary>How much one pair of hands takes from a Pile.</summary>
    private int PileLoadOf(GatheringRecord record) => _stores is LocalStores stores ? stores.Rules.HandLoad : SimMath.Max(1, record.CarryCapacity);

    /// <summary>The crates in the circle of <paramref name="circle"/> that its Side sees and its haulers find a way to, in entity-id order.</summary>
    private List<GroundPile> CratesIn(LocalStores stores, LocalStores.Circle circle)
    {
        List<GroundPile> crates = [];
        foreach (GroundPile pile in _piles)
        {
            if (!pile.IsGone && !circle.Depot.IsOutOfReach(pile.Id, _tick) && UnitMover.FlatDistance(pile.Position, circle.Depot.Position) <= stores.Rules.DepotReach
                && Fog.IsVisible(circle.Depot.Side, pile.Position) && stores.DepotServing(circle.Depot.Side, pile.Position) == circle.Depot)
            {
                crates.Add(pile);
            }
        }

        return crates;
    }

    /// <summary><paramref name="hauler"/> found no way to <paramref name="crate"/>: haulers of <paramref name="depot"/> leave it alone for a while, unless the hauler itself is shut in.</summary>
    private void NoteNoWayToCrate(LocalStores stores, UnitState hauler, BuildingStores depot, EntityId crate)
    {
        if (TryPlanWalkTo(hauler, _buildingsById[depot.Building], out _, out _))
        {
            depot.NoteOutOfReach(crate, _tick + (long)(stores.Rules.UnreachableSeconds * TickRate.TicksPerSecond), _tick);
        }
    }

    /// <summary>Plans the way of <paramref name="unit"/> to within reach of <paramref name="pile"/>; false when there is none.</summary>
    private bool TryPlanWalkTo(UnitState unit, GroundPile pile, out Vector3 point, out Vector3[]? path)
    {
        point = unit.Position;
        path = null;
        return IsWithinReach(unit, pile.Position, InteractionReachOf(unit))
            || TryFindInteractionPoint(unit, pile.Position, Vector2.Zero, InteractionReachOf(unit), out point, out path);
    }

    /// <summary>One tick of a hauler on its way to a crate. When that is gone or holds less than was promised, it makes do with what there is.</summary>
    private void TickFetchingCrate(LocalStores stores, UnitState hauler, Haul haul)
    {
        if (hauler.Gathering is not GatheringState hands)
        {
            return;
        }

        if (!TryGetPile(haul.From, out GroundPile? pile) || pile.IsGone)
        {
            stores.Cancel(hauler.Id);
            CarryOn(stores, hauler);
            return;
        }

        if (!IsWithinReach(hauler, pile.Position, InteractionReachOf(hauler)))
        {
            if (hauler.Mover.IsMoving || hauler.RepathCooldown > 0f)
            {
                return;
            }

            hauler.RepathCooldown = Definitions.Rules.WorkerRepathSeconds;
            if (TryPlanWalkTo(hauler, pile, out Vector3 point, out Vector3[]? path))
            {
                WalkPlanned(hauler, point, path);
            }
            else
            {
                EndCarrying(stores, hauler);
            }

            return;
        }

        hauler.Mover.Stop(this);
        if (!FinishHandling(hauler, hands))
        {
            return;
        }

        int amount = SimMath.Min(haul.Amount, pile.Amount);
        pile.Take(amount);
        stores.PickUpCrate(hauler.Id, amount);
        hands.CargoType = haul.Good;
        hands.CargoAmount = amount;
        NoteLoadTaken(hauler);
        hands.Phase = GatheringPhase.BringingGoods;
        hauler.RepathCooldown = 0f;
    }

    /// <summary>
    /// Gives those who took hold of Goods this tick what there is, in entity-id order. That is after every Side's haulers took what they were
    /// promised, so in one tick a hauler comes before a raider and before whoever has an Order for the same crate, whatever their Seats.
    /// </summary>
    private void HandOutTakings()
    {
        _takers.Sort(static (a, b) => a.Id.CompareTo(b.Id));
        foreach (UnitState unit in _takers)
        {
            if (!unit.IsAlive)
            {
                continue;
            }

            if (unit.Stealing is { Phase: StealingPhase.Robbing } theft)
            {
                TakeAsRaider(unit, theft);
            }
            else if (unit.Gathering is { Phase: GatheringPhase.Gathering } job && Definitions.GetUnit(unit.Definition).Gathering is GatheringRecord record && TryGetPile(job.Pile, out GroundPile? pile) && !pile.IsGone)
            {
                int amount = SimMath.Min(PileLoadOf(record) - job.CargoAmount, pile.Amount);
                pile.Take(amount);
                job.CargoType = pile.Good;
                job.CargoAmount += amount;
            }
        }

        _takers.Clear();
    }
}

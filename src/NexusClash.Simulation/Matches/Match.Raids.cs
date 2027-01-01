using System.Diagnostics.CodeAnalysis;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Carts;
using NexusClash.Simulation.Combat;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Movement;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Peoples;
using NexusClash.Simulation.Units;

namespace NexusClash.Simulation.Matches;

/// <summary>
/// Raids: stealing in a Match mode with <see cref="LogisticsKind.LocalStores"/>, where every fighter can. A raider takes an armful from the
/// trays or the Depot of an enemy building it knows, from an enemy Cart it sees or from a crate, and brings it to the nearest Depot of its
/// Side by itself, slower than it came. It goes once; Units that steal in every mode go back for more. The Goods are counted all the way:
/// in the raider's hands, and as a crate when it dies.
/// </summary>
public sealed partial class Match
{
    /// <summary>How near a raider has to be to a Cart to hold it up, in metres.</summary>
    private float CartRobReach => Mode.Stores?.RobReach ?? 0f;

    /// <summary>
    /// How much of its pace <paramref name="unit"/> has left with what it carries. Whatever else is to slow a loaded Unit down belongs here.
    /// </summary>
    private float LoadFactorOf(UnitState unit) =>
        CarryPaceOf(unit) * BurdenPaceOf(unit) * (unit.Stolen == null ? 1f : Definitions.GetUnit(unit.Definition).Stealing?.LoadedSpeed ?? 1f);

    /// <summary>
    /// Why nobody can raid <paramref name="target"/>: a Cart has to be in sight, but a building only known. One out of sight may be gone
    /// or empty by now, which the raiders find out when they get there and not the Order.
    /// </summary>
    private OrderRejection ValidateRaidTarget(SideId issuer, EntityId target)
    {
        if (IsAtPeace(target) && Fog.HasDiscovered(issuer, target))
        {
            return OrderRejection.InFreePort;
        }

        if (_fleet?.Find(target) is CartState cart)
        {
            return AreAllies(cart.Side, issuer) ? OrderRejection.FriendlyTarget
                : !Fog.IsVisibleTo(issuer, target) ? OrderRejection.TargetNotVisible
                : IsShelteredAt(cart.Position) ? OrderRejection.KeptApartThere
                : cart.Load == null ? OrderRejection.NothingToSteal
                : OrderRejection.None;
        }

        if (!Fog.HasDiscovered(issuer, target))
        {
            return OrderRejection.TargetNotVisible;
        }

        if (!_buildingsById.TryGetValue(target, out BuildingState? building) || !building.IsAlive || !Fog.IsVisibleTo(issuer, target))
        {
            return OrderRejection.None;
        }

        return AreAllies(building.Side, issuer) ? OrderRejection.FriendlyTarget
            : building.IsUnderConstruction ? OrderRejection.NotOperational
            : _stores?.At(target) == null ? OrderRejection.NothingToSteal
            : OrderRejection.None;
    }

    /// <summary>Sends <paramref name="unit"/> to take an armful at <paramref name="target"/>: a building, a Cart or a crate. One that carries something brings that home first.</summary>
    private OrderRejection StartRaid(UnitState unit, EntityId target)
    {
        if (unit.Stealing is not StealingState theft)
        {
            return OrderRejection.CannotSteal;
        }

        Vector3 point = unit.Position;
        Vector3[]? path = null;
        bool isReachable;
        if (TryGetPile(target, out GroundPile? pile))
        {
            isReachable = TryPlanWalkTo(unit, pile, out point, out path);
        }
        else if (_fleet?.Find(target) is CartState cart)
        {
            isReachable = TryPlanWalkToCart(unit, cart, out point, out path);
        }
        else if (_buildingsById.TryGetValue(target, out BuildingState? building) && building.IsAlive)
        {
            isReachable = TryPlanWalkTo(unit, building, out point, out path);
        }
        else
        {
            // It is only remembered: they go and look.
            isReachable = Fog.TeamOf(unit.Side).TryGetRememberedBuilding(target, out Fog.RememberedBuilding memory)
                && TryFindInteractionPoint(unit, memory.Position, memory.Footprint, InteractionReachOf(unit), out point, out path);
        }

        if (!isReachable)
        {
            return OrderRejection.TargetUnreachable;
        }

        ClearOrders(unit);
        theft.Building = target;
        if (unit.Stolen != null)
        {
            CarryHome(unit, theft);
            return OrderRejection.None;
        }

        theft.Phase = StealingPhase.MovingToBuilding;
        WalkPlanned(unit, point, path);
        return OrderRejection.None;
    }

    /// <summary>One tick of a raider that has nothing in its hands yet.</summary>
    private void TickRaid(UnitState unit, StealingState theft)
    {
        if (!TryFindRaided(unit, theft.Building, out bool isThere, out bool isInReach) || (isInReach && isThere && IsRobberyKeptByPort(unit, theft.Building)))
        {
            EndStealing(unit, theft);
            return;
        }

        if (!isThere)
        {
            // Out of sight: on to where it was last seen.
            if (!unit.Mover.IsMoving)
            {
                EndStealing(unit, theft);
            }

            return;
        }

        if (!isInReach)
        {
            if (theft.Phase == StealingPhase.WaitingForTurn && !HasRoomForThief(unit, theft.Building))
            {
                return;
            }

            theft.Phase = StealingPhase.MovingToBuilding;
            if (!TryKeepGoingTo(unit, theft.Building))
            {
                EndStealing(unit, theft);
            }

            return;
        }

        if (theft.Phase != StealingPhase.Robbing)
        {
            if (!HasRoomForThief(unit, theft.Building))
            {
                if (theft.Phase == StealingPhase.MovingToBuilding)
                {
                    unit.Mover.Stop(this);
                    theft.Phase = StealingPhase.WaitingForTurn;
                }

                return;
            }

            unit.Mover.Stop(this);
            NoteRobbery(theft.Building);
            if (_fleet?.Find(theft.Building) is Carts.CartState robbed)
            {
                NoteHarmOnRoad(unit.Side, robbed.Side);
            }
            else if (_buildingsById.TryGetValue(theft.Building, out BuildingState? post) && Definitions.GetBuilding(post.Definition).Shelf != null)
            {
                NoteHarmOnRoad(unit.Side, post.Side);
            }

            theft.Phase = StealingPhase.Robbing;
            theft.Seconds = 0f;
        }

        if (Definitions.GetUnit(unit.Definition).Stealing is not StealingRecord record)
        {
            return;
        }

        float seconds = _piles.Count > 0 && TryGetPile(theft.Building, out _) ? 0f : record.Seconds;
        theft.Seconds = SimMath.Min(theft.Seconds + TickRate.TickSeconds, unit.SecondsSinceLastDamage);
        if (theft.Seconds >= seconds)
        {
            _takers.Add(unit);
        }
    }

    /// <summary>
    /// Whether <paramref name="target"/> is there to be robbed as far as the Side of <paramref name="unit"/> can tell, and in its reach. False when
    /// it can't be robbed any more, and not there while it is out of sight or gone: the raider goes on to where it was, so its steps tell nothing.
    /// </summary>
    private bool TryFindRaided(UnitState unit, EntityId target, out bool isThere, out bool isInReach)
    {
        isThere = true;
        isInReach = false;
        if (TryGetPile(target, out GroundPile? pile))
        {
            isThere = Fog.IsVisible(unit.Side, pile.Position);
            isInReach = IsWithinReach(unit, pile.Position, InteractionReachOf(unit));
            return !pile.IsGone;
        }

        if (_fleet?.Find(target) is CartState cart)
        {
            isThere = Fog.IsVisibleTo(unit.Side, target);
            isInReach = UnitMover.FlatDistance(unit.Position, cart.Position) <= CartRobReach;
            return !isThere || (cart.Load != null && !IsShelteredAt(cart.Position));
        }

        if (_buildingsById.TryGetValue(target, out BuildingState? building) && building.IsAlive)
        {
            isInReach = IsAtBuilding(unit, building);
            return !AreAllies(building.Side, unit.Side) && (!isInReach || _stores?.At(target) is { Site: null });
        }

        isThere = false;
        return true;
    }

    /// <summary>
    /// A raider that stands, to rob or to wait, hits an enemy fighter that comes into its range, as one with nothing to do would. It leaves its Order
    /// for nobody: it doesn't go after them, and with an empty Magazine it goes on by hand. On its way it fights as little as any other Unit that walks.
    /// </summary>
    private void FightBackOnRaid(UnitState unit, WeaponState combat)
    {
        if (_stores == null || !combat.PicksTargets || unit is not { Neutral: null, Stealing.IsUnderWay: true, Mover.IsMoving: false } || !combat.CanStrike || combat.ShotCooldown > 0f)
        {
            return;
        }

        if (NearestVisibleEnemyUnit(unit.Side, unit.Position, ReachOf(unit, combat), fightersOnly: true, OpponentOf(unit)) is UnitState enemy)
        {
            FaceUnit(unit.Id, enemy.Position);
            FireShot(unit, combat, enemy.Id);
        }
    }

    /// <summary>True when nobody robs <paramref name="target"/> now, for a port. A crate in its circle is still for whoever comes first.</summary>
    private bool IsRobberyKeptByPort(UnitState unit, EntityId target) => IsKeptByPort(unit.Id, target) && !TryGetPile(target, out _);

    private bool TryKeepGoingTo(UnitState unit, EntityId target)
    {
        if (_buildingsById.TryGetValue(target, out BuildingState? building))
        {
            return TryKeepWalkingTo(unit, building);
        }

        if (unit.RepathCooldown > 0f)
        {
            return true;
        }

        // A Cart doesn't wait for whoever is after it.
        unit.RepathCooldown = Definitions.Rules.WorkerRepathSeconds;
        Vector3 point;
        Vector3[]? path;
        if (_fleet?.Find(target) is CartState cart)
        {
            if (!TryPlanWalkToCart(unit, cart, out point, out path))
            {
                return false;
            }
        }
        else if (!TryGetPile(target, out GroundPile? pile) || !TryPlanWalkTo(unit, pile, out point, out path))
        {
            return false;
        }

        WalkPlanned(unit, point, path);
        return true;
    }

    private bool TryPlanWalkToCart(UnitState unit, CartState cart, out Vector3 point, out Vector3[]? path)
    {
        path = null;
        return TrySampleNavMesh(cart.Position, CartRobReach - 0.3f, out point) && TryValidateDestination(unit.Id, point, out point, out path);
    }

    /// <summary>Gives <paramref name="unit"/> its armful of what lies where it stands. With nothing there a raider gives up, while a thief who goes back for more waits.</summary>
    private void TakeAsRaider(UnitState unit, StealingState theft)
    {
        if (Definitions.GetUnit(unit.Definition).Stealing is not StealingRecord record)
        {
            return;
        }

        EntityId target = theft.Building;
        SideId victim = SideId.Neutral;
        GoodAmount? taken = null;
        if (TryGetPile(target, out GroundPile? pile))
        {
            int amount = SimMath.Min(record.Amount, pile.Amount);
            pile.Take(amount);
            taken = amount > 0 ? new GoodAmount(pile.Good, amount) : null;
        }
        else if (_fleet?.Find(target) is CartState cart)
        {
            if (cart.Load is GoodAmount load)
            {
                victim = cart.Side;
                taken = load with { Amount = SimMath.Min(record.Amount, load.Amount) };
                NoteLostOnTheWay(cart, taken.Value.Amount, unit.Side);
                NoteDeedBy(unit.Side, cart.Side, DeedKind.LoseLoadToRobbers, what: cart.Id.Value);
                _stores?.Shorten(cart.Id, taken.Value.Amount);
                cart.SetLoad(load.Good, load.Amount - taken.Value.Amount);
                _tickEvents.Add(new GoodsStolen(_tick, cart.Side, cart.Position, cart.Id, load.Good, taken.Value.Amount));
            }
        }
        else if (_buildingsById.TryGetValue(target, out BuildingState? building))
        {
            victim = building.Side;
            taken = _stores?.Rob(target, ArmfulAt(building, unit.Side, record.Amount));
            if (taken is GoodAmount stolen)
            {
                _tickEvents.Add(new GoodsStolen(_tick, victim, building.Position, target, stolen.Good, stolen.Amount));
                NoteMarketRobbed(target, unit.Side);
            }
        }

        if (taken is GoodAmount armful)
        {
            NoteHarm(unit.Side, victim, armful.Good, armful.Amount);
            ForfeitPassage(unit.Id, victim);
            NoteOffence(OffenceKind.Robbed, unit.Side, victim, armful);
            unit.Stolen = new StolenGoods(armful.Good, armful.Amount, victim);
            theft.Building = record.GoesBack ? target : EntityId.None;
            CarryHome(unit, theft);
        }
        else if (!record.GoesBack || victim == SideId.Neutral)
        {
            EndStealing(unit, theft);
        }
    }

    /// <summary>Tells the owner that somebody begins to rob <paramref name="target"/>, unless others are at it already. A crate belongs to nobody.</summary>
    private void NoteRobbery(EntityId target)
    {
        if (CountThievesAt(target) > 0)
        {
            return;
        }

        if (_fleet?.Find(target) is CartState cart)
        {
            _tickEvents.Add(new RobberyStarted(_tick, cart.Side, cart.Position, target));
        }
        else if (_buildingsById.TryGetValue(target, out BuildingState? building))
        {
            _tickEvents.Add(new RobberyStarted(_tick, building.Side, building.Position, target));
        }
    }

    /// <summary>
    /// One tick of a Unit that brings what it stole to where it reserved room: the building it was told, else the nearest Depot of its Side. When
    /// all of those are full it goes to the nearest one and waits there.
    /// </summary>
    private void TickBringingStolen(LocalStores stores, UnitState unit, StealingState theft)
    {
        if (unit.Stolen is not StolenGoods stolen)
        {
            EndStealing(unit, theft);
            return;
        }

        if (theft.Home.IsNone || !IsOpenForGoods(theft.Home) || stores.At(theft.Home)?.Side != unit.Side)
        {
            stores.Cancel(unit.Id);
            theft.Home = EntityId.None;
            if (unit.RepathCooldown > 0f)
            {
                return;
            }

            unit.RepathCooldown = Definitions.Rules.WorkerRepathSeconds;
            if (NearestDepotToBring(stores, unit, stolen.Good, out Vector3 point, out Vector3[]? path) is not BuildingState nearest)
            {
                return;
            }

            theft.Home = nearest.Id;
            WalkPlanned(unit, point, path);
        }

        if (stores.HaulOf(unit.Id) == null && stores.Reserve(unit.Id, stolen.Good, EntityId.None, theft.Home, stolen.Amount) == 0
            && unit.RepathCooldown <= 0f)
        {
            // Somewhere else there may be room by now.
            unit.RepathCooldown = Definitions.Rules.WorkerRepathSeconds;
            if (NearestDepotToBring(stores, unit, stolen.Good, out Vector3 point, out Vector3[]? path, onlyWithRoom: true) is BuildingState roomy)
            {
                theft.Home = roomy.Id;
                WalkPlanned(unit, point, path);
            }
        }

        BuildingState home = _buildingsById[theft.Home];
        if (!IsAtBuilding(unit, home))
        {
            if (!TryKeepWalkingTo(unit, home))
            {
                stores.Cancel(unit.Id);
                theft.Home = EntityId.None;
            }

            return;
        }

        unit.Mover.Stop(this);
        if (stores.HaulOf(unit.Id) is not Haul haul)
        {
            return;
        }

        stores.PutDown(unit.Id);
        LeaveScent(home.Id, haul.Good, haul.Amount);
        if (haul.Amount < stolen.Amount)
        {
            unit.Stolen = stolen with { Amount = stolen.Amount - haul.Amount };
            theft.Home = EntityId.None;
            unit.RepathCooldown = 0f;
            return;
        }

        unit.Stolen = null;
        theft.Home = EntityId.None;
        if (theft.Building.IsNone)
        {
            EndStealing(unit, theft);
            return;
        }

        theft.Phase = StealingPhase.MovingToBuilding;
        unit.RepathCooldown = 0f;
        if (StartRaid(unit, theft.Building) != OrderRejection.None)
        {
            EndStealing(unit, theft);
        }
    }

    /// <summary>The nearest HQ or Depot of its Side that <paramref name="unit"/> can reach, one with room before any that is full.</summary>
    private BuildingState? NearestDepotToBring(LocalStores stores, UnitState unit, DefinitionId good, out Vector3 point, out Vector3[]? path, bool onlyWithRoom = false)
    {
        BuildingState? withRoom = NearestBuilding(unit, building => IsDepot(building) && stores.RoomAt(building.Id, good) > 0, withWay: true, out point, out path);
        return withRoom ?? (onlyWithRoom ? null : NearestBuilding(unit, IsDepot, withWay: true, out point, out path));

        bool IsDepot(BuildingState building) => IsOpenForGoods(building.Id) && stores.At(building.Id)?.Depot != null;
    }

    /// <summary>Holds up the Carts somebody robs now: whoever pulls one gets no further with it until they have what they came for.</summary>
    private void HoldUpCarts(CartFleet fleet)
    {
        foreach (CartState cart in fleet.Carts)
        {
            cart.IsHeldUp = false;
        }

        foreach (UnitState unit in _units)
        {
            if (unit is { IsAlive: true, Stealing: { Phase: StealingPhase.Robbing or StealingPhase.Taking } theft } && fleet.Find(theft.Building) is CartState robbed)
            {
                robbed.IsHeldUp = true;
            }
        }

        HoldUpCartsForStory(fleet);
    }

    /// <summary>What a Unit took and still carries when its new job has no way to bring it home: into its hands when they are free, else onto the ground.</summary>
    private void KeepStolen(UnitState unit)
    {
        if (_stores == null || unit.Stealing != null || unit.Stolen is not StolenGoods stolen)
        {
            return;
        }

        if (unit.Gathering is { HasCargo: false } hands)
        {
            hands.CargoType = stolen.Good;
            hands.CargoAmount = stolen.Amount;
        }
        else
        {
            Spill([new GoodAmount(stolen.Good, stolen.Amount)], unit.Position);
        }

        unit.Stolen = null;
    }
}

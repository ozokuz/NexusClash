using System;
using System.Collections.Generic;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Profiling;
using NexusClash.Simulation.Units;

namespace NexusClash.Simulation.Matches;

/// <summary>
/// The one way in for orders (ADR 0009): local input and LAN Guests (through the Host, which only says
/// which Side a peer controls) queue through <see cref="Submit"/>; Bots and Replays give theirs as
/// order sources inside the tick. Every order is checked (the match has not ended, the issuer is not
/// Defeated, its Seat may order for the Side, which owns every Unit and building it names, sees its target, can afford it, may place there)
/// when it applies, and answered with a tagged <see cref="OrderOutcome"/>. Applied orders and every outcome are collected for the tick's
/// <see cref="TickResult"/>. Orders a Unit later takes off its own queue follow from the queued
/// order already applied, so they are never submitted again.
/// </summary>
public sealed partial class Match
{
    private readonly List<AppliedOrder> _appliedOrders = new();
    private readonly List<OrderOutcome> _orderOutcomes = new();

    /// <summary>
    /// Checks <paramref name="order"/> from <paramref name="issuer"/> and, when accepted, applies it now,
    /// stamped with the tick running and the phase being run.
    /// </summary>
    private OrderOutcome Apply(SideId issuer, MatchOrder order, OrderTag tag)
    {
        ISimulationProfiler? profiler = _profiler;
        if (profiler == null)
        {
            return ApplyCore(issuer, order, tag);
        }

        profiler.BeginSection(SimulationProfileSection.OrderApplication);
        try
        {
            return ApplyCore(issuer, order, tag);
        }
        finally
        {
            profiler.EndSection(SimulationProfileSection.OrderApplication);
        }
    }

    private OrderOutcome ApplyCore(SideId issuer, MatchOrder order, OrderTag tag)
    {
        OrderRejection rejection = ValidateIssuer(issuer, order);
        OrderOutcome outcome = rejection != OrderRejection.None
            ? OrderOutcome.Refuse(tag, order.Kind, rejection, order.Units.Count)
            : ForThoseAtWork(order) is MatchOrder left ? ApplyToThoseInside(order.Side, left, tag)
            : OrderOutcome.Refuse(tag, order.Kind, OrderRejection.WalkedOut, order.Units.Count);
        _orderOutcomes.Add(outcome);
        if (outcome.Applied)
        {
            _appliedOrders.Add(new AppliedOrder(_tick, _phase, order, issuer == order.Side ? null : issuer));
        }

        return outcome;
    }

    /// <summary>
    /// Whether Surrender <paramref name="order"/> from <paramref name="issuer"/> would be accepted if it
    /// applied now. A rule query that changes nothing: the LAN Host runs the tick a Guest's Surrender
    /// applies in at once only when this is true, so a refused one cannot make the Host tick.
    /// </summary>
    public bool WouldAcceptSurrender(SideId issuer, MatchOrder order)
    {
        ArgumentNullException.ThrowIfNull(order);

        // A queued order goes to the Units' Order queues, which refuse a Surrender.
        return order.Kind == MatchOrderKind.Surrender && !order.IsQueued && ValidateIssuer(issuer, order) == OrderRejection.None;
    }

    private OrderRejection ValidateIssuer(SideId issuer, MatchOrder order)
    {
        if (_outcome.IsOver)
        {
            return OrderRejection.MatchEnded;
        }

        if (issuer == SideId.Neutral || order.Side == SideId.Neutral || !Control.MayOrder(issuer, order.Side))
        {
            return IsDefeated(issuer) && order.Side == issuer ? OrderRejection.SideDefeated : OrderRejection.NotOwned;
        }

        if (IsBranch(order.Side) && IsNotForABranch(order.Kind))
        {
            return OrderRejection.IsBranch;
        }

        // A player who moved in with a partner can do everything for it but give up.
        if (order.Kind == MatchOrderKind.Surrender && issuer != order.Side)
        {
            return OrderRejection.NotOwned;
        }

        if (!HasSaneNumbers(order))
        {
            return OrderRejection.InvalidOrder;
        }

        return IsOutOfPlay(order.Side) ? OrderRejection.SideDefeated : OrderRejection.None;
    }

    /// <summary>True for what a Branch can't do: it gets no new building, no Claims, no Shares, no contract, no loan, no Schemes, no Patents and no forecast of its own, and only its owner can give up.</summary>
    private static bool IsNotForABranch(MatchOrderKind kind) => kind is MatchOrderKind.PlaceBuilding or MatchOrderKind.SetStake or MatchOrderKind.RaiseCharter or MatchOrderKind.BuyClaim
        or MatchOrderKind.BuyBuilding or MatchOrderKind.BuyShare or MatchOrderKind.SellShare or MatchOrderKind.Surrender
        or MatchOrderKind.SignContract or MatchOrderKind.BorrowGood or MatchOrderKind.WatchRival or MatchOrderKind.SendGoods or MatchOrderKind.SendCredits
        or MatchOrderKind.BuyScheme or MatchOrderKind.PlayScheme or MatchOrderKind.OpenBooks
        or MatchOrderKind.Bid or MatchOrderKind.OfferLicence or MatchOrderKind.TakeLicence or MatchOrderKind.EndLicence or MatchOrderKind.ReadForecast
        or MatchOrderKind.BidAtEvent;

    /// <summary>
    /// False when <paramref name="order"/> carries a number no input could give (not finite, a point off the map,
    /// a spacing or stopping distance longer than the map): orders from the wire are checked here, not by the network layer.
    /// </summary>
    private bool HasSaneNumbers(MatchOrder order)
    {
        Vector2 size = Map?.Size ?? Settings.MapSize;
        float reach = SimMath.Max(size.X, size.Y);
        Vector3 point = order.Point;
        return float.IsFinite(point.X) && float.IsFinite(point.Y) && float.IsFinite(point.Z)
            && SimMath.Abs(point.X) <= size.X * 0.5f && SimMath.Abs(point.Z) <= size.Y * 0.5f
            && float.IsFinite(order.Spacing) && SimMath.Abs(order.Spacing) <= reach
            && float.IsFinite(order.StoppingDistance) && SimMath.Abs(order.StoppingDistance) <= reach;
    }

    /// <summary>Applies an Order that came from a Seat that may give it: from here on <paramref name="issuer"/> is the Side it is for.</summary>
    private OrderOutcome ValidateAndApply(SideId issuer, MatchOrder order, OrderTag tag)
    {
        if (Mode.IsCombatOff && order.Kind is (MatchOrderKind.Attack or MatchOrderKind.AttackMove or MatchOrderKind.Rearm or MatchOrderKind.SetAutoRearm or MatchOrderKind.Steal or MatchOrderKind.TakeCart))
        {
            return OrderOutcome.Refuse(tag, order.Kind, OrderRejection.CombatIsOff, order.Units.Count);
        }

        if (order.IsQueued && order.Kind != MatchOrderKind.Crew)
        {
            return SubmitQueued(issuer, order, tag);
        }

        return order.Kind switch
        {
            MatchOrderKind.Move or MatchOrderKind.AttackMove => SubmitGroupMove(issuer, order, tag),
            MatchOrderKind.AssignWorker or MatchOrderKind.DeliverCargo or MatchOrderKind.Build
                or MatchOrderKind.GatherPile => SubmitWorkerOrder(issuer, order, tag),
            MatchOrderKind.Attack => SubmitAttack(issuer, order, tag),
            MatchOrderKind.Steal => SubmitSteal(issuer, order, tag),
            MatchOrderKind.TakeCart => SubmitTakeCart(issuer, order, tag),
            MatchOrderKind.Rearm => SubmitRearm(issuer, order, tag),
            MatchOrderKind.Retrain => SubmitRetrain(issuer, order, tag),
            MatchOrderKind.Crew => SubmitCrew(issuer, order, tag),
            MatchOrderKind.ReleaseCrew => SubmitReleaseCrew(issuer, order, tag),
            MatchOrderKind.CastAbility => SubmitCastAbility(issuer, order, tag),
            MatchOrderKind.ReviveHero => SubmitReviveHero(issuer, order, tag),
            MatchOrderKind.SetAutoRearm => SubmitSetAutoRearm(issuer, order, tag),
            MatchOrderKind.PlaceBuilding => SubmitPlaceBuilding(issuer, order, tag),
            MatchOrderKind.EnqueueUnit or MatchOrderKind.CancelWaitingUnit
                or MatchOrderKind.PauseProductionBuilding or MatchOrderKind.PauseAutomaticFactory
                or MatchOrderKind.SwitchRecipe => SubmitFactoryOrder(issuer, order, tag),
            MatchOrderKind.Deconstruct or MatchOrderKind.CancelDeconstruct or MatchOrderKind.Demolish => SubmitRemoval(issuer, order, tag),

            MatchOrderKind.SetCranked => SubmitBuildingSwitch(issuer, order, tag, SetCranked),
            MatchOrderKind.SetPaidArrivals => SubmitBuildingSwitch(issuer, order, tag, SetPaidArrivals),
            MatchOrderKind.Choose => SubmitChoose(issuer, order, tag),
            MatchOrderKind.BuyGood or MatchOrderKind.SellGood => SubmitTrade(issuer, order, tag),
            MatchOrderKind.SetStake => SubmitSetStake(issuer, order, tag),
            MatchOrderKind.PullStake => SubmitPullStake(issuer, order, tag),
            MatchOrderKind.RaiseCharter => SubmitRaiseCharter(issuer, tag),
            MatchOrderKind.OfferBuilding => SubmitOfferBuilding(issuer, order, tag),
            MatchOrderKind.BuyBuilding => SubmitBuyBuilding(issuer, order, tag),
            MatchOrderKind.AgreeFence or MatchOrderKind.EndFence => SubmitFence(issuer, order, tag),
            MatchOrderKind.MakeBigger => SubmitUpgrade(issuer, order, tag, UpgradeKind.Bigger),
            MatchOrderKind.MakeCleaner => SubmitUpgrade(issuer, order, tag, UpgradeKind.Cleaner),
            MatchOrderKind.SetLongShift => SubmitBuildingSwitch(issuer, order, tag, SetLongShift),
            MatchOrderKind.SetTools => SubmitBuildingSwitch(issuer, order, tag, SetTools),
            MatchOrderKind.BorrowGood or MatchOrderKind.ReturnLoan or MatchOrderKind.WatchRival => SubmitBrokerOrder(issuer, order, tag),
            MatchOrderKind.JoinRace => SubmitJoinRace(issuer, order, tag),
            MatchOrderKind.AttendEvent => SubmitAttend(issuer, order, tag),
            MatchOrderKind.CartsToEvent => OrderOutcome.Of(tag, order.Kind, SetEventCarts(issuer, order)),
            MatchOrderKind.FetchFromEvent => SubmitFetch(issuer, order, tag),
            MatchOrderKind.SendEnvoy => SubmitSendEnvoy(issuer, order, tag),
            MatchOrderKind.AskFavour => OrderOutcome.Of(tag, order.Kind, AskFavour(issuer, order.Target, order.Value)),
            MatchOrderKind.ChooseAtEvent => OrderOutcome.Of(tag, order.Kind, ChooseAtEvent(issuer, order)),
            MatchOrderKind.BidAtEvent => OrderOutcome.Of(tag, order.Kind, BidAtEvent(issuer, order.Target, order.Price)),
            MatchOrderKind.BuyClaim => OrderOutcome.Of(tag, order.Kind, BuyClaim(issuer)),
            MatchOrderKind.DeliverToEvent => SubmitDeliver(issuer, order, tag),
            MatchOrderKind.OpenGlade => SubmitOpenGlade(issuer, order, tag),
            MatchOrderKind.ShutGladeGate => SubmitShutGate(issuer, order, tag),
            MatchOrderKind.ListenAtGlade => SubmitListen(issuer, order, tag),
            MatchOrderKind.CarryBurden => SubmitCarryBurden(issuer, order, tag),
            MatchOrderKind.UseBurden => SubmitUseBurden(issuer, order, tag),
            MatchOrderKind.UseRelic => SubmitUseRelic(issuer, order, tag),
            MatchOrderKind.OfferRelic => SubmitOfferRelic(issuer, order, tag),
            MatchOrderKind.BuyRelic => SubmitBuyRelic(issuer, order, tag),
            MatchOrderKind.CallTruce => SubmitCallTruce(issuer, order, tag),
            MatchOrderKind.WrapRelic => SubmitWrapRelic(issuer, order, tag),
            MatchOrderKind.PostGuardian => SubmitPostGuardian(issuer, order, tag),
            MatchOrderKind.ForceGlade => SubmitForceGlade(issuer, order, tag),
            MatchOrderKind.ChooseInGlade => SubmitGladeChoice(issuer, order, tag),
            MatchOrderKind.SendSurvey => SubmitSurvey(issuer, order, tag),
            MatchOrderKind.SignContract or MatchOrderKind.DeliverContract => SubmitContractOrder(issuer, order, tag),
            MatchOrderKind.SetSellLine or MatchOrderKind.SetBuyLine or MatchOrderKind.ClearSellLine
                or MatchOrderKind.ClearBuyLine => SubmitLine(issuer, order, tag),
            MatchOrderKind.BuyShare or MatchOrderKind.SellShare => SubmitShareTrade(issuer, order, tag),
            MatchOrderKind.SendGoods or MatchOrderKind.SendCredits => SubmitSend(issuer, order, tag),
            MatchOrderKind.BuyScheme or MatchOrderKind.PlayScheme or MatchOrderKind.ExposeScheme or MatchOrderKind.BuyOffScheme
                or MatchOrderKind.LookIntoNews or MatchOrderKind.OpenBooks => SubmitSchemeOrder(issuer, order, tag),
            MatchOrderKind.Bid => SubmitBid(issuer, order, tag),
            MatchOrderKind.OfferLicence or MatchOrderKind.TakeLicence or MatchOrderKind.EndLicence => SubmitPatentOrder(issuer, order, tag),
            MatchOrderKind.MoveBuilding => OrderOutcome.Of(tag, order.Kind, FoldBuilding(issuer, order)),
            MatchOrderKind.NameGood => OrderOutcome.Of(tag, order.Kind, NameGood(issuer, order.Target, order.Definition)),
            MatchOrderKind.ChooseBuilding => OrderOutcome.Of(tag, order.Kind, ChooseBuilding(issuer, order)),
            MatchOrderKind.ReadForecast or MatchOrderKind.CoverBuilding => SubmitShockOrder(issuer, order, tag),
            MatchOrderKind.Carry => SubmitCarry(issuer, order, tag),
            MatchOrderKind.SetTraySize => SubmitSetTraySize(issuer, order, tag),
            MatchOrderKind.SetHaulers => SubmitSetHaulers(issuer, order, tag),
            MatchOrderKind.SetFirstCall => SubmitSetFirstCall(issuer, order, tag),
            MatchOrderKind.SetFront => SubmitSetFront(issuer, order, tag),
            MatchOrderKind.SetCircuit => SubmitSetCircuit(issuer, order, tag),
            MatchOrderKind.StartGenerator => SubmitStartGenerator(issuer, order, tag),
            MatchOrderKind.PlaceRoad or MatchOrderKind.TearUpRoad or MatchOrderKind.WorkOnRoads => SubmitRoadOrder(issuer, order, tag),
            MatchOrderKind.Clear or MatchOrderKind.TakeApart => SubmitClear(issuer, order, tag),
            MatchOrderKind.DrawLine or MatchOrderKind.SetLineCarts or MatchOrderKind.SetLineReturn or MatchOrderKind.SetLineGood or MatchOrderKind.RemoveLine
                or MatchOrderKind.SetKeep or MatchOrderKind.SetRightOfWay or MatchOrderKind.SetCartQueue or MatchOrderKind.PullCart
                or MatchOrderKind.SetConvoy or MatchOrderKind.EscortConvoy => SubmitCartOrder(issuer, order, tag),
            MatchOrderKind.UpgradeHome or MatchOrderKind.CancelHomeUpgrade => SubmitHomeOrder(issuer, order, tag),
            MatchOrderKind.StartUpgrade or MatchOrderKind.CancelUpgrade or MatchOrderKind.ChooseBillLine => SubmitTierOrder(issuer, order, tag),
            MatchOrderKind.Study or MatchOrderKind.QueueStudy or MatchOrderKind.UnqueueStudy or MatchOrderKind.MoveStudy or MatchOrderKind.StopStudy
                => OrderOutcome.Of(tag, order.Kind, SubmitResearchOrder(issuer, order)),
            MatchOrderKind.CopyPaper or MatchOrderKind.SetDome or MatchOrderKind.SetTest or MatchOrderKind.MoveLaboratory => OrderOutcome.Of(tag, order.Kind, SubmitLearningOrder(issuer, order)),
            MatchOrderKind.ShareCrew => OrderOutcome.Of(tag, order.Kind, ShareCrew(issuer, order)),
            MatchOrderKind.LockDrive or MatchOrderKind.SetPressure => OrderOutcome.Of(tag, order.Kind, SetDrive(issuer, order)),
            MatchOrderKind.NameMaster => OrderOutcome.Of(tag, order.Kind, NameMaster(issuer, order)),
            MatchOrderKind.Rush => OrderOutcome.Of(tag, order.Kind, StartRush(issuer, order)),
            MatchOrderKind.EmptyCatcher => SubmitEmptyCatcher(issuer, order, tag),
            MatchOrderKind.CallAssembly => OrderOutcome.Of(tag, order.Kind, SubmitCallAssembly(issuer, order)),
            MatchOrderKind.FoundColony => OrderOutcome.Of(tag, order.Kind, SubmitFoundColony(issuer, order)),
            MatchOrderKind.Vote => OrderOutcome.Of(tag, order.Kind, SubmitVote(issuer, order.Value != 0)),
            MatchOrderKind.SetPort => OrderOutcome.Of(tag, order.Kind, SetPort(issuer, order.Target, order.Value != 0)),
            >= MatchOrderKind.BuyEar and <= MatchOrderKind.TellEar => OrderOutcome.Of(tag, order.Kind, SubmitEarOrder(issuer, order)),
            MatchOrderKind.FetchWounded => SubmitFetchWounded(issuer, order, tag),
            MatchOrderKind.PullLever => OrderOutcome.Of(tag, order.Kind, PullLever(issuer, order)),
            MatchOrderKind.CallLevy => OrderOutcome.Of(tag, order.Kind, CallLevy(issuer)),
            MatchOrderKind.TakePost or MatchOrderKind.LeavePost => SubmitPostOrder(issuer, order, tag),
            MatchOrderKind.DigUp => OrderOutcome.Of(tag, order.Kind, DigUp(issuer, order)),
            MatchOrderKind.DigCellar => OrderOutcome.Of(tag, order.Kind, DigCellar(issuer, order)),
            MatchOrderKind.ChooseRations => OrderOutcome.Of(tag, order.Kind, ChooseRations(issuer, order)),
            MatchOrderKind.StockShelf => OrderOutcome.Of(tag, order.Kind, StockShelf(issuer, order)),
            MatchOrderKind.SetShelf => OrderOutcome.Of(tag, order.Kind, SetShelf(issuer, order)),
            MatchOrderKind.LockCommons => OrderOutcome.Of(tag, order.Kind, LockCommons(issuer, order)),
            MatchOrderKind.AnswerWish => OrderOutcome.Of(tag, order.Kind, AnswerWish(issuer, order)),
            MatchOrderKind.TakeShelter => SubmitTakeShelter(issuer, order, tag),
            MatchOrderKind.SetTreatFirst => SubmitTreatFirst(issuer, order, tag),
            MatchOrderKind.HoldGate => SubmitHoldGate(issuer, order, tag),
            MatchOrderKind.SwitchPower => SubmitSwitchPower(issuer, order, tag),
            MatchOrderKind.SetHearth => OrderOutcome.Of(tag, order.Kind, SetHearth(issuer, order)),
            MatchOrderKind.PutOnStilts => OrderOutcome.Of(tag, order.Kind, PutOnStilts(issuer, order.Target)),
            MatchOrderKind.MoveGate => SubmitMoveGate(issuer, order, tag),
            MatchOrderKind.GivePatience => OrderOutcome.Of(tag, order.Kind, GivePatience(issuer, order)),
            MatchOrderKind.LightLamp => SubmitLightLamp(issuer, order, tag),
            MatchOrderKind.RingBell or MatchOrderKind.SoundAllClear => SubmitBell(issuer, order, tag),
            MatchOrderKind.SetAutoCharge or MatchOrderKind.GoCharge or MatchOrderKind.GoOn => SubmitBatteryOrder(issuer, order, tag),
            MatchOrderKind.GiveCharge or MatchOrderKind.PushAside or MatchOrderKind.CarryOff => SubmitRobotErrand(issuer, order, tag),
            >= MatchOrderKind.MakeOffer and <= MatchOrderKind.MuteOffers => SubmitOfferOrder(issuer, order, tag),
            MatchOrderKind.Surrender => SubmitSurrender(issuer, tag),
            _ when order.Kind.IsDebug() => SubmitDebugOrder(issuer, order, tag),
            _ => OrderOutcome.Refuse(tag, order.Kind, OrderRejection.InvalidOrder),
        };
    }

    private OrderOutcome SubmitSurrender(SideId issuer, OrderTag tag)
    {
        Surrender(issuer);
        return new OrderOutcome(tag, MatchOrderKind.Surrender, OrderRejection.None, Accepted: 1);
    }

    /// <summary>
    /// The live Units <paramref name="order"/> names, each once, in order; <see cref="OrderRejection.NotOwned"/>
    /// when any of them is another Side's Unit the issuer sees, <see cref="OrderRejection.NoUnits"/> when none is left, and <see cref="OrderRejection.IsFlat"/> when all of those are flat.
    /// Dead, unknown and unseen ids are skipped: a Unit may die between the order and its tick.
    /// </summary>
    private OrderRejection ResolveOwnUnits(SideId issuer, MatchOrder order, out List<UnitState> units)
    {
        units = new List<UnitState>(order.Units.Count);
        HashSet<EntityId> named = new(order.Units.Count);
        bool isAnyFlat = false;
        bool isAnyHurt = false;
        bool isAnySeized = false;
        foreach (EntityId id in order.Units)
        {
            // A Unit the issuer can't see counts as no Unit, so the answer never tells what the fog hides.
            if (!_unitsById.TryGetValue(id, out UnitState? unit) || !unit.IsAlive
                || (unit.Side != issuer && !Fog.IsVisibleTo(issuer, unit.Id)))
            {
                continue;
            }

            if (unit.Side != issuer)
            {
                return OrderRejection.NotOwned;
            }

            if (unit.IsFlat)
            {
                (isAnyFlat, isAnySeized) = (true, isAnySeized || unit.HasSeized);
                continue;
            }

            if (unit.Hurt != null && !IsForTheHurt(order.Kind))
            {
                isAnyHurt = true;
                continue;
            }

            // The set only answers "named before?"; the list keeps the order's own order.
            if (named.Add(unit.Id))
            {
                units.Add(unit);
            }
        }

        return units.Count > 0 ? OrderRejection.None : isAnySeized ? OrderRejection.HasSeized : isAnyHurt ? OrderRejection.IsHurt : isAnyFlat ? OrderRejection.IsFlat : OrderRejection.NoUnits;
    }

    /// <summary>Counts each Unit's answer into one outcome: the last refusal is the reason given.</summary>
    private sealed class UnitTally(OrderTag tag, MatchOrderKind kind)
    {
        private int _accepted;
        private int _refused;
        private OrderRejection _last;

        public void Accept() => _accepted++;

        public void Refuse(OrderRejection rejection)
        {
            _refused++;
            _last = rejection;
        }

        public void Add(OrderRejection rejection)
        {
            if (rejection == OrderRejection.None)
            {
                Accept();
            }
            else
            {
                Refuse(rejection);
            }
        }

        public OrderOutcome Outcome() => new(tag, kind, _last, EntityId.None, _accepted, _refused);
    }
}

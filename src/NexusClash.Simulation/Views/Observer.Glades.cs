using System.Linq;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Fog;
using NexusClash.Simulation.Glades;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Units;

namespace NexusClash.Simulation.Views;

/// <summary>Glades as a viewer knows them. What that is the match alone decides (Match.GladeKnowledge.cs).</summary>
public static partial class Observer
{
    /// <summary>The Glades, Map events and peoples as they are in <see cref="Observe(Match, Viewer)"/>, for a Bot, which needs nothing else of that.</summary>
    internal static Bot.Field.FieldSight LookAround(Match match, SideId side) => new(GladesOf(match, side), MapEventsOf(match, side), PeoplesOf(match, side));

    /// <summary>The Map events alone.</summary>
    internal static MapEventsView? LookAtEvents(Match match, SideId side) => MapEventsOf(match, side);

    private static GladesView? GladesOf(Match match, SideId? side) => match.Mode.Glades is not GladesRecord rules
        ? null
        : new GladesView(
            [.. match.Glades.Select(glade => GladeOf(match, rules, glade, side))],
            [.. match.GladeGuests.Where(guest => SeesGuest(match, guest, side)).Select(guest => new GladeGuestView(guest.Side, guest.Guest))],
            [.. match.GladeGrudges.Where(grudge => grudge.Side == side).Select(grudge => grudge.People)])
        {
            Way = side is SideId learner && match.GladeWayOf(learner) is AddGladeWay way ? new GladeWayView(match.TechnologyBehind(learner, way), way.TimePercent, way.Choices, way.RewardPercent, way.IsFree, way.Wakes) : null,
            HearsAll = side is SideId ear && match.HearsAllOfGlades(ear),
            Guardians = match.Guardians.Count == 0 ? [] : [.. match.Guardians.Where(guardian => (side is not SideId keeper || match.AreAllies(keeper, guardian.Side)) && match.TryGetUnit(guardian.Unit, out _)).Select(guardian =>
                new GuardianView(guardian.Unit, match.GetUnit(guardian.Unit).Definition, guardian.Side, guardian.Post, guardian.Meal, guardian.Power, match.SecondsToTurning(guardian)))],
            Burdens = match.Burdens.Count == 0 ? [] : [.. match.Burdens.Where(burden => side is not SideId asker || match.KnowsOfBurden(asker, burden)).Select(burden => new GladeBurdenView(
                burden.Id, burden.Kind, burden.Glade, burden.Side, burden.IsHeld ? burden.Carrier : EntityId.None, burden.Position, burden.IsThere ? burden.To : EntityId.None,
                burden.HatchesAt > 0 ? SecondsUntil(match, burden.HatchesAt) : null)
            {
                IsAtWork = match.IsAtWork(burden),
                IsForSale = burden.IsForSale,
                RestSeconds = match.RelicOf(burden) == null ? 0f : SimMath.Max(0f, SecondsUntil(match, burden.ReadyAt)),
                IsBeingStolen = match.IsBeingStolenFor(side, burden),
                IsWrapped = match.KnowsOfWrap(side, burden),
                IsFetched = match.IsFetchedFor(side, burden),
            })],
            Cases = side is SideId victim ? [.. match.CasesOf(victim).Select(found => new CourtCaseView(found.By, found.Amount))] : [],
            ChairSeconds = side is SideId sitter ? match.ChairRestOf(sitter) : null,
            TruceSeconds = match.TruceSeconds,
            StoppedTimes = [.. match.StoppedTimes.Select(stopped => new StoppedTimeView(stopped.Position, stopped.Radius, SecondsUntil(match, stopped.Until)))],
            LitWays = [.. match.LitWays.Select(way => new LitWayView(way.From, way.To))],
            Giants = [.. match.Giants.Select(giant => new GiantView(giant.Position, match.EndOfWay(giant.Position, giant.Way), SimMath.Max(0f, SecondsUntil(match, giant.SetsOffAt)))),
                .. match.Glades.Where(glade => glade.IsOpen && match.UnrestIn(glade) != null).Select(glade => new GiantView(glade.Position, match.EndOfWay(glade.Position, Match.LookOf(glade)), null))],
            Stars = [.. match.StarsInSight().Select(star => new StarView(star.Position, star.Kind))],
        };

    /// <summary>Whoever sits on the steps of an HQ tells what was inside a Glade, so only its Team knows, and who sees that HQ now.</summary>
    private static bool SeesGuest(Match match, GladeGuest guest, SideId? side) =>
        side is not SideId looker || match.AreAllies(looker, guest.Side) || match.Fog.CellAt(looker, match.HqPlaceOf(guest.Side)) == VisibilityState.Visible;

    private static GladeView GladeOf(Match match, GladesRecord rules, GladeState glade, SideId? side)
    {
        bool isOpen = side is SideId opener ? match.KnowsOpen(opener, glade) : glade.IsOpen;
        bool knows = side is not SideId looker || match.KnowsContent(looker, glade);
        bool[]? known = side is SideId watcher ? glade.KnownCuts[(int)watcher] : null;
        ValueList<int> gone = side == null ? [.. glade.Cuts] : known == null ? [] : [.. glade.CellsEverGone.Where(cell => known[cell])];
        return new GladeView(
            glade.Id,
            glade.Position,
            glade.Screen.Cells,
            glade.Screen.Ring,
            glade.Cover,
            side is not SideId near || match.KnowsDanger(near, glade) ? glade.Danger : null,
            side is not SideId listener || match.KnowsSign(listener, glade) ? match.ContentOf(glade).Sign : null,
            knows ? ContentViewOf(match, glade, side, isOpen) : null,
            gone,
            isOpen)
        {
            Hint = side is not SideId hearer || match.KnowsSign(hearer, glade) ? glade.Parts.Hint : null,
            HasFallenStone = (side is not SideId counter || match.KnowsDanger(counter, glade)) && match.WholeOf(glade).Twist?.HasFallenStone == true,
            Gate = glade.Gate.Count == 0 ? GladeGate.None : !glade.Gate.Any(gone.Contains) ? GladeGate.Shut : (side is SideId passer ? glade.IsGateBrokenTo(passer) : glade.IsGateBroken) ? GladeGate.Broken : GladeGate.Open,
            Lanes = glade.Lanes.Count == 0 ? [] : [.. glade.Lanes.Where(lane => lane.Front != null && (side is not SideId mine || match.AreAllies(mine, lane.Side)))
                .Select(lane => new GladeLaneView(lane.Side, lane.Opening, [.. lane.Cells.Skip(lane.Next)], lane.Next, lane.IsPaid))],
            Camps = glade.Camps.Count > 0 && (side is not SideId visitor || match.SeesInto(visitor, glade)) ? [.. glade.Camps.Where(camp => match.TryGetBuilding(camp.Building, out _)).Select(camp => CampOf(match, glade, camp, side))] : [],
            ShutSeconds = isOpen && glade.ShutCuts > 0 ? SecondsUntil(match, glade.ShutUntil) : 0f,
            Forces = glade.Forces.Count > 0 && (side is not SideId onlooker || match.SeesInto(onlooker, glade)) ? [.. glade.Forces.Select(force => new GladeForceView(
                force.Side, force.Choice, SimMath.Min(1000, force.Work * 1000 / (match.SecondsOf(glade, match.ContentOf(glade).Find(force.Choice)!) * TickRate.TicksPerSecond)), match.CountForce(glade, force)))] : [],
            Call = rules.Survey is GladeSurveyRecord survey && match.IsCalled(glade) ? CallOf(match, survey, glade, side) : null,
        };
    }

    /// <summary>How it stands inside is only told of one that the viewer knows to be open.</summary>
    private static GladeContentView ContentViewOf(Match match, GladeState glade, SideId? side, bool isOpen)
    {
        GladeRecord content = match.ContentOf(glade);
        ValueList<GladeChoiceView> choices = [.. content.Choices.Where(choice => side is not SideId reader || match.IsKnownTo(reader, choice)).Select(choice => new GladeChoiceView(
            choice.Id, match.PriceFor(glade, choice, side), !isOpen ? OrderRejection.None : side is SideId asker ? match.CheckChoice(glade, choice, asker) : match.CanStillChoose(glade, choice.Id) ? OrderRejection.None : OrderRejection.ChoiceGone)
        {
            Seconds = match.SecondsOf(glade, choice),
            Lesson = side is SideId pupil ? match.LessonOf(pupil, choice) : null,
            Payments = isOpen && glade.Payments.Count > 0 ? [.. glade.Payments.Where(payment => payment.Choice == choice.Id)] : [],
            BlockedByWay = isOpen && choice.IsPeaceful && side is SideId learner ? match.CheckChoiceByWay(glade, choice, learner) : OrderRejection.InvalidOrder,
        })];
        GladeContentView view = isOpen
            ? new GladeContentView(content.Id, choices, [.. glade.Answers], match.ClockEndOf(glade) is long end ? SecondsUntil(match, end) : null, glade.HasClockRun, glade.HasCentre, glade.KeepsPerMille, glade.IsOver) { Unrest = match.UnrestIn(glade), IsAsleep = glade.IsAsleep }
            : new GladeContentView(content.Id, choices, [], null, false, true, 1000, false);
        view = view with { Parts = glade.Parts, Twin = glade.Twin, CloseSeconds = isOpen && glade.ClosesAt is long closes ? SimMath.Max(0f, SecondsUntil(match, closes)) : null };
        return content.PointsToPeril ? view with { PointsTo = match.NearestGlade(glade.Position, GladeDanger.Perilous)?.Id ?? EntityId.None } : view;
    }

    private static GladeCampView CampOf(Match match, GladeState glade, GladeCamp camp, SideId? side) => new(
        camp.Building,
        match.GetBuilding(camp.Building).Side,
        side is SideId stranger && match.IsPuzzlingTo(stranger, glade, camp) ? null : camp.Choice,
        match.FilledOf(glade, camp),
        match.CrewAt(camp),
        side is SideId rival && match.IsPuzzlingTo(rival, glade, camp) ? [] : [.. match.CampNeedsOf(match.GetBuilding(camp.Building))],
        match.TryGetBuilding(camp.Partner, out Buildings.BuildingState partner) ? partner.Side : null)
    {
        IsByWay = camp.IsByWay,
        IsPuzzling = side is SideId guesser && match.IsPuzzlingTo(guesser, glade, camp),
    };

    private static GladeCallView CallOf(Match match, GladeSurveyRecord rules, GladeState glade, SideId? side)
    {
        SurveyParty[] there = [.. match.QueueAt(glade)];
        long callAt = glade.CallAt!.Value;
        return new GladeCallView(
            SimMath.Max(0f, SecondsUntil(match, callAt)),
            SimMath.Max(0f, SecondsUntil(match, callAt + (rules.StaySeconds * TickRate.TicksPerSecond))),
            glade.IsOpen || rules.OpenSeconds == 0 ? 1000 : SimMath.Min(1000, glade.SurveyWork * 1000 / (rules.OpenSeconds * TickRate.TicksPerSecond)),
            side is SideId sender && match.SurveyWayOf(sender) is (SurveyWay way, var toll) ? new SurveyWayView(way.Side, way.PerMille, (int)toll.Whole) : null,
            [.. there.Concat(match.PartiesTo(glade).Where(party => !party.HasArrived)).Select(party =>
                new SurveyPartyView(party.Side, party.Unit, party.Good, party.Load, party.HasArrived, party.TurnEndsAt > 0 ? SecondsUntil(match, party.TurnEndsAt) : null))]);
    }

    /// <summary>What <paramref name="unit"/> does at a Glade or on the way to one; null when it does something else.</summary>
    private static UnitActivity? GladeActivityOf(Match match, UnitState unit) =>
        match.GladeErrandOf(unit.Id) is GladeErrand errand ? new UnitActivity(errand.Kind switch
        {
            GladeErrandKind.Open => UnitActivityKind.OpeningGlade,
            GladeErrandKind.Shut => UnitActivityKind.ShuttingGladeGate,
            GladeErrandKind.Force => UnitActivityKind.ForcingGlade,
            GladeErrandKind.Called => UnitActivityKind.Called,
            _ => UnitActivityKind.ListeningAtGlade,
        })
        : match.Burdens.Count > 0 && match.BurdenOf(unit.Id) != null ? new UnitActivity(UnitActivityKind.CarryingBurden)
        : match.SurveyOf(unit.Id) is SurveyParty party ? new UnitActivity(party.HasArrived ? UnitActivityKind.WaitingAtGlade : UnitActivityKind.Surveying, null, party.Good)
        : null;
}

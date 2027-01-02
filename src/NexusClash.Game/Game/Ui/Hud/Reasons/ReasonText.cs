using System;
using System.Collections.Generic;
using NexusClash.Data;
using NexusClash.Match;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Power;
using NexusClash.Simulation.Reasons;
using NexusClash.Simulation.Views;
using NexusClash.Ui.Hud.SelectionPanel;

namespace NexusClash.Ui.Hud.Reasons;

/// <summary>Why a building stands still, in words. A new reason adds its line to the table, and an Order that helps in a new way its own.</summary>
public static class ReasonText
{
    /// <summary>One step with the names it needs.</summary>
    private sealed record Told(ReasonStep Step, MatchView View, MatchConfig? Config)
    {
        public string At => NameOf(Step.At);
        public string Other => NameOf(Step.Other);
        public string Good => Step.Good is DefinitionId good ? (Config?.Goods ?? MatchGoods.Shipped).GetDisplayName(good) : "Goods";
        public int Amount => Step.Amount;

        private string NameOf(EntityId id) => View.TryGetBuilding(id, out BuildingView building) ? MatchConfig.DisplayNameOf(building.Definition, Config) : "building";
    }

    private static readonly Dictionary<ReasonKind, Func<Told, string>> _texts = new()
    {
        [ReasonKind.LacksGood] = told => $"The {told.At} needs {told.Amount} more {told.Good}",
        [ReasonKind.NobodyBuilds] = told => $"Nobody builds the {told.At}",
        [ReasonKind.Broken] = told => $"The {told.At} is broken until it is back at full HP",
        [ReasonKind.SwitchesRecipe] = told => $"The {told.At} switches its recipe for {told.Amount} s more",
        [ReasonKind.Closed] = told => $"The {told.At} is closed while it is upgraded",
        [ReasonKind.Paused] = told => $"The {told.At} is paused",
        [ReasonKind.NoCrew] = told => told.Amount > 0 ? $"The crew of the {told.At} is on its way" : $"Nobody works in the {told.At}",
        [ReasonKind.Rests] = told => $"The {told.At} rests for a while",
        [ReasonKind.OutTrayFull] = told => $"The {told.At} has no room: {told.Amount} {told.Good} lie in its Out-tray",
        [ReasonKind.UnitCapReached] = _ => "No more Units: the Unit cap is reached",
        [ReasonKind.NobodyGathers] = told => $"Nobody gathers for the {told.At}",
        [ReasonKind.NoDepositLeft] = told => $"No Deposit of {told.Good} is left for the {told.At}",
        [ReasonKind.NobodyIdle] = _ => "Nobody is idle who could be sent there",
        [ReasonKind.OnItsWay] = told => $"{told.Amount} {told.Good} on the way to it",
        [ReasonKind.LiesAt] = told => $"{told.Amount} {told.Good} lie at the {told.At}",
        [ReasonKind.BeingMade] = told => $"The {told.At} is working on {told.Good}",
        [ReasonKind.MadeAt] = told => $"{told.Good} should come from the {told.At}",
        [ReasonKind.NoStation] = told => told.Step.At.IsNone ? $"Nobody gathers {told.Good}, and you have found no Deposit of it" : $"Nobody gathers {told.Good}: its Deposit needs a Station",
        [ReasonKind.NobodyMakes] = told => $"You have no building that makes {told.Good}",
        [ReasonKind.WaitsInACircle] = told => $"They wait for each other: bring the {told.At} its first Goods from elsewhere",
        [ReasonKind.BeingFetched] = told => $"Somebody is coming for {told.Amount} {told.Good}",
        [ReasonKind.InNoCircle] = told => $"The {told.At} is in no Depot's circle, so nobody hauls for it",
        [ReasonKind.BetweenCircles] = told => $"Haulers of the {told.At} don't go as far as the circle of the {told.Other}: that takes a line",
        [ReasonKind.EnoughThere] = told => $"The {told.At} has enough {told.Good}: {told.Amount}. It keeps the rest of its room for other Goods",
        [ReasonKind.FrontShareFull] = told => $"The {told.At} is at the front and keeps its room for fighters: {told.Good} has its share, {told.Amount} of {told.Step.OutOf}",
        [ReasonKind.DepotFull] = told => $"The {told.At} is full: {told.Amount} of {told.Step.OutOf} Goods",
        [ReasonKind.NoHaulersWanted] = told => $"The {told.At} has 0 haulers",
        [ReasonKind.NoHaulers] = told => $"The {told.At} looks for {told.Amount} {(told.Amount == 1 ? "hauler" : "haulers")}, but no Worker near it is idle",
        [ReasonKind.NoWayThere] = told => $"Haulers find no way to the {told.At}",
        [ReasonKind.HaulersBusy] = told => $"The {told.At} has {(told.Amount == 1 ? "1 hauler, who is" : $"{told.Amount} haulers, all")} busy{(told.Step.Other.IsNone ? string.Empty : $" carrying to the {told.Other}")}",
        [ReasonKind.WaitsForLoad] = told => $"Haulers wait there for a whole load of {told.Good}",
        [ReasonKind.NoRoad] = told => $"No road joins the {told.At} and the {told.Other}",
        [ReasonKind.CrossingJammed] = told => $"Carts jam at the crossing by the {told.Other}",
        [ReasonKind.LineWithoutCarts] = told => $"The line from the {told.At} to the {told.Other} has no Cart",
        [ReasonKind.CartWithoutPuller] = _ => "A Cart has no Worker to pull it",
        [ReasonKind.CartBroken] = _ => "A Cart is broken: it takes a Worker and a Cart Yard with the Goods to mend it",
        [ReasonKind.CartInTheWay] = _ => "A Cart that can't go on blocks the road",
        [ReasonKind.KeepReached] = told => $"The {told.At} keeps its last {told.Amount} {told.Good}",
        [ReasonKind.CartComes] = told => $"A Cart brings {told.Good} next",
        [ReasonKind.GoesByLine] = told => $"{told.Good} goes on a line from the {told.At} to the {told.Other}",
        [ReasonKind.CartFindsNoRoad] = _ => "A Cart finds no road to where it has to go",
        [ReasonKind.HaulerComes] = told => $"A hauler of the {told.At} takes it next",
        [ReasonKind.NoPower] = told => $"The {told.At} has no power",
        [ReasonKind.NoPylonNear] = told => $"No Pylon near enough to the {told.At}",
        [ReasonKind.CircuitIsOff] = told => $"The {PowerText.NameOf((PowerCircuit)told.Amount)} circuit is off: the circuits before it take all the power",
        [ReasonKind.GeneratorStopped] = told => $"The {told.At} makes no power",
        [ReasonKind.CutFromGenerator] = told => $"No wires lead from the {told.Other} to the {told.At}",
        [ReasonKind.NoGenerator] = _ => "You have no Generator that runs",
        [ReasonKind.NeedsColdStart] = told => $"The {told.At} is out: {told.Amount} of {told.Step.OutOf} Workers sent to its wheel",
        [ReasonKind.Brownout] = told => $"The {told.At} gets {told.Amount}% of its power, like all on the {PowerText.NameOf((PowerCircuit)told.Step.OutOf)} circuit",
        [ReasonKind.WasteUnwanted] = told => $"The {told.At} takes no more waste ({told.Amount} of {told.Step.OutOf}): use the {told.Good}, or mark a Waste heap near it",
        [ReasonKind.CrewRests] = told => $"The crew of the {told.At} rests for {told.Amount} s more after a long shift",
        [ReasonKind.CrewStartsLate] = told => $"People grumble: the crew of the {told.At} starts in {told.Amount} s",
        [ReasonKind.BillLacks] = told => $"The Bill on the {told.At} still wants {told.Amount} {told.Good}",
        [ReasonKind.NoFood] = told => told.Amount > 0 ? $"The food lasts only {told.Amount} s more" : "Nobody has anything to eat: people work slower, and no new ones come",
        [ReasonKind.NoCare] = told => told.Step.Other.IsNone ? $"{told.Amount} of {told.Step.OutOf} had no {told.Good} in time, and you have no building that uses it on them"
            : $"{told.Amount} of {told.Step.OutOf} had no {told.Good} in time at the {told.Other}: they work slower, and some stop if it goes on",
        [ReasonKind.WaitsOutStorm] = _ => "Nobody carries it until the Storm has passed",
        [ReasonKind.SwitchedOff] = _ => "You switched off all power",
        [ReasonKind.RobotInTheWay] = _ => "A flat Robot lies in the way of a Cart",
        [ReasonKind.RobotsFlat] = told => $"{told.Amount} of {told.Step.OutOf} Workers are flat: give them some charge",
        [ReasonKind.RobotsCharge] = told => $"{told.Amount} of {told.Step.OutOf} Workers are away to charge",
        [ReasonKind.NothingToStudy] = told => $"The {told.At} has nothing to study: pick a technology",
        [ReasonKind.NoStrangePlace] = told => $"No strange place near the {told.At} is left to look at: have its crew carry it to one",
        [ReasonKind.FaultyPattern] = told => told.Step.Other == told.Step.At ? $"The {told.At} is badly damaged, and that stops every building of its pattern: repair it"
            : $"Another {told.Other} is badly damaged, and a fault in one is a fault in all: repair it",
        [ReasonKind.CrewNextDoor] = told => $"The crew it shares with the {told.Other} works there",
        [ReasonKind.FallsIn] = told => $"The {told.At} has no {told.Good} left: without any it is lost for good in {told.Amount} s",
        [ReasonKind.LinkBrings] = told => $"{told.Good} comes over from the {told.At} next",
        [ReasonKind.GoesByLink] = told => $"{told.Good} goes over from the {told.At} to the {told.Other}",
        [ReasonKind.LinkLacksGood] = told => $"{told.Good} isn't among the Goods you picked for the {told.Other}",
        [ReasonKind.LinkEndClosed] = told => $"Nothing goes over yet: the {told.At} or the {told.Other} isn't finished, or is closed",
        [ReasonKind.BalloonGrounded] = _ => "The balloon stays on the ground until the Storm is over",
        [ReasonKind.BalloonShotDown] = told => $"The balloon was shot down: the next one flies in {told.Amount} s",
        [ReasonKind.PipeBeingDug] = told => $"The trench of the pipe is still open: {told.Amount} s more",
        [ReasonKind.Buried] = told => "It is buried: dig it out, or wait until the next Storm moves on what lies on it",
        [ReasonKind.GroundClosed] = told => $"Its ground is closed for {told.Amount} more seconds",
        [ReasonKind.PipeWithoutGood] = _ => "Nobody has chosen what the pipe is for",
        [ReasonKind.NoTools] = told => $"The {told.At} works without {told.Good}: none came to its In-tray",
    };

    private static readonly Dictionary<MatchOrderKind, string> _helps = new()
    {
        [MatchOrderKind.SetHaulers] = "Add a hauler",
        [MatchOrderKind.SetFirstCall] = "Give First call",
        [MatchOrderKind.Crew] = "Send someone in",
        [MatchOrderKind.Build] = "Send a Worker",
        [MatchOrderKind.AssignWorker] = "Send a Worker",
        [MatchOrderKind.Move] = "Send a Worker",
        [MatchOrderKind.Carry] = "Carry some over",
        [MatchOrderKind.SetLineCarts] = "Add a Cart",
        [MatchOrderKind.SetCartQueue] = "Make a Cart",
        [MatchOrderKind.PullCart] = "Send a Worker",
        [MatchOrderKind.SetKeep] = "Keep none",
        [MatchOrderKind.StockShelf] = "Pick it",
        [MatchOrderKind.PauseAutomaticFactory] = "Resume",
        [MatchOrderKind.PauseProductionBuilding] = "Resume",
        [MatchOrderKind.SetCircuit] = "Move to the Vital circuit",
        [MatchOrderKind.PushAside] = "Push it aside",
        [MatchOrderKind.SwitchPower] = "Switch it on",
        [MatchOrderKind.SetFront] = "Take it off the front",
        [MatchOrderKind.StartGenerator] = "Send Workers to the wheel",
    };

    public static bool HasTextFor(ReasonKind kind) => _texts.ContainsKey(kind);

    /// <summary><paramref name="step"/> in one sentence, with the names <paramref name="view"/> knows.</summary>
    public static string Of(ReasonStep step, MatchView view, MatchConfig? config) =>
        _texts.TryGetValue(step.Kind, out Func<Told, string>? text) ? text(new Told(step, view, config)) : "Something holds it up here";

    /// <summary>The cause of <paramref name="alarm"/>, and how many buildings wait for it when that is more than one.</summary>
    public static string Of(Alarm alarm, MatchView view, MatchConfig? config) =>
        alarm.Stopped.Count > 1 ? $"{Of(alarm.Cause, view, config)} ({alarm.Stopped.Count} stand still)" : Of(alarm.Cause, view, config);

    /// <summary>What a button that gives <paramref name="help"/> says.</summary>
    public static string OfHelp(MatchOrder help) => _helps.TryGetValue(help.Kind, out string? text) ? text : "Do something about it";
}

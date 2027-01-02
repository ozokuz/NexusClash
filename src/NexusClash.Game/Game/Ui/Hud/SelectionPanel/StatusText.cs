using System.Collections.Generic;
using Godot;
using NexusClash.Data;
using NexusClash.Entities.Units;
using NexusClash.Simulation.Combat;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Production;
using NexusClash.Simulation.Views;
using NexusClash.Match;
using NexusClash.Systems.Production;

namespace NexusClash.Ui.Hud.SelectionPanel;

/// <summary>
/// The words the selection panel shows for the status a <see cref="MatchView"/> carries as enums:
/// a Unit's activity and why it stopped, a Turret's state and an automatic factory's cycle.
/// </summary>
public static class StatusText
{
    /// <summary>"Gathering Wood", "Returning to Wood Station", "Attacking Worker", "Idle"…</summary>
    /// <param name="activity">What the Unit does.</param>
    /// <param name="weaponGood">The Good its weapon fires, which it may wait for.</param>
    public static string Activity(UnitActivity activity, DefinitionId? weaponGood, MatchConfig? config = null)
    {
        string? subject = activity.Subject is { } id ? MatchConfig.DisplayNameOf(id, config) : null;
        string? cargo = activity.Good is { } carried ? GoodsOf(config).GetDisplayName(carried) : null;
        string? job = activity.Job is { } trained ? MatchConfig.DisplayNameOf(trained, config) : null;
        return activity.Kind switch
        {
            UnitActivityKind.Moving => "Moving",
            UnitActivityKind.OpeningGlade => "Opening a Glade",
            UnitActivityKind.ShuttingGladeGate => "Shutting a gate",
            UnitActivityKind.ListeningAtGlade => "Listening at a Glade",
            UnitActivityKind.Surveying => $"Survey party with {cargo ?? "a cart"}",
            UnitActivityKind.ForcingGlade => "Using force in a Glade",
            UnitActivityKind.Called => "Listening to something in a Glade. Any Order brings it back",
            UnitActivityKind.CarryingBurden => "Carrying something heavy out of a Glade",
            UnitActivityKind.WaitingAtGlade => "Survey party at the Glade",
            UnitActivityKind.AttackMoving => "Attack-moving",
            UnitActivityKind.MovingToDeposit => cargo != null ? $"Moving to {cargo} Deposit" : "Moving to Deposit",
            UnitActivityKind.MovingToPile => cargo != null ? $"Moving to gather {cargo}" : "Moving to a pile",
            UnitActivityKind.Gathering => cargo != null ? $"Gathering {cargo}" : "Gathering",
            UnitActivityKind.DeliveringCargo => subject != null && cargo != null ? $"Delivering {cargo} to {subject}" : "Delivering cargo",
            UnitActivityKind.ReturningCargo => subject != null ? $"Returning to {subject}" : "Returning cargo",
            UnitActivityKind.Unloading => subject != null ? $"Unloading at {subject}" : "Unloading",
            UnitActivityKind.FetchingGoods => cargo != null && subject != null ? $"Fetching {cargo} from {subject}" : "Fetching Goods",
            UnitActivityKind.BringingGoods => cargo != null && subject != null ? $"Carrying {cargo} to {subject}" : "Carrying Goods",
            UnitActivityKind.WaitingToHaul => subject != null ? $"Hauls for the {subject}, nothing to carry now" : "Waiting for something to haul",
            UnitActivityKind.MovingToBuild => subject != null ? $"Moving to build {subject}" : "Moving to build",
            UnitActivityKind.Building => subject != null ? $"Building {subject}" : "Building",
            UnitActivityKind.PullingCart => "Pulling a Cart",
            UnitActivityKind.TakingCart => "Taking a Cart",
            UnitActivityKind.DrivingTakenCart => "Driving a taken Cart home",
            UnitActivityKind.MovingToCart => "Moving to a Cart",
            UnitActivityKind.Clearing when activity.ClearedPercent is int share => $"Clearing the ground: {share}% done",
            UnitActivityKind.Clearing => "Clearing the ground",
            UnitActivityKind.WaitingForGround => "Waiting on dry ground. Goes back to work by itself",
            UnitActivityKind.WorkingOnRoad => "Working on the road",
            UnitActivityKind.EmptyingCatcher => subject != null ? $"Emptying the {subject}" : "Emptying a catcher",
            UnitActivityKind.StartingGenerator => subject != null ? $"Starting the {subject} by its wheel" : "Starting a Generator",
            UnitActivityKind.Attacking => subject != null ? $"Attacking {subject}" : "Attacking",
            UnitActivityKind.Rearming => "Rearming",
            UnitActivityKind.FetchingSupply => subject != null ? $"Fills its Pack at the {subject}" : "Goes to fill its Pack",
            UnitActivityKind.WaitingForAmmo => CombatUnitLogic.FormatWaiting(weaponGood, config?.Goods),
            UnitActivityKind.MovingToRetrain => job != null ? $"Moving to Retrain as {job}" : "Moving to Retrain",
            UnitActivityKind.WaitingToRetrain => job != null ? $"Waiting to Retrain as {job}" : "Waiting to Retrain",
            UnitActivityKind.Repairing => subject != null ? $"Repairing {subject}" : "Repairing",
            UnitActivityKind.MovingToCrew when activity.Subject is { } home && (config?.Buildings ?? BuildingCatalog.Default).Find(home) is { IsHeroHome: true }
                => $"Going into {subject} to heal",
            UnitActivityKind.MovingToCrew => subject != null ? $"Moving to crew {subject}" : "Moving to crew",
            UnitActivityKind.MovingToStake => subject != null ? $"Going to stake ground for {subject}" : "Going to stake ground",
            UnitActivityKind.PullingStake => "Going to pull out a stake",
            UnitActivityKind.Racing => "Running to the Trader with a bill",
            UnitActivityKind.DeliveringToEvent => cargo != null ? $"Bringing {cargo} to a Map event" : "Fetching Goods for a Map event",
            UnitActivityKind.MovingToEvent => cargo != null ? $"Carrying {cargo} home from a Map event" : "Going to a Map event",
            UnitActivityKind.AttendingEvent => "Staying at a Map event",
            UnitActivityKind.MovingAsEnvoy => $"Taking {cargo} to a settlement as your envoy",
            UnitActivityKind.StayingAsEnvoy => "Speaking for you at a settlement",
            UnitActivityKind.WaitingInLine => "Waiting for its turn at the Trader",
            UnitActivityKind.MovingToSteal => subject != null ? $"Moving to steal from {subject}" : "Moving to steal",
            UnitActivityKind.Stealing => subject != null ? $"Stealing from {subject}" : "Stealing",
            UnitActivityKind.WaitingToSteal => subject != null ? $"Waiting for its turn at {subject}" : "Waiting for its turn to steal",
            UnitActivityKind.CarryingStolenGoods => cargo == null ? "Carrying stolen Goods home" : subject != null ? $"Carrying stolen {cargo} to {subject}" : $"Carrying stolen {cargo}: nowhere to bring it",
            UnitActivityKind.Stripping => subject != null ? $"Taking {subject} apart" : "Taking a Construction site apart",
            UnitActivityKind.GoingInside => subject != null ? $"Going into the {subject}, out of the Storm" : "Going inside, out of the Storm",
            UnitActivityKind.WaitingForPlace => "Looks for a place inside",
            UnitActivityKind.GoingToProtest => subject != null ? $"Walked out, on the way to the {subject}" : "Walked out",
            UnitActivityKind.Protesting => "Walked out, and waits for what they asked for",
            UnitActivityKind.MovingToCharge => subject != null ? $"Going to charge at {subject}" : "Going to charge",
            UnitActivityKind.WaitingToCharge => subject != null ? $"Waiting to charge at {subject}" : "Waiting to charge",
            UnitActivityKind.Charging => "Charging",
            UnitActivityKind.Flat => "Flat: stands here until another gives it some charge",
            UnitActivityKind.MovingToRobot => "Going to a Robot",
            UnitActivityKind.PushingRobot => "Pushing a Robot out of the way",
            UnitActivityKind.WaitingToCarryRobot => "Waiting for a second one to carry the Robot",
            UnitActivityKind.CarryingRobot => "Carrying a Robot home",
            UnitActivityKind.Resting => "Rests after a long shift",
            UnitActivityKind.MovingToMeal => subject != null ? $"Going to eat at the {subject}" : "Going to look for something to eat",
            UnitActivityKind.Eating => "Having a meal",
            UnitActivityKind.MovingToCare => subject != null ? $"Going to be looked after at the {subject}" : "Going to be looked after",
            UnitActivityKind.GettingCare => "Being looked after",
            UnitActivityKind.Seized => "Stopped here for lack of care: goes on by itself once its Side does better",
            UnitActivityKind.MovingToBed => subject != null ? $"Hurt, on the way to a bed in the {subject}" : "Hurt, on the way to a bed",
            UnitActivityKind.RestingHurt => "Hurt, and rests here: no bed to go to",
            UnitActivityKind.FetchingWounded => "Running to one of the wounded",
            UnitActivityKind.CarryingWounded => subject != null ? $"Carrying one of the wounded to the {subject}" : "Carrying one of the wounded",
            UnitActivityKind.CarryingLaboratory => "Carries the Field Laboratory with another",
            UnitActivityKind.Escorting => "Walking along with a convoy",
            UnitActivityKind.CarryingAlong => subject != null ? $"Taking a load along to the {subject}" : "Taking a load along",
            UnitActivityKind.MovingToAir => subject != null ? $"Going back to the {subject} for air" : "Going back for air",
            UnitActivityKind.FillingTank => "Filling its tank with air",
            _ => "Idle",
        };
    }

    /// <summary>What a neutral Unit does with itself, one line; empty for any other Unit.</summary>
    public static string Goal(NeutralGoalKind? goal) => goal switch
    {
        NeutralGoalKind.Stand => "Stands here, even when attacked",
        NeutralGoalKind.WalkRoute => "Walks its route",
        NeutralGoalKind.Wander => "Wanders around here",
        NeutralGoalKind.Guard => "Guards this area and attacks who comes near",
        NeutralGoalKind.Flee => "Runs away from who comes near",
        NeutralGoalKind.Carry => "Carries Goods and drops them when it dies",
        NeutralGoalKind.Retaliate => "Attacks only who attacks it",
        NeutralGoalKind.Return => "On its way home into its Glade",
        NeutralGoalKind.Follow => "Goes after what was taken out of its Glade, and strikes who has it",
        NeutralGoalKind.Visit => "On a visit: the buildings beside it stand still while it stays",
        NeutralGoalKind.GuardFor => "Guards this area against everybody but those it is grateful to",
        _ => string.Empty,
    };

    /// <summary>Why a Combat unit stopped; empty when it did not.</summary>
    public static string Stop(CombatStop stop, DefinitionId? weaponGood, string? rearmBuilding, MatchConfig? config = null) =>
        CombatUnitLogic.FormatStop(stop, weaponGood, rearmBuilding, config?.Goods);

    private static MatchGoods GoodsOf(MatchConfig? config) => config?.Goods ?? MatchGoods.Shipped;

    /// <summary>"Firing at Worker  •  Stockpile Ammo: 12", "Ready  •  …", "No Ammo in Stockpile"; an ally's Turret shows no Stockpile. One that <paramref name="hasTray"/> fires what lies there.</summary>
    public static string Turret(TurretView turret, DefinitionId? weaponGood, MatchConfig? config = null, bool hasTray = false)
    {
        string good = weaponGood is { } fired ? GoodsOf(config).GetDisplayName(fired) : "Goods";
        string none = hasTray ? $"No {good} in its tray" : $"No {good} in Stockpile";
        if (turret.ShotsLeft is int shots)
        {
            string loaded = $"{shots} {(shots == 1 ? "shot" : "shots")} left";
            return turret.Target is { } at ? $"Firing at {MatchConfig.DisplayNameOf(at, config)}  •  {loaded}" : $"Ready  •  {loaded}";
        }

        if (turret.StockpileAmmo is not int stockpile)
        {
            return turret.OutOfAmmo ? none
                : turret.Target is { } aimed ? $"Firing at {MatchConfig.DisplayNameOf(aimed, config)}" : "Ready";
        }

        if (stockpile <= 0)
        {
            return none;
        }

        string left = hasTray ? $"{good} here: {stockpile}" : $"Stockpile {good}: {stockpile}";
        return turret.Target is { } target ? $"Firing at {MatchConfig.DisplayNameOf(target, config)}  •  {left}" : $"Ready  •  {left}";
    }

    /// <summary>What is done to a Unit now, one line; empty when nothing is.</summary>
    /// <param name="unit">What the viewer sees of it.</param>
    /// <param name="job">What it is now, for one with another job for a while.</param>
    public static string Conditions(UnitView unit, string job)
    {
        (UnitConditionFlags Flags, string Text)[] texts =
        [
            (UnitConditionFlags.Stunned, "Stunned"),
            (UnitConditionFlags.Silenced, "Silenced: can't use abilities"),
            (UnitConditionFlags.Armoured, $"Armour {unit.Armour}"),
            (UnitConditionFlags.MovesFaster | UnitConditionFlags.AttacksFaster, "Moves and attacks faster"),
            (UnitConditionFlags.MovesFaster, "Moves faster"),
            (UnitConditionFlags.AttacksFaster, "Attacks faster"),
            (UnitConditionFlags.MovesSlower | UnitConditionFlags.AttacksSlower, "Moves and attacks slower"),
            (UnitConditionFlags.MovesSlower, "Moves slower"),
            (UnitConditionFlags.AttacksSlower, "Attacks slower"),
            (UnitConditionFlags.DealsMoreDamage, "Deals more damage"),
            (UnitConditionFlags.DealsLessDamage, "Deals less damage"),
            (UnitConditionFlags.TakesLessDamage, "Takes less damage"),
            (UnitConditionFlags.TakesMoreDamage, "Takes more damage"),
            (UnitConditionFlags.Marked, "Marked"),
            (UnitConditionFlags.Challenged, "In a duel: can only attack its opponent"),
            (UnitConditionFlags.Taunted, "Taunted: must attack the Hero near it"),
            (UnitConditionFlags.IgnoresNextHit, "Ignores the next hit"),
            (UnitConditionFlags.Undying, "Can't fall below 1 HP"),
            (UnitConditionFlags.SurvivesStrike, "Survives its next strike"),
            (UnitConditionFlags.SeesLess, $"Sees only {unit.SightLimit:0.#} m"),
            (UnitConditionFlags.Blocking, "Blocks every shot"),
            (UnitConditionFlags.Mustered, $"{job} for a while"),
            (UnitConditionFlags.WorksFaster, "Works faster"),
            (UnitConditionFlags.Wall, "Stands as a wall"),
            (UnitConditionFlags.Drumming, "Drumming"),
            (UnitConditionFlags.OnGuard, "On guard: turns the next hit away"),
            (UnitConditionFlags.CarriesStolenGoods, "Carries stolen Goods"),
            (UnitConditionFlags.Hungry, "Hungry: works slower until it eats"),
            (UnitConditionFlags.Pulled, "Dragged away"),
            (UnitConditionFlags.Pushed, "Pushed away"),
            (UnitConditionFlags.Leaping, "Leaping"),
            (UnitConditionFlags.Flat, "Flat battery"),
            (UnitConditionFlags.Seized, "Seized: standing still"),
            (UnitConditionFlags.Posted, "Has a post: eats for two and can't Retrain"),
            (UnitConditionFlags.Shorn, "Shorn: its coat grows back after the next Storm"),
            (UnitConditionFlags.Hurt, "Hurt: walks slowly and does no work until it has rested"),
        ];
        UnitConditionFlags left = unit.Conditions;
        List<string> parts = [];
        foreach ((UnitConditionFlags flags, string text) in texts)
        {
            if (left.HasFlag(flags))
            {
                parts.Add(text);
                left &= ~flags;
            }
        }

        return string.Join("  •  ", parts);
    }

    /// <summary>"Near its buildings: +25% damage, -20% damage taken"; empty when the Unit gets nothing there or stands elsewhere.</summary>
    public static string HomeGround(UnitView unit, HomeGroundRecord? home) => home != null && unit.Conditions.HasFlag(UnitConditionFlags.OnHomeGround)
        ? $"Near its buildings: +{Mathf.RoundToInt((home.DamageFactor - 1f) * 100f)}% damage, -{Mathf.RoundToInt((1f - home.DamageTakenFactor) * 100f)}% damage taken"
        : string.Empty;

    /// <summary>What its Crank and Heroes' abilities do to a building now, one line; empty when nothing does.</summary>
    /// <param name="closed">What a world calls a building that stands on closed ground or is buried.</param>
    public static string Conditions(BuildingConditionFlags conditions, string closed = "Under water: does nothing until the ground is dry")
    {
        List<string> parts = [];
        if (conditions.HasFlag(BuildingConditionFlags.OnClosedGround))
        {
            parts.Add(closed);
        }

        if (conditions.HasFlag(BuildingConditionFlags.OnStilts))
        {
            parts.Add("On stilts");
        }

        if (conditions.HasFlag(BuildingConditionFlags.Stripped))
        {
            parts.Add("A Hero is taking it apart");
        }

        if (conditions.HasFlag(BuildingConditionFlags.Broken))
        {
            parts.Add("Broken: does no work until it is back at full HP");
        }

        if (conditions.HasFlag(BuildingConditionFlags.HeldUp))
        {
            parts.Add("Something out of a Glade keeps it from working for a while");
        }

        if (conditions.HasFlag(BuildingConditionFlags.ClosedForTier))
        {
            parts.Add("It grows: stores nothing, heals nobody, shelters nobody");
        }

        if (conditions.HasFlag(BuildingConditionFlags.Kicked))
        {
            parts.Add("Cranked by a Hero: works faster, loses no HP");
        }
        else if (conditions.HasFlag(BuildingConditionFlags.Cranked))
        {
            parts.Add("Cranked: works faster, loses HP, explodes at 0 HP");
        }

        if (conditions.HasFlag(BuildingConditionFlags.ExtraNeighbours))
        {
            parts.Add("Counts more neighbours");
        }

        if (conditions.HasFlag(BuildingConditionFlags.Spoiled))
        {
            parts.Add("Its next batch is counterfeit");
        }

        if (conditions.HasFlag(BuildingConditionFlags.Bursting))
        {
            parts.Add("Works faster");
        }

        if (conditions.HasFlag(BuildingConditionFlags.Resting))
        {
            parts.Add("Rests, does no work");
        }

        if (conditions.HasFlag(BuildingConditionFlags.Braced))
        {
            parts.Add("Braced: loses no HP, does no work");
        }

        if (conditions.HasFlag(BuildingConditionFlags.TiredField))
        {
            parts.Add("Tired land: small harvests until it has rested");
        }

        if (conditions.HasFlag(BuildingConditionFlags.Frozen))
        {
            parts.Add(conditions.HasFlag(BuildingConditionFlags.Cold) ? "Frozen shut: does no work until a fire warms it" : "Frozen shut, but it is warm now: it thaws");
        }
        else if (conditions.HasFlag(BuildingConditionFlags.Cold))
        {
            parts.Add("Cold: works slowly, and soon freezes shut");
        }

        return string.Join("  •  ", parts);
    }

    /// <summary>"Land 40% tired" for a field that isn't rested; empty for any other building.</summary>
    public static string Land(float? tiredness) => tiredness is > 0f and float tired ? $"Land {Mathf.CeilToInt(tired * 100f)}% tired" : string.Empty;

    /// <summary>"Folded up, opens in 12 s" for a building that moves; empty for any other. One that waits for people to go away has no time left.</summary>
    public static string Folded(FoldingView? folding) => folding is null ? string.Empty
        : folding.SecondsLeft > 0f ? $"Folded up, opens in {Mathf.CeilToInt(folding.SecondsLeft)} s" : "Folded up, somebody is in the way";

    /// <summary>"Leaves in 12 s" for a building that stands only for a while; empty for any other.</summary>
    public static string LeavesIn(float? seconds) => seconds is float left ? $"Leaves in {Mathf.CeilToInt(left)} s" : string.Empty;

    /// <summary>What a finished building does for its Side's Unit cap: "Housing 4  •  Next Worker in 12s"; empty when it neither houses nor brings anyone.</summary>
    /// <param name="housing">How many Units it has room for.</param>
    /// <param name="arrivals">Its countdown; null when it brings nobody or the viewer may not know it.</param>
    public static string Housing(int housing, ArrivalView? arrivals, MatchConfig? config = null)
    {
        string room = housing > 0 ? $"Housing {housing}" : string.Empty;
        if (arrivals == null)
        {
            return room;
        }

        string unit = MatchConfig.DisplayNameOf(arrivals.Unit, config);
        string next = arrivals.LacksFood ? $"No food, so no new {unit} comes"
            : arrivals.IsAtUnitCap
            ? $"Unit cap reached, next {unit} waits"
            : $"Next {unit} in {Mathf.CeilToInt(arrivals.RemainingSeconds)}s";
        return room.Length > 0 ? $"{room}  •  {next}" : next;
    }

    /// <summary>How long a recipe's cycle takes: "every 6s", "every 6.5s".</summary>
    public static string CycleTime(float seconds) => $"every {seconds:0.#}s";

    /// <summary>"1 Wood + 2 Ore → 3 Metal", or "2 Coal" for a fire, which makes no Goods.</summary>
    private static string Recipe(FactoryRecipeRecord recipe, MatchGoods goods) =>
        recipe.Outputs.IsEmpty ? goods.Format(recipe.Inputs) : $"{goods.Format(recipe.Inputs)} → {goods.Format(recipe.Outputs)}";

    /// <summary>What a factory does in a cycle of <paramref name="recipe"/>: "Producing 2 Metal", or "Burning 2 Coal".</summary>
    public static string Working(FactoryRecipeRecord recipe, MatchGoods goods) =>
        recipe.Outputs.IsEmpty ? $"Burning {goods.Format(recipe.Inputs)}" : $"Producing {goods.Format(recipe.Outputs)}";

    /// <summary>What a factory gets ready for: "Switching to 1 Wood + 2 Ore → 3 Metal (12s left)"; empty when it isn't switching.</summary>
    public static string Switching(RecipeSwitchView? switching, MatchDefinitions? definitions, MatchGoods goods)
    {
        if (switching == null)
        {
            return string.Empty;
        }

        string to = definitions != null && definitions.TryGetRecipe(switching.Recipe, out FactoryRecipeRecord? recipe)
            ? $"Switching to {Recipe(recipe, goods)}"
            : "Switching recipe";
        return $"{to} ({Mathf.CeilToInt(switching.SecondsLeft)}s left)";
    }

    /// <summary>An automatic factory's cycle: "Producing 2 Metal  40% (3.0s left)", "Paused", "No crew", "No power", "Waiting: …", "Idle".</summary>
    public static string AutomaticFactory(FactoryView factory, FactoryRecipeRecord? recipe, MatchGoods goods)
    {
        int pct = Mathf.RoundToInt(factory.Progress * 100f);
        if (factory.Block == ProductionBlock.Switching)
        {
            return factory.IsPaused ? "Switching recipe, then paused" : "Switching recipe";
        }

        if (factory.Block == ProductionBlock.Closed)
        {
            return factory.IsPaused ? "Closed, then paused" : "Closed";
        }

        if (factory.IsPaused)
        {
            return factory.IsProducing ? $"Paused ({pct}%)" : "Paused";
        }

        if (factory.Block == ProductionBlock.NoCrew)
        {
            return factory.IsProducing ? $"No crew ({pct}%)" : "No crew";
        }

        if (factory.Block == ProductionBlock.CrewResting)
        {
            return factory.IsProducing ? $"The crew rests ({pct}%)" : "The crew rests";
        }

        if (factory.Block == ProductionBlock.CrewNextDoor)
        {
            return factory.IsProducing ? $"The crew is next door ({pct}%)" : "The crew is next door";
        }

        if (factory.Block is ProductionBlock.NoPower or ProductionBlock.FireOut)
        {
            string why = factory.Block == ProductionBlock.NoPower ? "No power" : "The fire is out";
            return factory.IsProducing ? $"{why} ({pct}%)" : why;
        }

        if (factory.IsProducing && recipe is { } producing)
        {
            return $"{Working(producing, goods)}  {pct}% ({factory.RemainingSeconds:0.0}s left)";
        }

        string reason = ProductionStatusText.Format(factory.Block, factory.Missing, goods);
        return Standing(reason);
    }

    /// <summary>What a factory that runs no cycle says for <paramref name="reason"/>: "Waiting for 2 Ore", "Waiting: Under construction", or "Idle" without one.</summary>
    public static string Standing(string reason) =>
        string.IsNullOrEmpty(reason) ? "Idle" : reason.StartsWith("Waiting", System.StringComparison.Ordinal) ? reason : $"Waiting: {reason}";
}

using System.Collections.Generic;
using Godot;
using NexusClash.Entities.Buildings;
using NexusClash.Entities.Robots;
using NexusClash.Match;

namespace NexusClash.Systems.Bot;

/// <summary>
/// Single-difficulty Bot that plays through the exact same placement,
/// Stockpile, production, order, sight, and NavMesh rules as the human player.
/// </summary>
public sealed partial class BotController : Node
{
    [Export] private SideId controlledSide = SideId.Orange;
    [Export] private float decisionInterval;

    private readonly BotPlacementPlanner placement = new();
    private readonly BotEconomyDirector economy;
    private readonly BotCombatDirector combat = new();

    [Export] private MatchController? boundMatch;
    private bool subscribedToMatch;
    private bool botEnabled = true;
    private float decisionAccumulator;
    private float matchElapsedSeconds;
    private Building? pendingHqDamage;

    public BotController()
    {
        economy = new BotEconomyDirector(placement);
    }

    public SideId ControlledSide => controlledSide;
    public IReadOnlyList<Robot> ReserveRobots => combat.ReserveRobots;
    public IReadOnlyList<Robot> AttackGroup => combat.AttackGroup;
    public float MatchElapsedSeconds => matchElapsedSeconds;
    public float FirstAttackLaunchSeconds => combat.FirstAttackLaunchSeconds;
    public int LaunchCount => combat.LaunchCount;
    public bool HasFullReserve => combat.HasFullReserve(boundMatch?.Config ?? MatchController.FindFor(this)?.Config);
    public bool FallbackTimerRunning => combat.FallbackTimerRunning;
    public float FallbackTimerElapsed => combat.FallbackTimerElapsed;
    public bool IsHqRecallActive => combat.IsHqRecallActive;
    public bool IsAwaitingRegroup => combat.IsAwaitingRegroup;
    public BotOpeningStage OpeningStage => economy.OpeningStage;
    public bool BotEnabled => botEnabled;

    public void SetBotEnabled(bool enabled)
    {
        botEnabled = enabled;
        if (enabled)
        {
            BindMatch(boundMatch ?? MatchController.FindFor(this));
        }
        else
        {
            UnbindMatch();
        }
    }

    public void ConfigureSide(SideId side, MatchController? match = null)
    {
        controlledSide = side;
        ResetState();
        if (botEnabled)
        {
            BindMatch(match ?? MatchController.FindFor(this));
        }
        else
        {
            boundMatch = match ?? MatchController.FindFor(this);
        }
    }

    public void ResetState()
    {
        decisionAccumulator = 0f;
        matchElapsedSeconds = 0f;
        pendingHqDamage = null;
        placement.Reset();
        economy.Reset();
        combat.Reset();
    }

    public override void _EnterTree()
    {
        if (botEnabled)
        {
            BindMatch(boundMatch ?? MatchController.FindFor(this));
        }
    }

    public override void _ExitTree()
    {
        UnbindMatch();
    }

    /// <summary>
    /// Advances the Bot by one simulation tick of <paramref name="tickSeconds"/>; it decides once
    /// its decision interval has passed.
    /// </summary>
    public void AdvanceTick(float tickSeconds, MatchController match)
    {
        if (!botEnabled || !match.IsInitialized || match.HasMatchEnded || tickSeconds <= 0f)
        {
            return;
        }

        if (!subscribedToMatch)
        {
            BindMatch(match);
        }

        if (pendingHqDamage != null)
        {
            Building hq = pendingHqDamage;
            pendingHqDamage = null;
            if (GodotObject.IsInstanceValid(hq))
            {
                combat.OnHqDamaged(controlledSide, match, hq, matchElapsedSeconds);
            }
        }

        decisionAccumulator += tickSeconds;
        float configuredInterval = decisionInterval > 0f
            ? decisionInterval
            : BotQueries.ResolveTuning(match.Config).DecisionInterval;
        float interval = Mathf.Max(0.05f, configuredInterval);
        if (decisionAccumulator >= interval)
        {
            float step = decisionAccumulator;
            decisionAccumulator = 0f;
            TickBot(step, match);
        }
    }

    public void TickBot(float deltaTime, MatchController? match = null)
    {
        if (!botEnabled)
        {
            return;
        }

        MatchController? controller = match ?? boundMatch ?? MatchController.FindFor(this);
        if (controller == null || !controller.IsInitialized || controller.Config == null || controller.HasMatchEnded)
        {
            return;
        }

        if (boundMatch != controller || !subscribedToMatch)
        {
            BindMatch(controller);
        }

        if (deltaTime > 0f)
        {
            matchElapsedSeconds += deltaTime;
            combat.AdvanceTimers(deltaTime);
        }

        SideState side = controller.GetSide(controlledSide);
        if (side == null || side.HQ == null || !GodotObject.IsInstanceValid(side.HQ) || !side.HQ.IsAlive)
        {
            return;
        }

        combat.PruneDead();
        KeepAutoRearmOn(controller, side, autoRearmOffRobots);
        economy.DeconstructDepletedStations(controller, side);
        economy.TickEconomyAndConstruction(controlledSide, controller, side, combat.HasFullReserve(controller.Config));
        economy.TickWorkers(controller, side);
        economy.TickRobotProduction(controller, side, combat.HasFullReserve(controller.Config));
        combat.TickCombatAndDefense(controlledSide, controller, side, deltaTime, matchElapsedSeconds);
    }

    private void BindMatch(MatchController? match)
    {
        if (match == null)
        {
            return;
        }

        if (boundMatch == match && subscribedToMatch)
        {
            return;
        }

        UnbindMatch();
        boundMatch = match;
        boundMatch.HqDamaged += HandleHqDamaged;
        subscribedToMatch = true;
    }

    private void UnbindMatch()
    {
        if (boundMatch != null && subscribedToMatch)
        {
            boundMatch.HqDamaged -= HandleHqDamaged;
        }

        subscribedToMatch = false;
    }

    private void HandleHqDamaged(Building hq, int damage)
    {
        if (!botEnabled || hq == null || !GodotObject.IsInstanceValid(hq) || hq.Side != controlledSide || damage <= 0)
        {
            return;
        }

        MatchController? controller = boundMatch ?? MatchController.FindFor(this);
        if (controller == null || controller.HasMatchEnded)
        {
            return;
        }

        // Damage lands while the tick advances Robots and buildings; the Bot answers in its own step
        // of the same tick, so every Bot order is recorded in the Bot step (ADR 0009).
        if (controller.IsInTick)
        {
            pendingHqDamage = hq;
            return;
        }

        combat.OnHqDamaged(controlledSide, controller, hq, matchElapsedSeconds);
    }
}

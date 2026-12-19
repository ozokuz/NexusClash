using System.Collections.Generic;
using Godot;
using NexusClash.Entities.Buildings;
using NexusClash.Entities.Robots;
using NexusClash.Match;
using NexusClash.Simulation;

namespace NexusClash.Systems.Bot;

/// <summary>
/// Single-difficulty Bot that plays through the exact same placement,
/// Stockpile, production, order, sight, and NavMesh rules as the human player.
/// </summary>
public sealed partial class BotController : Node
{
    [Export] private SideId _controlledSide = SideId.Orange;
    [Export] private float _decisionInterval;

    private readonly BotPlacementPlanner _placement = new();
    private readonly BotEconomyDirector _economy;
    private readonly BotCombatDirector _combat = new();

    [Export] private MatchController? _boundMatch;
    private bool _subscribedToMatch;
    private bool _botEnabled = true;
    private float _decisionAccumulator;
    private float _matchElapsedSeconds;
    private Building? _pendingHqDamage;

    public BotController()
    {
        _economy = new BotEconomyDirector(_placement);
    }

    public SideId ControlledSide => _controlledSide;
    public IReadOnlyList<Robot> ReserveRobots => _combat.ReserveRobots;
    public IReadOnlyList<Robot> AttackGroup => _combat.AttackGroup;
    public float MatchElapsedSeconds => _matchElapsedSeconds;
    public float FirstAttackLaunchSeconds => _combat.FirstAttackLaunchSeconds;
    public int LaunchCount => _combat.LaunchCount;
    public bool HasFullReserve => _combat.HasFullReserve(_boundMatch?.Config ?? MatchController.FindFor(this)?.Config);
    public bool FallbackTimerRunning => _combat.FallbackTimerRunning;
    public float FallbackTimerElapsed => _combat.FallbackTimerElapsed;
    public bool IsHqRecallActive => _combat.IsHqRecallActive;
    public bool IsAwaitingRegroup => _combat.IsAwaitingRegroup;
    public BotOpeningStage OpeningStage => _economy.OpeningStage;
    public bool BotEnabled => _botEnabled;

    public void SetBotEnabled(bool enabled)
    {
        _botEnabled = enabled;
        if (enabled)
        {
            BindMatch(_boundMatch ?? MatchController.FindFor(this));
        }
        else
        {
            UnbindMatch();
        }
    }

    public void ConfigureSide(SideId side, MatchController? match = null)
    {
        _controlledSide = side;
        ResetState();
        if (_botEnabled)
        {
            BindMatch(match ?? MatchController.FindFor(this));
        }
        else
        {
            _boundMatch = match ?? MatchController.FindFor(this);
        }
    }

    public void ResetState()
    {
        _decisionAccumulator = 0f;
        _matchElapsedSeconds = 0f;
        _pendingHqDamage = null;
        _placement.Reset();
        _economy.Reset();
        _combat.Reset();
    }

    public override void _EnterTree()
    {
        if (_botEnabled)
        {
            BindMatch(_boundMatch ?? MatchController.FindFor(this));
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
        if (!_botEnabled || !match.IsInitialized || match.HasMatchEnded || tickSeconds <= 0f)
        {
            return;
        }

        if (!_subscribedToMatch)
        {
            BindMatch(match);
        }

        if (_pendingHqDamage != null)
        {
            Building hq = _pendingHqDamage;
            _pendingHqDamage = null;
            if (GodotObject.IsInstanceValid(hq))
            {
                _combat.OnHqDamaged(_controlledSide, match, hq, _matchElapsedSeconds);
            }
        }

        _decisionAccumulator += tickSeconds;
        float configuredInterval = _decisionInterval > 0f
            ? _decisionInterval
            : BotQueries.ResolveTuning(match.Config).DecisionInterval;
        float interval = Mathf.Max(0.05f, configuredInterval);
        if (_decisionAccumulator >= interval)
        {
            float step = _decisionAccumulator;
            _decisionAccumulator = 0f;
            TickBot(step, match);
        }
    }

    public void TickBot(float deltaTime, MatchController? match = null)
    {
        if (!_botEnabled)
        {
            return;
        }

        MatchController? controller = match ?? _boundMatch ?? MatchController.FindFor(this);
        if (controller == null || !controller.IsInitialized || controller.Config == null || controller.HasMatchEnded)
        {
            return;
        }

        if (_boundMatch != controller || !_subscribedToMatch)
        {
            BindMatch(controller);
        }

        if (deltaTime > 0f)
        {
            _matchElapsedSeconds += deltaTime;
            _combat.AdvanceTimers(deltaTime);
        }

        SideState side = controller.GetSide(_controlledSide);
        if (side == null || side.HQ == null || !GodotObject.IsInstanceValid(side.HQ) || !side.HQ.IsAlive)
        {
            return;
        }

        _combat.PruneDead();
        KeepAutoRearmOn(controller, side, _autoRearmOffRobots);
        _economy.DeconstructDepletedStations(controller, side);
        _economy.TickEconomyAndConstruction(_controlledSide, controller, side, _combat.HasFullReserve(controller.Config));
        _economy.TickWorkers(controller, side);
        _economy.TickRobotProduction(controller, side, _combat.HasFullReserve(controller.Config));
        _combat.TickCombatAndDefense(_controlledSide, controller, side, deltaTime, _matchElapsedSeconds);
    }

    private void BindMatch(MatchController? match)
    {
        if (match == null)
        {
            return;
        }

        if (_boundMatch == match && _subscribedToMatch)
        {
            return;
        }

        UnbindMatch();
        _boundMatch = match;
        _boundMatch.HqDamaged += HandleHqDamaged;
        _subscribedToMatch = true;
    }

    private void UnbindMatch()
    {
        if (_boundMatch != null && _subscribedToMatch)
        {
            _boundMatch.HqDamaged -= HandleHqDamaged;
        }

        _subscribedToMatch = false;
    }

    private void HandleHqDamaged(Building hq, int damage)
    {
        if (!_botEnabled || hq == null || !GodotObject.IsInstanceValid(hq) || hq.Side != _controlledSide || damage <= 0)
        {
            return;
        }

        MatchController? controller = _boundMatch ?? MatchController.FindFor(this);
        if (controller == null || controller.HasMatchEnded)
        {
            return;
        }

        // Damage lands while the tick advances Robots and buildings; the Bot answers in its own step
        // of the same tick, so every Bot order is recorded in the Bot step (ADR 0009).
        if (controller.IsInTick)
        {
            _pendingHqDamage = hq;
            return;
        }

        _combat.OnHqDamaged(_controlledSide, controller, hq, _matchElapsedSeconds);
    }
}

using System.Threading.Tasks;
using Godot;
using NexusClash.App;
using NexusClash.Player;
using NexusClash.Simulation.MapGeneration;
using NexusClash.Systems.Construction;
using NexusClash.Systems.FogOfWar;
using NexusClash.Systems.Lan;
using NexusClash.Systems.Replays;
using NexusClash.Ui.Hud;
using NexusClash.Ui.Screens;
using NexusClash.World;
using NexusClash.World.MapGeneration;
using NexusClash.World.Storm;
using NexusClash.Simulation.Replays;
using ReplayRecorder = NexusClash.Systems.Replays.ReplayRecorder;

namespace NexusClash.Match;

/// <summary>
/// Runtime root for Game/Match/nav_scene.tscn: owns the authored match-lifetime service nodes,
/// generates the Map from the current Match settings and Map seed, builds it with lighting, and
/// wires MatchFlowController and ArenaHudController. It records the match as a Replay, or plays
/// <see cref="SceneRoutes.CurrentReplay"/> in the Spectator view.
/// </summary>
public sealed partial class NavSceneRoot : Node3D
{
    [Export] public MatchRulesResource? MatchRules { get; set; }
    [Export] private MatchController? _matchController;
    [Export] private FogOfWarSystem? _fogOfWar;
    [Export] private BuildingPlacementController? _placementController;
    [Export] private HumanPlayerInput? _playerInput;
    [Export] private MatchFlowController? _matchFlow;
    [Export] private ArenaHudController? _hud;
    [Export] private ReplayRecorder? _replayRecorder;
    [Export] private ReplayPlayer? _replayPlayer;
    [Export] private ShockWeather? _shockWeather;
    [Export] private StormWeather? _stormWeather;

    public ArenaBuildResult? Arena { get; private set; }

    /// <summary>Why the Map couldn't be generated, when <see cref="Arena"/> stayed null; otherwise empty.</summary>
    public string MapFailureReason { get; private set; } = string.Empty;
    public MatchController MatchController => _matchController ?? Arena!.MatchController;
    public FogOfWarSystem FogOfWar => _fogOfWar ?? Arena!.FogOfWar;
    public BuildingPlacementController PlacementController => _placementController ?? Arena!.PlacementController;
    public HumanPlayerInput PlayerInput => _playerInput ?? Arena!.PlayerInput;
    public NexusClashAudio? Audio => NexusClashAudio.From(this);
    public MatchFlowController? MatchFlow => _matchFlow;
    public ArenaHudController? Hud => _hud;
    public ReplayRecorder? ReplayRecorder => _replayRecorder;
    public ReplayPlayer? ReplayPlayer => _replayPlayer;
    public ShockWeather? ShockWeather => _shockWeather;
    public StormWeather? StormWeather => _stormWeather;

    /// <summary>Instances nav_scene.tscn (the authored match scene <see cref="SceneRoutes"/> loads).</summary>
    public static NavSceneRoot Instantiate()
    {
        return ResourceCache.Load<PackedScene>(SceneRoutes.MatchScenePath).Instantiate<NavSceneRoot>();
    }

    public override void _Ready()
    {
        GameSettings.From(this)?.ApplyAll();
        BuildMatchScene(initializeMatch: true);
    }

    /// <summary>Has the Map of the match that <see cref="SceneRoutes"/> is about to load generated on another thread. Null when it is there already.</summary>
    public static Task? GenerateMapAhead() => ArenaBuilder.GenerateMapAhead(ConfigOf(SceneRoutes.CurrentReplay?.PlaybackSettings() ?? SceneRoutes.CurrentMatchSettings));

    private static MatchConfig ConfigOf(MatchSettings settings, MatchRulesResource? given = null)
    {
        MatchRulesResource rules = given ?? MatchConfig.LoadDefaultRules();
        var config = MatchConfig.FromRules(rules);
        settings.ApplyTo(config, rules);
        return config;
    }

    public void BuildMatchScene(bool initializeMatch = true)
    {
        if (Arena != null)
        {
            return;
        }

        Replay? replay = SceneRoutes.CurrentReplay;
        if (replay != null && ReplayPlayer.WhyUnplayable(replay) is { Length: > 0 } problem)
        {
            GD.PushError(problem);
            replay = null;
        }

        MatchSettings settings = replay?.PlaybackSettings() ?? SceneRoutes.CurrentMatchSettings;
        MatchConfig config = ConfigOf(settings, MatchRules);

        MapGenerationResult generated = ArenaBuilder.TryGenerateMap(config);
        if (!generated.Succeeded)
        {
            // Match setup keeps Start disabled for such settings (#108); this guards debug overrides.
            MapFailureReason = MapFailureText.For(generated);
            GD.PushError($"Map generation failed for seed {config.MapSeed}: {MapFailureReason}");
            return;
        }

        if (replay != null && _matchController != null && _replayPlayer != null)
        {
            _replayPlayer.Load(replay, _matchController);
        }

        Arena = ArenaBuilder.BuildArena(
            this,
            config: config,
            initializeMatch: initializeMatch,
            existingMatchController: _matchController,
            existingFogOfWar: _fogOfWar,
            existingPlacementController: _placementController,
            existingPlayerInput: _playerInput,
            map: generated.Map);

        _shockWeather?.Begin(Arena.Environment);
        _stormWeather?.Begin(Arena.Environment);
        _matchController = Arena.MatchController;
        _fogOfWar = Arena.FogOfWar;
        _placementController = Arena.PlacementController;
        _playerInput = Arena.PlayerInput;

        if (_matchFlow == null)
        {
            _matchFlow = MatchFlowController.Instantiate();
            AddChild(_matchFlow);
        }
        _matchFlow.BindPlacementController(Arena.PlacementController);
        _matchFlow.BindMatch(Arena.MatchController);

        if (_hud == null)
        {
            _hud = ArenaHudController.Instantiate();
            AddChild(_hud);
        }
        _hud.BindMatch(Arena.MatchController);
        _hud.BindMatchFlow(_matchFlow);
        if (Arena.MatchController.IsInitialized && Arena.MatchController.IsSpectating)
        {
            _hud.BindSpectating(Arena.MatchController);
        }
        else if (Arena.MatchController.IsInitialized)
        {
            _hud.BindSideState(Arena.MatchController.GetSide(Arena.MatchController.LocalSide));
        }
        if (Arena.MatchController.IsInitialized)
        {
            _hud.BindPlayback(Arena.MatchController);
        }

        if (_replayPlayer != null && _replayPlayer.IsPlaying)
        {
            _hud.BindReplay(_replayPlayer);
        }
        else
        {
            _replayRecorder?.Begin(Arena.MatchController, settings);
        }

        _matchFlow.BindReplayRecorder(_replayRecorder);
        _hud.BindPlacementController(Arena.PlacementController);
        _hud.BindInput(Arena.PlayerInput);

        var lan = LanSession.From(this);
        if (lan != null && lan.IsLanMatch)
        {
            lan.NotifyLocalArenaLoaded();
        }
    }
}

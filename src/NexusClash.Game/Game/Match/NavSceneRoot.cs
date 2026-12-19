using Godot;
using NexusClash.App;
using NexusClash.Player;
using NexusClash.Systems.Bot;
using NexusClash.Systems.Construction;
using NexusClash.Systems.FogOfWar;
using NexusClash.Systems.Lan;
using NexusClash.Systems.Replays;
using NexusClash.Ui.Hud;
using NexusClash.Ui.Screens;
using NexusClash.World;
using NexusClash.World.MapGeneration;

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
    [Export] private MatchController? matchController;
    [Export] private FogOfWarSystem? fogOfWar;
    [Export] private BotController? botController;
    [Export] private BuildingPlacementController? placementController;
    [Export] private HumanPlayerInput? playerInput;
    [Export] private MatchFlowController? matchFlow;
    [Export] private ArenaHudController? hud;
    [Export] private ReplayRecorder? replayRecorder;
    [Export] private ReplayPlayer? replayPlayer;

    public ArenaBuildResult? Arena { get; private set; }

    /// <summary>Why the Map couldn't be generated, when <see cref="Arena"/> stayed null; otherwise empty.</summary>
    public string MapFailureReason { get; private set; } = string.Empty;
    public MatchController MatchController => matchController ?? Arena!.MatchController;
    public FogOfWarSystem FogOfWar => fogOfWar ?? Arena!.FogOfWar;
    public BotController BotController => botController ?? Arena!.BotController;
    public BuildingPlacementController PlacementController => placementController ?? Arena!.PlacementController;
    public HumanPlayerInput PlayerInput => playerInput ?? Arena!.PlayerInput;
    public NexusClashAudio? Audio => NexusClashAudio.From(this);
    public MatchFlowController? MatchFlow => matchFlow;
    public ArenaHudController? Hud => hud;
    public ReplayRecorder? ReplayRecorder => replayRecorder;
    public ReplayPlayer? ReplayPlayer => replayPlayer;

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

        MatchSettings settings = replay?.PlaybackSettings ?? SceneRoutes.CurrentMatchSettings;
        MatchRulesResource rules = MatchRules ?? MatchConfig.LoadDefaultRules();
        var config = MatchConfig.FromRules(rules);
        settings.ApplyTo(config, rules);
        MapGenerationResult generated = MapGenerator.Generate(config.MapSettings, config.MapSeed, MapGenerationRules.FromConfig(config));
        if (!generated.Succeeded)
        {
            // Match setup keeps Start disabled for such settings (#108); this guards debug overrides.
            MapFailureReason = generated.FailureReason;
            GD.PushError($"Map generation failed for seed {config.MapSeed}: {generated.FailureReason}");
            return;
        }

        if (replay != null && matchController != null && replayPlayer != null)
        {
            replayPlayer.Load(replay, matchController);
        }

        Arena = ArenaBuilder.BuildArena(
            this,
            config: config,
            initializeMatch: initializeMatch,
            existingMatchController: matchController,
            existingFogOfWar: fogOfWar,
            existingBotController: botController,
            existingPlacementController: placementController,
            existingPlayerInput: playerInput,
            map: generated.Map);

        matchController = Arena.MatchController;
        fogOfWar = Arena.FogOfWar;
        botController = Arena.BotController;
        placementController = Arena.PlacementController;
        playerInput = Arena.PlayerInput;

        if (matchFlow == null)
        {
            matchFlow = MatchFlowController.Instantiate();
            AddChild(matchFlow);
        }
        matchFlow.BindPlacementController(Arena.PlacementController);
        matchFlow.BindMatch(Arena.MatchController);

        if (hud == null)
        {
            hud = ArenaHudController.Instantiate();
            AddChild(hud);
        }
        hud.BindMatch(Arena.MatchController);
        hud.BindMatchFlow(matchFlow);
        if (Arena.MatchController.IsInitialized && Arena.MatchController.IsSpectating)
        {
            hud.BindSpectating(Arena.MatchController);
        }
        else if (Arena.MatchController.IsInitialized)
        {
            hud.BindSideState(Arena.MatchController.GetSide(Arena.MatchController.LocalSide));
        }
        if (Arena.MatchController.IsInitialized)
        {
            hud.BindPlayback(Arena.MatchController);
        }

        if (replayPlayer != null && replayPlayer.IsPlaying)
        {
            hud.BindReplay(replayPlayer);
        }
        else
        {
            replayRecorder?.Begin(Arena.MatchController, settings);
        }

        matchFlow.BindReplayRecorder(replayRecorder);
        hud.BindPlacementController(Arena.PlacementController);
        hud.BindInput(Arena.PlayerInput);

        var lan = LanSession.From(this);
        if (lan != null && lan.IsLanMatch)
        {
            lan.NotifyLocalArenaLoaded();
        }
    }
}

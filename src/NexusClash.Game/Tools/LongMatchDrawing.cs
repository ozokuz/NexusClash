using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using Godot;
using NexusClash.App;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.MapGeneration;
using NexusClash.Simulation.Replays;
using NexusClash.Systems.Replays;

namespace NexusClash.Tools;

/// <summary>
/// Plays the Replay of a large Long match that tools/measure_long_match_drawing.py had the profiler record, as a Spectator
/// who sees everything, and prints what a frame costs while it is paused, at normal speed and at 4x.
/// </summary>
public sealed partial class LongMatchDrawing : Node
{
    private const double SettleSeconds = 3.0;
    private const double MeasuredSeconds = 12.0;

    private static readonly float[] _speeds = [0f, 1f, 4f];

    private readonly List<double> _frames = [];
    private MatchController _match = null!;
    private int _step = -1;
    private double _elapsed;
    private double _renderCpu;
    private double _renderGpu;
    private long _firstTick;
    private long _lastFrame;

    public override void _Ready()
    {
        Replay recorded = ReplayCodec.Decode(File.ReadAllBytes(Argument("replay")));
        // Its own settings, not those of whoever measures.
        ParityShotStaging.PrepareCapture(ProjectSettings.GlobalizePath("user://long_match_drawing.cfg"), Argument("quality"));
        MatchSettings settings = MatchSettings.Default with
        {
            Mode = recorded.Header.Mode!.Value,
            Environment = recorded.Header.Environment!.Value,
            Format = MatchFormat.FreeForAllFour,
            Seats = MatchSeats.DefaultFor(MatchFormat.FreeForAllFour),
            MapSeed = 4242,
        };
        settings = settings with
        {
            Map = settings.Fit(settings.Map with { Shape = MapShape.Square, Width = 192, Depth = 192, ElevationLevels = 2, ElevationCoverage = 30, ObstacleDensity = 15 }),
        };
        ReplayHeader made = GameReplays.NewHeader(
            settings, MatchFormats.Sides(settings.Format), DateTime.UtcNow, recorded.Header.LengthTicks, finished: false, winner: null, recorded.Header.EndReason);

        SceneRoutes.SceneChanger = _ => { };
        SceneRoutes.LoadReplay(recorded.WithHeader(recorded.Header with { Settings = made.Settings, GameVersion = made.GameVersion }));
        NavSceneRoot scene = GD.Load<PackedScene>(SceneRoutes.MatchScenePath).Instantiate<NavSceneRoot>();
        AddChild(scene);
        _match = scene.MatchController;
        scene.ReplayPlayer!.OutOfSync += () => GD.PushError("The Replay went out of sync, so what follows is worth nothing.");
        // The match before the first Keyframe can't be played, as its staging is in no Order.
        scene.ReplayPlayer.SeekTo(recorded.Keyframes[0].Tick);
        // Drawn at the size asked for, whatever the settings and the window manager make of the window.
        string[] sides = Argument("size").Split('x');
        Window window = GetWindow();
        window.ContentScaleMode = Window.ContentScaleModeEnum.Viewport;
        window.ContentScaleSize = new Vector2I(int.Parse(sides[0], CultureInfo.InvariantCulture), int.Parse(sides[1], CultureInfo.InvariantCulture));
        RenderingServer.ViewportSetMeasureRenderTime(GetViewport().GetViewportRid(), true);
        GD.Print($"Adapter: {RenderingServer.GetVideoAdapterName()}, {window.ContentScaleSize}");
        NextStep();
    }

    private static string Argument(string name) =>
        OS.GetCmdlineUserArgs().First(arg => arg.StartsWith($"--{name}=", StringComparison.Ordinal))[(name.Length + 3)..];

    public override void _Process(double delta)
    {
        long now = Stopwatch.GetTimestamp();
        double frame = Stopwatch.GetElapsedTime(_lastFrame, now).TotalMilliseconds;
        _lastFrame = now;
        _elapsed += delta;
        if (_elapsed < SettleSeconds)
        {
            _firstTick = _match.CurrentTick;
            return;
        }

        Rid viewport = GetViewport().GetViewportRid();
        _frames.Add(frame);
        _renderCpu += RenderingServer.ViewportGetMeasuredRenderTimeCpu(viewport) + RenderingServer.GetFrameSetupTimeCpu();
        _renderGpu += RenderingServer.ViewportGetMeasuredRenderTimeGpu(viewport);
        if (_elapsed >= SettleSeconds + MeasuredSeconds)
        {
            Report();
            NextStep();
        }
    }

    private void Report()
    {
        int count = _frames.Count;
        double[] sorted = [.. _frames.Order()];
        double ticks = _match.CurrentTick - _firstTick;
        GD.Print(FormattableString.Invariant(
            $"speed {_speeds[_step]}: {_frames.Average():0.0} ms a frame (p95 {sorted[(int)(count * 0.95)]:0.0}, worst {sorted[^1]:0.0}), {ticks / count:0.00} ticks a frame, {ticks / MeasuredSeconds:0} ticks/s, render CPU {_renderCpu / count:0.0} ms, GPU {_renderGpu / count:0.0} ms, {Performance.GetMonitor(Performance.Monitor.RenderTotalDrawCallsInFrame)} draw calls, {Performance.GetMonitor(Performance.Monitor.RenderTotalPrimitivesInFrame)} primitives, {Performance.GetMonitor(Performance.Monitor.ObjectNodeCount)} nodes, {_match.LastView?.Units.Count} Units drawn"));
    }

    private void NextStep()
    {
        _step++;
        if (_step == _speeds.Length)
        {
            GetTree().Quit();
            return;
        }

        _match.SetPlaybackPaused(_speeds[_step] == 0f);
        _match.SetPlaybackSpeed(_speeds[_step] == 0f ? 1f : _speeds[_step]);
        _elapsed = _renderCpu = _renderGpu = 0.0;
        _frames.Clear();
        _lastFrame = Stopwatch.GetTimestamp();
    }
}

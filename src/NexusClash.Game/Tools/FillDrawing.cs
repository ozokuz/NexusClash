using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using Godot;
using NexusClash.App;
using NexusClash.Match;
using NexusClash.Player;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.MapGeneration;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.World;

namespace NexusClash.Tools;

/// <summary>
/// Plays a match of Bots with an army of each Side marching to and fro, on a Standard Map or the largest, as shipped or with a dense fill (<see cref="FillStaging"/>), and prints what a
/// frame costs from the height a match starts at, from as high as a player gets and with the whole Map in view. tools/measure_fill_drawing.py runs it.
/// </summary>
public sealed partial class FillDrawing : Node
{
    private const double SettleSeconds = 2.0;
    private const int MapSeed = 309841;
    private const int LargestSide = 192;
    private const int StandardPieces = 550;
    private const int LargestPieces = 2150;
    private const int Marchers = 40;
    private const int WarmUpTicks = 20 * TickRate.TicksPerSecond;
    private const int MarchTicks = 8 * TickRate.TicksPerSecond;

    private static readonly string[] _views = ["start", "high", "whole Map"];

    private readonly List<double> _frames = [];
    private readonly Dictionary<SideId, EntityId[]> _armies = [];
    private MatchController _match = null!;
    private RtsCameraController _camera = null!;
    private int _step = -1;
    private long _marchedAt = long.MinValue;
    private double _elapsed;
    private double _measuredSeconds;
    private double _renderCpu;
    private double _renderGpu;
    private long _lastFrame;

    public override void _Ready()
    {
        ParityShotStaging.PrepareCapture(ProjectSettings.GlobalizePath("user://fill_drawing.cfg"), Argument("quality"));
        _measuredSeconds = double.Parse(Argument("seconds"), CultureInfo.InvariantCulture);
        DefinitionId world = new(Argument("world"));
        bool isLargest = Argument("map") == "largest";
        bool isFilled = Argument("fill") == "dense";
        MatchFormat format = isLargest ? MatchFormat.FreeForAllFour : MatchFormat.OneVsOne;
        MatchSettings settings = MatchSettings.Default with { Environment = world, Format = format, MapSeed = MapSeed };
        settings = PresetLibrary.BuiltIn.ApplyMapPreset(settings with { Seats = MatchSeats.DefaultFor(format) }, isLargest ? "Highlands" : "Standard");
        settings = PresetLibrary.BuiltIn.ApplyMode(settings, new DefinitionId(isLargest ? "long_combined" : "short_combat"));
        MapSettings map = settings.Fit(settings.Map);
        settings = settings with { Map = isLargest ? settings.Fit(map with { Width = LargestSide, Depth = LargestSide }) : map };
        SceneRoutes.SceneChanger = _ => { };
        SceneRoutes.UseMatchSettings(settings);
        SceneRoutes.EventSeed = 1;

        var scene = NavSceneRoot.Instantiate();
        scene.MatchRules = isFilled ? FillStaging.Rules(world) : null;
        AddChild(scene);
        _match = scene.MatchController;
        _camera = scene.Arena!.CameraController;
        _camera.SetProcess(false);
        scene.FogOfWar.ToggleFullMapReveal();
        int pieces = isFilled ? FillStaging.Plant(_match, isLargest ? LargestPieces : StandardPieces) : 0;
        foreach (SideId side in _match.Sides)
        {
            Vector3 hq = _match.GetHq(side)!.GlobalPosition;
            _armies[side] = [.. Enumerable.Range(0, Marchers).Select(i => _match.SpawnUnit(side, UnitIds.CombatRobot, hq.Lerp(Vector3.Zero, 0.25f) + new Vector3((i % 8) - 4f, 0f, (i / 8) - 2f)).Id)];
        }

        while (_match.CurrentTick < WarmUpTicks)
        {
            March();
            _match.RunTicks(1);
        }

        string[] sides = Argument("size").Split('x');
        Window window = GetWindow();
        window.ContentScaleMode = Window.ContentScaleModeEnum.Viewport;
        window.ContentScaleSize = new Vector2I(int.Parse(sides[0], CultureInfo.InvariantCulture), int.Parse(sides[1], CultureInfo.InvariantCulture));
        RenderingServer.ViewportSetMeasureRenderTime(GetViewport().GetViewportRid(), true);
        GD.Print($"{Argument("world")}, {Argument("map")} Map, {_match.Deposits.Count} Deposits of which {pieces} are the fill, {Argument("quality")} quality, {window.ContentScaleSize}, {RenderingServer.GetVideoAdapterName()}");
        NextStep();
    }

    private static string Argument(string name) =>
        OS.GetCmdlineUserArgs().First(arg => arg.StartsWith($"--{name}=", StringComparison.Ordinal))[(name.Length + 3)..];

    public override void _Process(double delta)
    {
        March();
        long now = Stopwatch.GetTimestamp();
        double frame = Stopwatch.GetElapsedTime(_lastFrame, now).TotalMilliseconds;
        _lastFrame = now;
        _elapsed += delta;
        if (_elapsed < SettleSeconds)
        {
            return;
        }

        Rid viewport = GetViewport().GetViewportRid();
        _frames.Add(frame);
        _renderCpu += RenderingServer.ViewportGetMeasuredRenderTimeCpu(viewport) + RenderingServer.GetFrameSetupTimeCpu();
        _renderGpu += RenderingServer.ViewportGetMeasuredRenderTimeGpu(viewport);
        if (_elapsed >= SettleSeconds + _measuredSeconds)
        {
            Report();
            NextStep();
        }
    }

    /// <summary>Sends every army to the middle of the Map and back.</summary>
    private void March()
    {
        long turn = _match.CurrentTick / MarchTicks;
        if (turn == _marchedAt)
        {
            return;
        }

        _marchedAt = turn;
        foreach ((SideId side, EntityId[] army) in _armies)
        {
            Vector3 hq = _match.Simulation!.Buildings.First(building => building.Side == side).Position.ToGodot();
            _match.Submit(MatchOrder.GroupMove(MatchOrderKind.Move, side, army, (hq * (turn % 2 == 0 ? 0.3f : 0.75f)).ToNumerics(), 1.6f, 0.5f));
        }
    }

    private void Report()
    {
        int count = _frames.Count;
        double[] sorted = [.. _frames.Order()];
        GD.Print(FormattableString.Invariant(
            $"  {_views[_step]}: {_frames.Average():0.0} ms a frame (p95 {sorted[(int)(count * 0.95)]:0.0}, worst {sorted[^1]:0.0}), render CPU {_renderCpu / count:0.0} ms, GPU {_renderGpu / count:0.0} ms, {Performance.GetMonitor(Performance.Monitor.RenderTotalDrawCallsInFrame)} draw calls, {Performance.GetMonitor(Performance.Monitor.RenderTotalPrimitivesInFrame)} primitives, {Performance.GetMonitor(Performance.Monitor.ObjectNodeCount)} nodes, {_match.LastView?.Units.Count} Units"));
    }

    private void NextStep()
    {
        _step++;
        if (_step == _views.Length)
        {
            GetTree().Quit();
            return;
        }

        if (_step == 2)
        {
            WorldLookStaging.LookFromHighUp(GetChild<NavSceneRoot>(0));
        }
        else
        {
            _camera.CenterOn(_match.GetHq(SideId.Cyan)!.GlobalPosition * 0.5f);
            _camera.ApplyZoomDelta(_step == 0 ? 0f : -100f);
        }

        _elapsed = _renderCpu = _renderGpu = 0.0;
        _frames.Clear();
        _lastFrame = Stopwatch.GetTimestamp();
    }
}

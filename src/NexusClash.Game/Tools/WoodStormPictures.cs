using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using NexusClash.Entities.Deposits;
using NexusClash.Match;
using NexusClash.Player;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Views;
using NexusClash.Simulation.Weather;
using NexusClash.World;
using NexusClash.World.Storm;

namespace NexusClash.Tools;

/// <summary>
/// Saves pictures of a Storm over the woods of the largest Map (<see cref="FillStaging"/>), to look at after a change to the lee or to fire: the marks of the lee beside a wood in the Omen and
/// in the Storm, trees that burn, and the gap they leave. It also prints how long the marks take to draw anew. Run it with --out, a folder, and --quality.
/// </summary>
public sealed partial class WoodStormPictures : Node
{
    /// <summary>Strong enough for most trees that burn to fall.</summary>
    private const int StormNumber = 11;

    /// <summary>How many Storms are tried for a fire of <see cref="Wanted"/> trees that somebody sees.</summary>
    private const int MostStorms = 8;

    private const int Wanted = 4;

    private NavSceneRoot _scene = null!;
    private MatchController _match = null!;
    private RtsCameraController _camera = null!;

    public override void _Ready()
    {
        ParityShotStaging.PrepareCapture(ProjectSettings.GlobalizePath($"user://wood_storm_{Time.GetUnixTimeFromSystem():0}.cfg"), Argument("quality"));
        _scene = FillStaging.Open(this, new DefinitionId("forest_world"), isLargest: true, isFilled: true);
        _match = _scene.MatchController;
        _match.SetBotEnabled(false);
        _camera = _scene.Arena!.CameraController;
        _camera.SetProcess(false);
        TakeAll();
    }

    private static string Argument(string name) =>
        OS.GetCmdlineUserArgs().First(arg => arg.StartsWith($"--{name}=", StringComparison.Ordinal))[(name.Length + 3)..];

    private async void TakeAll()
    {
        try
        {
            Vector3 hq = _match.GetHq(SideId.Cyan)!.GlobalPosition;
            Deposit[] near = [.. _match.Deposits.Where(deposit => deposit.IsPartOfFill && deposit.Good.Value == "wood" && deposit.GlobalPosition.DistanceTo(hq) < 60f)];

            SpawnWatchers(near);
            _match.RunTicks(2);
            TimeTheMarks("In the Calm");
            MatchStaging.SetWeather(_match, WeatherPhase.Omen, 20f, StormNumber);
            _match.RunTicks(2);
            Vector3 beside = BesideAWood(near);
            _camera.CenterOn(beside);
            _scene.StormWeather!.Advance(6f);
            await Take("lee_omen");
            TimeTheMarks("In the Omen");
            _match.RunTicks(22 * TickRate.TicksPerSecond);
            _scene.StormWeather.Advance(6f);
            await Take("lee_storm");

            List<EntityId> most = [];
            for (int number = StormNumber; number < StormNumber + MostStorms && most.Count < Wanted; number++)
            {
                SpawnWatchers(near);
                MatchStaging.SetWeather(_match, WeatherPhase.Storm, 149f, number);
                for (int tick = 0; tick < 140 * TickRate.TicksPerSecond && most.Count < Wanted; tick++)
                {
                    _match.RunTicks(1);
                    most = LargestFire();
                }
            }

            Vector3 middle = most.Select(id => _match.LastView!.Deposits.First(deposit => deposit.Id == id).Position.ToGodot()).Aggregate((sum, each) => sum + each) / most.Count;
            _camera.CenterOn(middle);
            await Take("fire");
            GD.Print($"{most.Count} trees burn, {_scene.GetNode<TreeFires>("%TreeFires").Burning.Count()} drawn");
            _camera.ApplyZoomDelta(100f);
            await Take("fire_near");
            _camera.ApplyZoomDelta(-7f);
            for (int tick = 0; tick < 60 * TickRate.TicksPerSecond && Burning().Any(most.Contains); tick++)
            {
                _match.RunTicks(1);
            }

            await Take("gap");
        }
        catch (Exception problem)
        {
            GD.PushError(problem.ToString());
        }

        GetTree().Quit();
    }

    private IEnumerable<EntityId> Burning() => _match.LastView!.Deposits.Where(deposit => deposit.IsBurning).Select(deposit => deposit.Id);

    /// <summary>Someone has to see a fire for it to be shown.</summary>
    private void SpawnWatchers(Deposit[] near)
    {
        for (int i = 0; i < near.Length; i += Mathf.Max(1, near.Length / 40))
        {
            _match.SpawnUnit(SideId.Cyan, UnitIds.CombatRobot, near[i].GlobalPosition);
        }
    }

    /// <summary>The trees that burn round one of them.</summary>
    private List<EntityId> LargestFire()
    {
        DepositView[] burning = [.. _match.LastView!.Deposits.Where(deposit => deposit.IsBurning)];
        return burning.Select(tree => burning.Where(other => (other.Position - tree.Position).Length() < 9f).Select(other => other.Id).ToList()).MaxBy(fire => fire.Count) ?? [];
    }

    /// <summary>A place with much marked ground and trees round it.</summary>
    private Vector3 BesideAWood(Deposit[] near)
    {
        IReadOnlySet<int> cells = _scene.GetNode<World.Cover.LeeOverlay>("%LeeOverlay").Ground.Cells;
        Vector3[] marked = [.. cells.Select(cell => _match.Cover!.Map.CenterOf(cell).ToGodot())];
        return near.Where((_, i) => i % 5 == 0).Select(tree => tree.GlobalPosition).MaxBy(tree => marked.Count(cell => cell.DistanceTo(tree) < 10f));
    }

    private void TimeTheMarks(string when)
    {
        World.Cover.LeeOverlay overlay = _scene.GetNode<World.Cover.LeeOverlay>("%LeeOverlay");
        List<double> with = [];
        List<double> without = [];
        foreach (Deposit tree in _match.Deposits.Where(deposit => deposit.IsPartOfFill && !deposit.IsDepleted).Take(30).ToArray())
        {
            without.Add(OneTick());
            _match.Simulation!.ExtractFromDeposit(tree.Id, 100000);
            with.Add(OneTick());
        }

        GD.Print($"{when} a tick and its view: {without.Order().ElementAt(15):0.0} ms, {with.Order().ElementAt(15):0.0} ms (most {with.Max():0.0}) when a tree fell; {overlay.Ground.Cells.Count} cells marked");
    }

    private double OneTick()
    {
        var watch = Stopwatch.StartNew();
        _match.RunTicks(1);
        return watch.Elapsed.TotalMilliseconds;
    }

    private async Task Take(string name)
    {
        for (int i = 0; i < 90; i++)
        {
            await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        }

        using Image picture = GetViewport().GetTexture().GetImage();
        picture.SaveJpg($"{Argument("out")}/{name}.jpg", 0.85f);
        GD.Print($"Saved {name}");
    }
}

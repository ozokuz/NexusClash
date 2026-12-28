using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using NexusClash.App;
using NexusClash.Entities.Deposits;
using NexusClash.Match;
using NexusClash.Player;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.MapGeneration;
using NexusClash.World;
using NexusClash.World.Masses;

namespace NexusClash.Tools;

/// <summary>
/// Saves pictures of the rock fields of the Mineral Planet, to look at after a change to how a mass is drawn (<see cref="MassView"/>): a field beside an HQ, a way broken through one, a field beside a Cliff
/// and an Obstacle, and the whole Map; with --shots=play only what a player of --mode sees at the start and a little further on. Run it with --out, a folder, --mode, --quality, --seed and --shots. It also
/// prints how many squares each broken piece has built again, and how long that takes.
/// </summary>
public sealed partial class RockPictures : Node
{
    private NavSceneRoot _scene = null!;
    private MatchController _match = null!;
    private RtsCameraController _camera = null!;
    private MassView _mass = null!;
    private MapTerrain _terrain = null!;

    /// <summary>The cells under standing rock.</summary>
    private HashSet<int> _rock = [];

    public override void _Ready()
    {
        ParityShotStaging.PrepareCapture(ProjectSettings.GlobalizePath($"user://rock_pictures_{Time.GetUnixTimeFromSystem():0}.cfg"), Argument("quality", "medium"));
        var mode = new DefinitionId(Argument("mode", "short_combat"));
        bool isShortCombat = mode.Value == "short_combat";
        MatchSettings settings = MatchSettings.Default with { Environment = new DefinitionId("mineral_planet"), MapSeed = int.Parse(Argument("seed", "309841"), CultureInfo.InvariantCulture) };
        settings = PresetLibrary.BuiltIn.ApplyMode(PresetLibrary.BuiltIn.ApplyMapPreset(settings, "Standard"), mode);
        MapSettings map = settings.Fit(settings.Map);

        // The pictures of the field want a Cliff and Obstacles as well; a player's view is of the Map as it comes.
        settings = settings with { Map = isShortCombat && Argument("shots", "") != "play" ? map with { ElevationLevels = 1, ElevationCoverage = 18, ObstacleDensity = 60 } : map };
        SceneRoutes.SceneChanger = _ => { };
        SceneRoutes.UseMatchSettings(settings);
        SceneRoutes.EventSeed = 1;
        _scene = NavSceneRoot.Instantiate();
        AddChild(_scene);
        _match = _scene.MatchController;
        _match.SetBotEnabled(false);
        _camera = _scene.Arena!.CameraController;
        _camera.SetProcess(false);
        _mass = _match.DepositsContainer!.Mass!;
        _terrain = _scene.Arena.Map.Terrain;
        GD.Print($"Seen by {RenderingServer.GetVideoAdapterName()}");
        TakeAll();
    }

    private static string Argument(string name, string usual) =>
        OS.GetCmdlineUserArgs().FirstOrDefault(arg => arg.StartsWith($"--{name}=", StringComparison.Ordinal))?[(name.Length + 3)..] ?? usual;

    private async void TakeAll()
    {
        try
        {
            string shots = Argument("shots", "edge,canyon,compare,map");
            _match.RunTicks(2);
            Vector3 hq = _match.GetHq(SideId.Cyan)!.GlobalPosition;
            if (shots.Contains("play", StringComparison.Ordinal))
            {
                await Take("play_start");
                _scene.FogOfWar.ToggleFullMapReveal();
                _camera.CenterOn(hq * 0.45f);
                _camera.ApplyZoomDelta(-100f);
                await Take("play_high");
                WorldLookStaging.LookFromHighUp(_scene);
                _scene.Hud!.Visible = false;
                await Take("whole_map");
            }
            else
            {
                _scene.FogOfWar.ToggleFullMapReveal();
                _scene.Hud!.Visible = false;
                _match.RunTicks(1);
                LookAtRock();
                await TakeField(shots, hq);
            }
        }
        catch (Exception problem)
        {
            GD.PushError(problem.ToString());
        }

        GetTree().Quit();
    }

    private async Task TakeField(string shots, Vector3 hq)
    {
        if (shots.Contains("edge", StringComparison.Ordinal))
        {
            Vector3 wall = Border().Where(IsDeepNear).MinBy(at => at.DistanceTo(hq));
            Look(hq.Lerp(wall, 0.7f), 32f, wall - hq, 12f);
            await Take("1_field_beside_hq");
        }

        if (shots.Contains("canyon", StringComparison.Ordinal))
        {
            (Vector3 from, Vector3 to) = Chord(hq);
            Vector3 light = -_scene.Arena!.Environment.DirectionalLight.GlobalBasis.Z;
            if ((to - from).Dot(light) < 0f)
            {
                // With the light in the back, so that the walls of the cut are bright.
                (from, to) = (to, from);
            }

            Look((from + to) * 0.5f, 26f, to - from, 28f);
            await Take("2_before_the_cut");
            Break(from, to);
            LookAtRock();
            Vector3 aside = (to - from).Normalized().Cross(Vector3.Up);
            for (int i = 0; i < 6; i++)
            {
                _match.SpawnUnit(SideId.Cyan, i < 4 ? UnitIds.CombatRobot : UnitIds.Worker, from.Lerp(to, 0.12f + (i * 0.14f)) + (aside * ((i % 2) - 0.5f) * 1.1f));
            }

            _match.RunTicks(2);
            await Take("3_canyon");
            _camera.ApplyZoomDelta(3.4f);
            await Take("4_canyon_near");
        }

        if (shots.Contains("compare", StringComparison.Ordinal))
        {
            Look(BesideCliff(1f), 30f, new Vector3(0.3f, 0f, -1f), 0f);
            await Take("5_beside_cliff_and_obstacle");
            Look(BesideCliff(3f), 28f, new Vector3(-0.6f, 0f, 1f), 0f);
            await Take("5b_beside_cliff");
        }

        if (shots.Contains("map", StringComparison.Ordinal))
        {
            WorldLookStaging.LookFromHighUp(_scene);
            await Take("6_whole_map");
        }
    }

    /// <summary>Breaks every piece within reach of the way between two points, one by one, and prints what each costs to draw.</summary>
    private void Break(Vector3 from, Vector3 to)
    {
        _mass.BuildAll();
        List<double> took = [];
        List<int> built = [];
        Deposit[] pieces = [.. _match.Deposits.Where(piece => piece.IsPartOfFill && !piece.IsDepleted)];
        foreach (Deposit piece in pieces.Where(piece => Flat(Geometry3D.GetClosestPointToSegment(piece.GlobalPosition with { Y = from.Y }, from, to), piece.GlobalPosition) < 1.3f))
        {
            if (piece.IsDepleted)
            {
                continue;
            }

            MatchStaging.ClearGround(_match, piece.GlobalPosition, 0.1f);
            _match.RunTicks(1);
            int before = _mass.Builds;
            ulong start = Time.GetTicksUsec();
            _mass.BuildAll();
            took.Add((Time.GetTicksUsec() - start) / 1000.0);
            built.Add(_mass.Builds - before);
        }

        GD.Print($"RESULT {pieces.Count(piece => piece.IsDepleted)} pieces broken in {took.Count} turns: {built.Average():0.0} squares built again for each ({built.Max()} at most), {took.Average():0.00} ms ({took.Max():0.00} at most)");
    }

    // --- Where to look ---
    private void LookAtRock()
    {
        _rock = [];
        foreach (Deposit piece in _match.Deposits.Where(piece => piece.IsPartOfFill && !piece.IsDepleted))
        {
            _terrain.CellRange(piece.GlobalPosition.ToNumerics(), piece.FootprintSize.X * 0.5f, piece.FootprintSize.Y * 0.5f, out int minX, out int maxX, out int minZ, out int maxZ);
            for (int z = minZ; z <= maxZ; z++)
            {
                for (int x = minX; x <= maxX; x++)
                {
                    _rock.Add(_terrain.Index(x, z));
                }
            }
        }

        GD.Print($"{100.0 * _rock.Count / Enumerable.Range(0, _terrain.CellCount).Count(_terrain.IsInside):0.0} % of the Map is solid rock");
    }

    private bool IsRock(Vector3 at) => _terrain.TryWorldToCell(at.ToNumerics(), out int x, out int z) && _rock.Contains(_terrain.Index(x, z));

    private bool IsWellInside(Vector3 at, float margin) => Mathf.Abs(at.X) < (_match.MapSize.X * 0.5f) - margin && Mathf.Abs(at.Z) < (_match.MapSize.Y * 0.5f) - margin;

    private Vector3[] Border() => [.. _rock.Select(cell => _terrain.CellCenter(cell).ToGodot()).Where(at => new[] { Vector3.Left, Vector3.Right, Vector3.Forward, Vector3.Back }.Any(way => !IsRock(at + way)))];

    private bool IsDeepNear(Vector3 at) => IsWellInside(at, 9f)
        && Enumerable.Range(0, 16).Any(i => Enumerable.Range(1, 9).All(far => IsRock(at + (Vector3.Right.Rotated(Vector3.Up, i * Mathf.Tau / 16f) * far))));

    /// <summary>A straight way of 9 to 17 m through the rock near <paramref name="hq"/>, with open ground at both ends and rock on both sides.</summary>
    private (Vector3 From, Vector3 To) Chord(Vector3 hq)
    {
        (Vector3, Vector3) best = default;
        float least = float.MaxValue;
        foreach (Vector3 start in Border())
        {
            for (int turn = 0; turn < 24; turn++)
            {
                Vector3 step = Vector3.Forward.Rotated(Vector3.Up, turn * Mathf.Tau / 24f);
                float length = 1f;
                while (length < 20f && IsRock(start + (step * length)) && IsWellInside(start + (step * length), 2f))
                {
                    length += 0.5f;
                }

                bool isOpen = Enumerable.Range(1, 3).All(more => IsWellInside(start + (step * (length + more)), 2f) && !IsRock(start + (step * (length + more))) && !IsRock(start - (step * more)));
                if (length is < 10f or > 18f || !isOpen)
                {
                    continue;
                }

                Vector3 aside = step.Cross(Vector3.Up);
                int walls = Enumerable.Range(1, 8).Sum(i => new[] { -7f, -5f, -3f, 3f, 5f, 7f }.Count(far => IsRock(start + (step * length * i / 9f) + (aside * far))));
                float cost = (start.DistanceTo(hq) * 0.05f) - walls;
                if (cost < least)
                {
                    (best, least) = ((start - step, start + (step * (length + 1f))), cost);
                }
            }
        }

        return best;
    }

    /// <summary>Where rock, an Obstacle and a Cliff of the land are closest together.</summary>
    private Vector3 BesideCliff(float weight)
    {
        Vector3[] obstacles = [.. _scene.Arena!.Map.Obstacles.Select(obstacle => obstacle.GroundCenter.ToGodot())];
        Vector3[] cliffs = [.. Enumerable.Range(0, _terrain.CellCount).Where(cell => _terrain.XOf(cell) + 1 < _terrain.CellsX && _terrain.LevelAt(cell) != _terrain.LevelAt(cell + 1)).Select(cell => _terrain.CellCenter(cell).ToGodot())];
        return Border().Where(at => IsWellInside(at, 14f)).MinBy(at => obstacles.Min(obstacle => Flat(obstacle, at)) + (weight * cliffs.Select(cliff => Flat(cliff, at)).DefaultIfEmpty(0f).Min()));
    }

    private static float Flat(Vector3 a, Vector3 b) => new Vector2(a.X - b.X, a.Z - b.Z).Length();

    private void Look(Vector3 at, float distance, Vector3 towards, float aside)
    {
        _camera.ApplyRotationDelta(Mathf.RadToDeg(Mathf.Atan2(towards.X, towards.Z)) + aside - _camera.HeadingDegrees);
        _camera.ApplyZoomDelta((_camera.CurrentZoomDistance - distance) / 3f);
        _camera.CenterOn(at);
    }

    private async Task Take(string name)
    {
        _mass.BuildAll();
        for (int i = 0; i < 40; i++)
        {
            await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        }

        using Image picture = GetViewport().GetTexture().GetImage();
        picture.SaveJpg($"{Argument("out", ".")}/{Argument("mode", "short_combat")}_{name}.jpg", 0.88f);
        GD.Print($"Saved {name}");
    }
}

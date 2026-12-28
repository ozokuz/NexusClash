using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using NexusClash.Entities.Deposits;
using NexusClash.Entities.Units;
using NexusClash.Match;
using NexusClash.Player;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
using NexusClash.World;

namespace NexusClash.Tools;

/// <summary>
/// Saves pictures of a match in a dense fill (<see cref="FillStaging"/>), to look at after a change to how Deposits are drawn: a wood from near and far, Units of both Sides
/// and a building behind trees, the edge of the fog, the edge of the Map and the whole of it. Run it with --world, --map, --quality and --out, a folder.
/// </summary>
public sealed partial class FillPictures : Node
{
    private NavSceneRoot _scene = null!;
    private MatchController _match = null!;
    private RtsCameraController _camera = null!;

    public override void _Ready()
    {
        ParityShotStaging.PrepareCapture(ProjectSettings.GlobalizePath($"user://fill_pictures_{Time.GetUnixTimeFromSystem():0}.cfg"), Argument("quality"));
        _scene = FillStaging.Open(this, new DefinitionId(Argument("world")), Argument("map") == "largest", isFilled: true);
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
            Vector3 wood = Thickest(hq);
            foreach ((SideId side, float x) in new[] { (SideId.Cyan, -2.5f), (SideId.Orange, 2.5f) })
            {
                for (int i = 0; i < 6; i++)
                {
                    _match.SpawnUnit(side, i % 2 == 0 ? UnitIds.CombatRobot : UnitIds.Worker, wood + new Vector3(x + (i % 3 * 1.6f) - 1.6f, 0f, (i / 3 * 3f) - 3f));
                }
            }

            MatchStaging.AddFinished(_match, SideId.Cyan, BuildingIds.MetalFactory, wood + new Vector3(0f, 0f, 9f));
            _match.SpawnUnit(SideId.Cyan, UnitIds.CombatRobot, wood + new Vector3(0f, 0f, 6.5f));
            _match.RunTicks(2);
            _camera.CenterOn(wood);
            _camera.ApplyZoomDelta(100f);
            await Take("near");
            _camera.ApplyZoomDelta(-7f);
            await Take("fog_edge");
            _camera.ApplyZoomDelta(-100f);
            await Take("far");
            await TakeBehindBuildings(hq);
            _scene.FogOfWar.ToggleFullMapReveal();
            _camera.ApplyZoomDelta(-100f);
            _camera.CenterOn(new Vector3(hq.X, 0f, -_match.MapSize.Y * 0.5f));
            await Take("map_edge");
            WorldLookStaging.LookFromHighUp(_scene);
            await Take("whole_map");
        }
        catch (Exception problem)
        {
            GD.PushError(problem.ToString());
        }

        GetTree().Quit();
    }

    /// <summary>Stands three Units in line with the camera behind a building: one with nothing between, one with a tree on its side, one with a tree on the camera's. Only the last shines through, over the tree.</summary>
    private async Task TakeBehindBuildings(Vector3 hq)
    {
        _camera.CenterOn(hq);
        Vector3 away = ((_camera.GlobalPosition - hq) with { Y = 0f }).Normalized();
        Vector3 aside = away.Cross(Vector3.Up);
        Vector3 row = hq + (away * 5f);
        DepositStaging.Clear(_match, row, 13f);
        Vector3?[] trees = [null, row + (aside * 6f) - (away * 1.6f), row - (aside * 6f) + (away * 2.6f)];
        for (int i = 0; i < trees.Length; i++)
        {
            Vector3 at = row + (aside * (i == 0 ? 0f : i == 1 ? 6f : -6f));
            _match.SpawnUnit(SideId.Orange, UnitIds.CombatRobot, at - (away * 3.4f));
            if (i < 2)
            {
                MatchStaging.AddFinished(_match, SideId.Cyan, BuildingIds.MetalFactory, at + (away * 1.6f));
            }

            if (trees[i] is { } tree)
            {
                _match.Simulation!.AddDeposit(new DefinitionId("wood"), tree.ToNumerics(), 200);
            }
        }

        _match.RunTicks(2);
        // From lower than a player gets, so that a building hides what is behind a tree behind it.
        Camera3D low = new() { Fov = 40f };
        AddChild(low);
        low.LookAtFromPosition(row + (away * 20f) + (Vector3.Up * 6f), row + Vector3.Up);
        low.MakeCurrent();
        await Take("behind_buildings");
        _camera.MakeCurrent();
        low.QueueFree();
    }

    /// <summary>The piece of the fill with the most others round it, not far from <paramref name="hq"/>.</summary>
    private Vector3 Thickest(Vector3 hq)
    {
        List<Vector3> pieces = [.. _match.Deposits.Where(deposit => deposit.IsPartOfFill && deposit.GlobalPosition.DistanceTo(hq) < 34f).Select((Deposit deposit) => deposit.GlobalPosition)];
        return pieces.MaxBy(piece => pieces.Count(other => other.DistanceTo(piece) < 10f));
    }

    private async Task Take(string name)
    {
        for (int i = 0; i < 40; i++)
        {
            await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        }

        using Image picture = GetViewport().GetTexture().GetImage();
        picture.SaveJpg($"{Argument("out")}/{Argument("world")}_{name}.jpg", 0.85f);
        GD.Print($"Saved {name}");
    }
}

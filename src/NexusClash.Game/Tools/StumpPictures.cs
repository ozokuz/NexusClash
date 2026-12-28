using System;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using NexusClash.Entities.Deposits;
using NexusClash.Match;
using NexusClash.Player;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Views;
using NexusClash.World;
using NexusClash.World.Growth;

namespace NexusClash.Tools;

/// <summary>
/// Saves pictures of felled trees that come back in a dense fill (<see cref="FillStaging"/>), to look at after a change to stumps or shoots: the card of a stump, the shoots with the card
/// of one, and the young trees that follow. Run it with --out, a folder, and --quality.
/// </summary>
public sealed partial class StumpPictures : Node
{
    private const int Felled = 16;
    private const int MostSeconds = 1200;

    private NavSceneRoot _scene = null!;
    private MatchController _match = null!;
    private RtsCameraController _camera = null!;

    public override void _Ready()
    {
        ParityShotStaging.PrepareCapture(ProjectSettings.GlobalizePath($"user://stumps_{Time.GetUnixTimeFromSystem():0}.cfg"), Argument("quality"));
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
            _match.RunTicks(2);
            Vector3 hq = _match.GetHq(SideId.Cyan)!.GlobalPosition;
            // On the side of the HQ the light falls on.
            Vector3 clearing = hq - ((hq with { Y = 0f }).Normalized() * 20f);
            Deposit first = _match.Deposits.Where(deposit => deposit.IsPartOfFill && deposit.Good.Value == "wood").MinBy(deposit => deposit.GlobalPosition.DistanceTo(clearing))!;
            Deposit[] felled = [.. _match.Deposits.Where(deposit => deposit.IsPartOfFill && deposit.Good.Value == "wood").OrderBy(deposit => deposit.GlobalPosition.DistanceTo(first.GlobalPosition)).Take(Felled)];
            Deposit edge = felled.MinBy(deposit => deposit.GlobalPosition.DistanceTo(hq))!;
            foreach (Deposit tree in felled)
            {
                _match.Simulation!.ExtractFromDeposit(tree.Id, 100000);
            }

            // They see the clearing, and stand far enough off to let most of it come back.
            Vector3 beside = (hq - first.GlobalPosition).Normalized() * 8f;
            foreach (float turn in new[] { -1f, 1f })
            {
                _match.SpawnUnit(SideId.Cyan, UnitIds.CombatRobot, first.GlobalPosition + beside.Rotated(Vector3.Up, turn));
            }

            _match.RunTicks(10 * TickRate.TicksPerSecond);
            _camera.CenterOn(first.GlobalPosition);
            await Take("stump_card", edge);

            TreeStumps stumps = _scene.GetNode<TreeStumps>("%TreeStumps");
            RunUntil(() => stumps.ShownShoots.Count > 2);
            await Take("shoot_card", felled.First(tree => stumps.ShownShoots.Contains(tree.GlobalPosition)));
            _camera.ApplyZoomDelta(100f);
            await Take("shoots_near", null);
            _camera.ApplyZoomDelta(-7f);
            RunUntil(() => felled.Count(tree => !tree.IsDepleted) > felled.Length / 3);
            await Take("young", null);
        }
        catch (Exception problem)
        {
            GD.PushError(problem.ToString());
        }

        GetTree().Quit();
    }

    private void RunUntil(Func<bool> isThere)
    {
        for (int second = 0; second < MostSeconds && !isThere(); second++)
        {
            _match.RunTicks(TickRate.TicksPerSecond);
        }
    }

    /// <summary>Saves what the camera sees, with the card of <paramref name="pointedAt"/> if any.</summary>
    private async Task Take(string name, Deposit? pointedAt)
    {
        _scene.Hud!.SetProcess(false);
        for (int i = 0; i < 60; i++)
        {
            // Again and again: the camera takes its new place, and the card its size, with the next frame.
            string card = pointedAt != null && _match.LastView!.TryGetDeposit(pointedAt.Id, out DepositView? shown) ? _scene.PlayerInput.DepositHintFor(shown) : string.Empty;
            _scene.Hud.ShowCursorHint(card, pointedAt == null ? Vector2.Zero : _camera.UnprojectPosition(pointedAt.GlobalPosition));
            await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        }
        using Image picture = GetViewport().GetTexture().GetImage();
        picture.SaveJpg($"{Argument("out")}/{name}.jpg", 0.85f);
        GD.Print($"Saved {name}");
    }
}

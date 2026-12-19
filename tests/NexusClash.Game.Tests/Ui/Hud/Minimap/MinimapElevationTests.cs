using System.Threading.Tasks;
using GdUnit4;
using Godot;
using NexusClash.Match;
using NexusClash.Tests.Shared;
using NexusClash.Ui.Hud.Minimap;
using NexusClash.World;
using static GdUnit4.Assertions;

namespace NexusClash.Tests.Ui.Hud.Minimap;

/// <summary>
/// The Minimap shades ground by Elevation level, darkens Cliff edges and draws Ramps between
/// their two levels' shades. Uses <see cref="ElevationTestMaps.TwoLevelMap"/>.
/// </summary>
[TestSuite]
public sealed class MinimapElevationTests
{
    [TestCase]
    [RequireGodotRuntime]
    public async Task MinimapShadesLevelsCliffsAndRamps()
    {
        ISceneRunner runner = ISceneRunner.Load(new Node3D { Name = "MinimapElevationScene" });
        Node3D root = new() { Name = "MinimapElevationRoot" };
        runner.Scene().AddChild(root);

        try
        {
            ArenaBuildResult arena = await NavTestHelper.BuildArenaAndSyncAsync(
                runner, root, MatchConfig.LoadDefault(), ElevationTestMaps.TwoLevelMap(withRamp: true));
            MatchController match = arena.MatchController;
            match.InitializeMatch();
            await runner.SimulateFrames(1);
            match.FogOfWar!.ToggleFullMapReveal();

            Control panel = GD.Load<PackedScene>("res://Game/Ui/Hud/Minimap/minimap.tscn").Instantiate<Control>();
            root.AddChild(panel);
            MinimapView minimap = panel.GetNode<MinimapView>("Content/Markers");
            minimap.RefreshNow(match);
            Image image = minimap.TerrainImage!;

            float low = Brightness(minimap, image, new Vector3(-16f, 0f, 10f));
            float high = Brightness(minimap, image, new Vector3(16f, 0f, 10f));
            float cliff = Brightness(minimap, image, new Vector3(0.5f, 0f, 20f));
            float ramp = Brightness(minimap, image, new Vector3(-2f, 0f, 0.5f));

            AssertThat(high).IsGreater(low);
            AssertThat(cliff).IsLess(low);
            AssertThat(ramp).IsGreater(low);
            AssertThat(ramp).IsLess(high);
        }
        finally
        {
            NavTestHelper.DisposeArenaRoot(root);
        }
    }

    private static float Brightness(MinimapView minimap, Image image, Vector3 world)
    {
        Vector2 n = minimap.WorldToNormalizedMapPoint(world);
        int side = image.GetWidth();
        int px = Mathf.Clamp((int)(n.X * side), 0, side - 1);
        int py = Mathf.Clamp((int)((1f - n.Y) * side), 0, side - 1);
        Color c = image.GetPixel(px, py);
        return c.R + c.G + c.B;
    }
}

using System.Linq;
using GdUnit4;
using Godot;
using NexusClash.Entities.Deposits;
using NexusClash.Entities.Units;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Matches;
using NexusClash.Tests.Shared;
using NexusClash.Ui.Hud.Minimap;
using NexusClash.World;
using static GdUnit4.Assertions;

namespace NexusClash.Tests.Ui.Hud.Minimap;

[TestSuite]
[RequireGodotRuntime]
public sealed class MinimapWoodsTests
{
    private Node3D? _host;

    [AfterTest]
    public void TearDown() => UiTestHelper.CleanupUiSingletonsAndHost(_host!);

    /// <summary>A wood shows as an area once somebody has found it, stays as remembered when it is felled out of sight, and goes when that is seen.</summary>
    [TestCase]
    public void AWoodIsAnAreaOnceFoundAndGoesWhereItIsSeenToBeFelled()
    {
        using OpenCountry country = new();
        NavSceneRoot nav = UiTestHelper.CreateMatchScene(out _host);
        MatchController match = nav.MatchController;
        match.SetBotEnabled(false);
        Vector3[] places = [new(-2f, 0f, -2f), new(2f, 0f, -2f), new(-2f, 0f, 2f), new(2f, 0f, 2f)];
        EntityId[] trees = [.. places.Select(place => match.Simulation!.AddDeposit(ShippedGoods.Wood, place.ToNumerics(), 200))];
        places = [.. trees.Select(tree => match.Simulation!.GetDeposit(tree).Position.ToGodot())];
        match.RunTicks(1);
        Control panel = GD.Load<PackedScene>("res://Game/Ui/Hud/Minimap/minimap.tscn").Instantiate<Control>();
        _host!.AddChild(panel);
        MinimapView minimap = panel.GetNode<MinimapView>("Content/Markers");
        Color dark = Draw(places[0]);
        AssertThat(Draw(places[0] + new Vector3(0f, 0f, -8f))).IsEqual(dark);

        Unit scout = match.GetUnits(SideId.Cyan)[0];
        Vector3 home = scout.GlobalPosition;
        LanTestHelper.WarpUnit(scout, Vector3.Zero);
        match.RunTicks(1);
        Color wood = Draw(places[0]);
        Color ground = Draw(new Vector3(7f, 0f, 0f));
        AssertThat(wood.G - ground.G).IsGreater(0.2f);
        AssertThat(match.TryGetDeposit(trees[0], out Deposit? tree)).IsTrue();
        AssertThat(minimap.IsDepositInAreaOnMinimap(tree!)).IsTrue();

        LanTestHelper.WarpUnit(scout, home);
        match.RunTicks(1);
        Color remembered = Draw(places[0]);
        match.Simulation!.ExtractFromDeposit(trees[0], 200);
        match.RunTicks(1);
        AssertThat(Draw(places[0])).IsEqual(remembered);

        LanTestHelper.WarpUnit(scout, Vector3.Zero);
        match.RunTicks(1);
        AssertThat(Draw(places[0])).IsEqual(ground);

        Color Draw(Vector3 at)
        {
            minimap.RefreshNow(match);
            Image image = minimap.TerrainImage!;
            Vector2 point = minimap.WorldToNormalizedMapPoint(at) * image.GetWidth();
            return image.GetPixel((int)point.X, image.GetWidth() - 1 - (int)point.Y);
        }
    }
}

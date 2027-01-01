using System.Collections.Generic;
using System.Linq;
using GdUnit4;
using Godot;
using NexusClash.Data;
using NexusClash.Entities.Buildings;
using NexusClash.Entities.Deposits;
using NexusClash.Entities.Units;
using NexusClash.Match;
using NexusClash.Player;
using NexusClash.Simulation;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Views;
using NexusClash.Systems.Construction;
using NexusClash.Tests.Shared;
using NexusClash.Tools;
using NexusClash.Ui.Hud.TopStrip;
using NexusClash.World;
using NexusClash.World.Clearing;
using static GdUnit4.Assertions;

namespace NexusClash.Tests.Player;

/// <summary>Selected Workers clear what the player clicks or drags over, and the ground of what is placed in a wood; all that is shown and counted is what the player knows of.</summary>
[TestSuite]
[RequireGodotRuntime]
public sealed class ClearInputTests
{
    private readonly List<string> _refusals = [];
    private Node3D? _host;
    private NavSceneRoot _nav = null!;
    private MatchController _match = null!;
    private HumanPlayerInput _input = null!;
    private ClearingOverlay _overlay = null!;

    private MatchView View => _match.LastView!;

    [BeforeTest]
    public void SetUp()
    {
        _nav = UiTestHelper.CreateMatchScene(out _host);
        _match = _nav.MatchController;
        _input = _nav.PlayerInput;
        _overlay = _nav.GetNode<ClearingOverlay>("%ClearingOverlay");
        _match.SetBotEnabled(false);
        _match.RunTicks(1);
        _refusals.Clear();
        _input.OrderRefused += _refusals.Add;
        _input.OrderRefusedAtCursor += (reason, _) => _refusals.Add(reason);
    }

    [AfterTest]
    public void TearDown() => UiTestHelper.CleanupUiSingletonsAndHost(_host!);

    [TestCase]
    public void ADragSquareToTheCameraClearsAnAreaAndCountsOnlyWhatIsKnown()
    {
        Unit worker = _match.GetUnits(SideId.Cyan).First(unit => unit.Definition!.CanBuild);
        _input.Selection.SelectSingleUnit(worker);
        AssertThat(_nav.Hud!.SelectionView.ClearButton.Visible).IsTrue();
        AssertThat(_input.HandleHotkey(GameActions.ClearGround, addHeld: false, _match)).IsTrue();
        AssertThat(_input.ClearHint()).IsEqual(ClearingText.HowTo);

        Vector3 wood = NearestKnownPiece().Position.ToGodot();
        Camera3D camera = LookAt(wood, turnedBy: Mathf.DegToRad(30f));
        Vector2 from = camera.UnprojectPosition(wood) - new Vector2(260f, 160f);
        Vector2 to = camera.UnprojectPosition(wood) + new Vector2(260f, 160f);
        _input.PressToClear(from);
        _input.MoveClearingTo(to);
        _overlay.Draw();

        ClearArea area = _input.ClearDraft!.Area!.Value;
        AssertThat(new Vector2(area.Along.X, area.Along.Z).AngleTo(new Vector2(camera.GlobalBasis.X.X, camera.GlobalBasis.X.Z))).IsEqualApprox(0f, 0.001f);
        EntityId[] known = [.. View.Deposits.Where(deposit => deposit.Fill != null && !deposit.IsDepleted && area.Contains(deposit.Position)).Select(deposit => deposit.Id).Order()];
        int standing = _match.Deposits.Count(deposit => deposit.IsPartOfFill && !deposit.IsDepleted && area.Contains(deposit.GlobalPosition.ToNumerics()));
        AssertThat(known.Length).IsGreater(1).IsLess(standing);
        AssertThat(_overlay.Marked.Order().ToArray()).IsEqual(known);
        AssertThat(_overlay.Framed).IsEqual(area);
        AssertThat(_input.ClearHint()).Contains($"{known.Length} trees you know of").Contains(ClearingText.WithoutTheWays).Contains(ClearingText.GoesOn);

        _input.ReleaseToClear(to, queued: false);
        _match.RunTicks(2);
        AssertThat(_input.IsClearing).IsFalse();
        AssertThat(worker.ShownDetail!.Activity.Kind).IsEqual(UnitActivityKind.Clearing);
        AssertThat(_refusals).IsEmpty();
    }

    /// <summary>The button may be let go over the menu, where nobody hears it.</summary>
    [TestCase]
    public void TheMenuEndsADragButClearingGoesOnUntilItIsPutBack()
    {
        _input.Selection.SelectSingleUnit(_match.GetUnits(SideId.Cyan).First(unit => unit.Definition!.CanBuild));
        _input.ToggleClearing();
        Vector3 wood = NearestKnownPiece().Position.ToGodot();
        Vector2 at = LookAt(wood, turnedBy: 0f).UnprojectPosition(wood);
        _input.PressToClear(at);
        _nav.MatchFlow!.HandleEscapePressed();
        _input._Process(0.0);
        _nav.MatchFlow.HandleEscapePressed();
        AssertThat(_input.IsClearing).IsTrue();
        _input.MoveClearingTo(at + new Vector2(260f, 160f));
        AssertThat(_input.ClearDraft?.Area).IsNull();

        AssertThat(_input.HandleHotkey(GameActions.PutBack, addHeld: false, _match)).IsTrue();
        AssertThat(_input.IsClearing).IsFalse();
        AssertThat(_input.HandleHotkey(GameActions.PutBack, addHeld: false, _match)).IsFalse();
    }

    /// <summary>A stroke with a bend and back over itself takes what the brush went over. What was ordered stays marked with nobody selected, and no longer once the Order ends.</summary>
    [TestCase]
    public void ABrushPaintsWhatIsClearedAndThatStaysMarkedWhileItIsOrdered()
    {
        Unit worker = _match.GetUnits(SideId.Cyan).First(unit => unit.Definition!.CanBuild);
        _input.Selection.SelectSingleUnit(worker);
        AssertThat(_input.HandleHotkey(GameActions.SwitchBrush, addHeld: false, _match)).IsFalse();
        _input.ToggleClearing();
        AssertThat(_input.HandleHotkey(GameActions.SwitchBrush, addHeld: false, _match)).IsTrue();
        float before = _input.BrushRadius;
        AssertThat(_input.HandleHotkey(GameActions.LargerBrush, addHeld: false, _match)).IsTrue();
        AssertThat(_input.BrushRadius).IsGreater(before);

        Vector3 wood = NearestKnownPiece().Position.ToGodot();
        Camera3D camera = LookAt(wood, turnedBy: 0f);
        Vector2 middle = camera.UnprojectPosition(wood);
        _input.PressToClear(middle);
        for (int i = 0; i <= 90; i++)
        {
            _input.MoveClearingTo(middle + (i <= 30 ? new Vector2(6f * i, 0f) : i <= 60 ? new Vector2(180f, 6f * (i - 30)) : new Vector2(180f, 6f * (90 - i))));
        }

        _overlay.Draw();
        ClearArea area = _input.ClearDraft!.Area!.Value;
        EntityId[] known = [.. View.Deposits.Where(deposit => deposit.Fill != null && !deposit.IsDepleted && area.Stroke!.Contains(deposit.Position)).Select(deposit => deposit.Id).Order()];
        AssertThat(known.Length).IsGreater(1);
        AssertThat(known).Contains(NearestKnownPiece().Id);
        AssertThat(area.Stroke!.Corners.Count).IsBetween(4, 8);
        AssertThat(_overlay.Marked.Order().ToArray()).IsEqual(known);
        AssertThat(_input.ClearHint()).Contains("you know of");

        _input.ReleaseToClear(middle + new Vector2(180f, 0f), queued: true);
        AssertThat(_input.IsClearing).IsTrue();
        _input.StopClearing();
        _input.Selection.Clear();
        _match.RunTicks(2);
        _overlay.Draw();
        AssertThat(_overlay.Marked.Count).IsEqual(0);
        AssertThat(_overlay.Ordered.Order().ToArray()).IsEqual(known);
        AssertThat(_match.TryGetDeposit(known[0], out Deposit? marked) && marked.Mark != null).IsTrue();

        _match.Submit(MatchOrder.GroupMove(MatchOrderKind.Move, SideId.Cyan, [worker.Id], _match.PlayerHq!.GlobalPosition.ToNumerics() + new System.Numerics.Vector3(0f, 0f, 8f), 1f, 0.5f));
        _match.RunTicks(2);
        _overlay.Draw();
        AssertThat(_overlay.Ordered.Count).IsEqual(0);
        AssertThat(marked!.Mark).IsNull();
        AssertThat(_refusals).IsEmpty();
    }

    [TestCase]
    public void WhatStandsInTheDarkIsNeitherShownNorOrdered()
    {
        _input.Selection.SelectSingleUnit(_match.GetUnits(SideId.Cyan).First(unit => unit.Definition!.CanBuild));
        _input.ToggleClearing();
        var known = View.Deposits.Select(deposit => deposit.Id).ToHashSet();
        Vector3 dark = _match.Deposits.Where(deposit => deposit.IsPartOfFill && !known.Contains(deposit.Id)).MaxBy(deposit => deposit.GlobalPosition.DistanceSquaredTo(_match.PlayerHq!.GlobalPosition))!.GlobalPosition;

        Camera3D camera = LookAt(dark, turnedBy: 0f);
        _input.PressToClear(camera.UnprojectPosition(dark) - new Vector2(20f, 20f));
        _input.MoveClearingTo(camera.UnprojectPosition(dark) + new Vector2(20f, 20f));
        AssertThat(_input.ClearDraft!.Preview.Pieces.Count).IsEqual(0);
        AssertThat(_input.ClearHint()).IsEqual("Nothing known to clear here");
        _input.ReleaseToClear(camera.UnprojectPosition(dark) + new Vector2(20f, 20f), queued: false);
        AssertThat(_refusals).ContainsExactly("Nothing known to clear there");
    }

    /// <summary>What it says before it is placed stays marked from then on, until the site is cancelled.</summary>
    [TestCase]
    public void ABuildingInAWoodSaysWhatItsWorkersClearFirst()
    {
        BuildingPlacementController placement = _nav.PlacementController;
        placement.BeginPlacement(BuildingIds.MunitionsFactory);
        DepositView[] near = [.. View.Deposits.Where(deposit => deposit is { Fill: not null, IsVisible: true }).OrderBy(DistanceFromHq)];
        foreach (DepositView piece in near)
        {
            placement.UpdatePreviewAt(piece.Position.ToGodot(), Vector2.Zero);
            if (placement.PreviewState != PlacementPreviewState.Invalid)
            {
                break;
            }
        }

        AssertThat(placement.PreviewState).IsNotEqual(PlacementPreviewState.Invalid);
        AssertThat(placement.Clearing!.Pieces.Count).IsGreater(0);
        AssertThat(placement.ClearingHint).StartsWith($"Clears {placement.Clearing.Pieces.Count} tree");
        _overlay.Draw();
        AssertThat(_overlay.Marked.Count).IsEqual(placement.Clearing.Pieces.Count);
        EntityId[] inTheWay = [.. placement.Clearing.Pieces.Select(piece => piece.Id).Order()];
        Simulation.Buildings.BuildPlacement place = placement.LastValidation.Placement;
        placement.CancelPlacement();
        _overlay.Draw();
        AssertThat(_overlay.Marked.Count).IsEqual(0);

        _match.SetGoods(SideId.Cyan, ShippedGoods.Of(500, 500, 500, 500));
        _match.Submit(MatchOrder.PlaceBuilding(SideId.Cyan, BuildingIds.MunitionsFactory, place));
        _match.RunTicks(2);
        _overlay.Draw();
        AssertThat(_overlay.Ordered.Order().ToArray()).IsEqual(inTheWay);
        EntityId site = View.Buildings.Single(building => building.Definition == BuildingIds.MunitionsFactory && building.Side == SideId.Cyan).Id;
        _match.Submit(MatchOrder.ForBuilding(MatchOrderKind.Deconstruct, SideId.Cyan, site));
        _match.RunTicks(3);
        _overlay.Draw();
        AssertThat(_overlay.Ordered.Count).IsEqual(0);
        AssertThat(_refusals).IsEmpty();
    }

    /// <summary>A click names the selected Workers with the building, for the way to it to begin where they can get to. Who else is selected doesn't count.</summary>
    [TestCase]
    public void PlacingABuildingNamesTheSelectedWorkers()
    {
        Unit worker = _match.GetUnits(SideId.Cyan).First(unit => unit.Definition!.CanBuild);
        Vector3 hq = _match.PlayerHq!.GlobalPosition;
        MatchStaging.SpawnUnit(_match, SideId.Cyan, UnitIds.CombatRobot, worker.GlobalPosition);
        _match.SetGoods(SideId.Cyan, ShippedGoods.Of(500, 500, 500, 500));
        _match.RunTicks(1);
        _input.Selection.SelectSingleUnit(worker);
        _input.Selection.AddUnits([_match.GetUnits(SideId.Cyan).First(unit => !unit.Definition!.CanBuild)]);
        List<MatchOrder> given = [];
        _match.OrderRecorded += applied => given.Add(applied.Order);

        BuildingPlacementController placement = _nav.PlacementController;
        placement.BeginPlacement(BuildingIds.OreStation);
        AssertThat(View.Deposits.Where(deposit => deposit is { Fill: not null, IsVisible: true }).OrderBy(deposit => deposit.Position.ToGodot().DistanceTo(hq))
            .Any(piece => placement.TryConfirmPlacementAt(piece.Position.ToGodot(), Vector2.Zero))).IsTrue();
        _match.RunTicks(2);
        AssertThat(given.Single(order => order.Kind == MatchOrderKind.PlaceBuilding).Units.ToArray()).IsEqual(new[] { worker.Id });
    }

    /// <summary>Buildings all round a site in a wood leave its Workers no way, and the player reads that they stopped.</summary>
    [TestCase]
    public void ThePlayerIsToldWhenNoWayLeadsToASiteAnyMore()
    {
        Vector3 hq = _match.PlayerHq!.GlobalPosition;
        BuildingPlacementController placement = _nav.PlacementController;
        placement.BeginPlacement(BuildingIds.OreStation);
        foreach (DepositView piece in View.Deposits.Where(deposit => deposit is { Fill: not null, IsVisible: true } && deposit.Position.ToGodot().DistanceTo(hq) > 13f).OrderBy(DistanceFromHq))
        {
            placement.UpdatePreviewAt(piece.Position.ToGodot(), Vector2.Zero);
            if (placement.PreviewState != PlacementPreviewState.Invalid)
            {
                break;
            }
        }

        Vector3 wood = placement.LastValidation.PlacementPosition;
        _match.SetGoods(SideId.Cyan, ShippedGoods.Of(500, 500, 500, 500));
        _match.Submit(MatchOrder.PlaceBuilding(SideId.Cyan, BuildingIds.OreStation, placement.LastValidation.Placement));
        placement.CancelPlacement();
        _match.RunTicks(2);
        BuildingView site = View.Buildings.Single(building => building.Definition == BuildingIds.OreStation && building.Side == SideId.Cyan);
        EntityId worker = _match.GetUnits(SideId.Cyan).First(unit => unit.Definition!.CanBuild).Id;
        _match.Submit(MatchOrder.ForUnits(MatchOrderKind.Build, SideId.Cyan, [worker], site.Id));
        _match.RunTicks(2);
        TheftNotice notice = _nav.Hud!.TheftNotice;
        AssertThat(notice.IsVisible).IsFalse();

        for (int i = -5; i <= 5; i += 2)
        {
            foreach (Vector3 at in new[] { new Vector3(i, 0f, -5f), new Vector3(i, 0f, 5f), new Vector3(-5f, 0f, i), new Vector3(5f, 0f, i) })
            {
                MatchStaging.ClearGround(_match, wood + at, 1f);
                MatchStaging.AddFinished(_match, SideId.Cyan, BuildingIds.Turret, wood + at);
            }
        }

        for (int i = 0; i < 60 * TickRate.TicksPerSecond && !notice.IsVisible; i++)
        {
            _match.RunTicks(1);
        }

        AssertThat(notice.Button.Text).StartsWith("No way leads to your Ore Station any more");
        AssertThat(_refusals).IsEmpty();
    }

    private DepositView NearestKnownPiece() => View.Deposits.Where(deposit => deposit is { Fill: not null, IsVisible: true }).MinBy(DistanceFromHq)!;

    private float DistanceFromHq(DepositView deposit) => deposit.Position.ToGodot().DistanceSquaredTo(_match.PlayerHq!.GlobalPosition);

    /// <summary>The camera keeps to its own place with every frame, so it is stopped first.</summary>
    private Camera3D LookAt(Vector3 place, float turnedBy)
    {
        Camera3D camera = _nav.GetViewport().GetCamera3D();
        camera.SetProcess(false);
        camera.GlobalPosition = place + new Vector3(0f, 28f, 20f).Rotated(Vector3.Up, turnedBy);
        camera.LookAt(place);
        return camera;
    }
}

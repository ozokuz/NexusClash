using System.Collections.Generic;
using System;
using Godot;
using NexusClash.Simulation.Views;
using NexusClash.Data;
using NexusClash.Entities.Buildings.RobotFactory;
using NexusClash.Entities.Buildings;
using NexusClash.Entities.Robots;
using NexusClash.Entities;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Systems.Construction;
using NexusClash.Systems.FogOfWar;
using NexusClash.Systems.Lan;
using NexusClash.Systems.Orders;
using NexusClash.Ui.Screens;
using NexusClash.Simulation.Orders;

namespace NexusClash.Player;

/// <summary>
/// Port of Unity's HumanPlayerInput (Slice 1: click, box and Shift selection; right-click move orders;
/// Q/Shift+Q Combat robot selection hotkey).
/// </summary>
public sealed partial class HumanPlayerInput : Node
{
    [Export] private float _dragThresholdPixels = 8f;

    private Camera3D? _mainCamera;
    [Export] private MatchController? _matchController;
    [Export] private BuildingPlacementController? _placementController;
    private readonly SelectionManager _selection = new();
    private readonly List<Robot> _boxCandidates = new();
    private readonly List<Robot> _combatRobotBuffer = new();

    private bool _isPointerDownForSelection;
    private bool _isBoxDragging;
    private Vector2 _dragStartScreenPos;

    public event Action<Vector2, Vector2>? SelectionBoxUpdated;
    public event Action? SelectionBoxHidden;
    public event Action<string>? OrderRefused;

    public SelectionManager Selection => _selection;
    public bool IsBoxDragging => _isBoxDragging;

    private MatchView? _prunedView;

    private MatchController? ActiveMatch => _matchController ?? MatchController.FindFor(this);
    private SideId LocalSide => ActiveMatch != null ? ActiveMatch.LocalSide : SideId.Cyan;

    /// <summary>The Side whose Robots and buildings can be selected; null lets a Spectator select any in view.</summary>
    private SideId? SelectableSide => ActiveMatch != null ? ActiveMatch.ControlledSide : SideId.Cyan;

    /// <summary>A Spectator controls no Side, so every order is refused.</summary>
    private bool IsSpectating => ActiveMatch != null && ActiveMatch.IsSpectating;
    private const string SpectatingRefusal = "Spectating";

    public void ConfigureReferences(Camera3D? camera, MatchController? match, BuildingPlacementController? placement = null)
    {
        _mainCamera = camera;
        if (_matchController != null)
        {
            _matchController.OrderRefused -= ShowMatchRefusal;
        }

        _matchController = match;
        if (_matchController != null)
        {
            // The match answers an order on the tick it applies: its refusal shows like any other.
            _matchController.OrderRefused += ShowMatchRefusal;
        }

        if (placement != null)
        {
            _placementController = placement;
        }
    }

    private void ShowMatchRefusal(string reason) => OrderRefused?.Invoke(reason);

    public override void _ExitTree()
    {
        if (_matchController != null)
        {
            _matchController.OrderRefused -= ShowMatchRefusal;
        }
    }

    public override void _Ready()
    {
        ControlBindings.EnsureInputMapActions();
    }

    public override void _Process(double delta)
    {
        _selection.PruneDeadEntities();
        PruneSelectionToView();

        if (ActiveMatch != null && ActiveMatch.HasMatchEnded)
        {
            CancelBoxDrag();
        }
        else if (_placementController != null && _placementController.IsPlacing)
        {
            CancelBoxDrag();
        }
    }

    /// <summary>Once per new match view (each tick and each keyframe restore): drops selected entities the view no longer holds.</summary>
    private void PruneSelectionToView()
    {
        MatchView? view = ActiveMatch?.LastView;
        if (view != null && !ReferenceEquals(view, _prunedView))
        {
            _prunedView = view;
            _selection.PruneMissing(view);
        }
    }

    public override void _UnhandledInput(InputEvent @event)
    {
        if (MatchFlowController.IsOverlayActiveIn(this) || (ActiveMatch != null && ActiveMatch.HasMatchEnded))
        {
            return;
        }

        // A Spectator only selects, to read info cards: no hotkeys and no right-click orders.
        if (IsSpectating && @event is not InputEventMouseMotion
            && !(@event is InputEventMouseButton { ButtonIndex: MouseButton.Left }))
        {
            return;
        }

        if (@event is InputEventKey keyEvent && keyEvent.Pressed && !keyEvent.Echo)
        {
            if (HandleHotkey(keyEvent.Keycode, keyEvent.ShiftPressed, ctrlHeld: keyEvent.CtrlPressed))
            {
                GetViewport()?.SetInputAsHandled();
            }
            return;
        }

        if (_placementController != null && _placementController.IsPlacing)
        {
            CancelBoxDrag();
            return;
        }

        if (@event is InputEventMouseButton mouseButton)
        {
            if (mouseButton.Pressed)
            {
                _isBuildMenuArmed = false;
            }

            if (mouseButton.ButtonIndex == MouseButton.Left)
            {
                HandleLeftMouseButton(mouseButton.Pressed, mouseButton.Position, mouseButton.ShiftPressed);
            }
            else if (mouseButton.ButtonIndex == MouseButton.Right && mouseButton.Pressed)
            {
                HandleRightMouseClick(mouseButton.Position, mouseButton.ShiftPressed, mouseButton.AltPressed, mouseButton.CtrlPressed);
            }
            return;
        }

        if (@event is InputEventMouseMotion mouseMotion && _isPointerDownForSelection)
        {
            HandleLeftMouseMotion(mouseMotion.Position);
        }
    }

    public bool HandleHotkey(Key key, bool shiftHeld, MatchController? match = null, bool ctrlHeld = false)
    {
        if (MatchFlowController.IsOverlayActiveIn(this))
        {
            return false;
        }

        match ??= ActiveMatch;
        if (match == null || match.HasMatchEnded || match.IsSpectating)
        {
            return false;
        }

        // B arms only the very next key: a digit then picks a building instead of a Command group.
        bool buildMenuArmed = _isBuildMenuArmed;
        _isBuildMenuArmed = false;
        if (buildMenuArmed && ControlBindings.TryGetBuildingForKey(key, out BuildingType building))
        {
            return PickBuilding(building);
        }

        switch (key)
        {
            case ControlBindings.BuildMenu:
                _isBuildMenuArmed = _placementController != null;
                return _isBuildMenuArmed;
            case ControlBindings.QueueWorker:
                return QueueRobotOnSelectedFactory(RobotType.Worker, match);
            case ControlBindings.QueueCombatRobot:
                return QueueRobotOnSelectedFactory(RobotType.CombatRobot, match);
            case ControlBindings.ToggleProductionPause:
                return TogglePauseOnSelectedFactory(match);
            case ControlBindings.SelectCombatRobots:
                return SelectAllCombatRobots(shiftHeld, match);
            case ControlBindings.RearmCombatRobots:
                return RearmSelectedCombatRobots(match, shiftHeld);
            case ControlBindings.ToggleAutoRearm:
                return ToggleAutoRearmOnSelection();
            case ControlBindings.FindIdleRobots:
                return shiftHeld ? SelectIdleRobots(null, match) : CycleIdleRobot(match);
            default:
                int group = ControlBindings.CommandGroupForKey(key);
                return group >= 0 && HandleCommandGroupKey(group, shiftHeld, ctrlHeld);
        }
    }

    private RobotFactory? GetSelectedPlayerRobotFactory()
    {
        if (_selection.HasRobotSelection)
        {
            return null;
        }

        Building? building = _selection.SelectedBuilding;
        if (building == null || !building.IsAlive || !building.IsOperational || building.Side != SelectableSide)
        {
            return null;
        }

        return building.RobotFactory;
    }

    private bool QueueRobotOnSelectedFactory(RobotType type, MatchController match)
    {
        var lan = LanSession.From(this);
        if (lan != null && lan.IsLanMatch && !lan.IsGameplayReady)
        {
            return false;
        }

        RobotFactory? factory = GetSelectedPlayerRobotFactory();
        if (factory == null)
        {
            return false;
        }

        if (lan != null && lan.IsLanGuest)
        {
            match?.LanSync?.SendRobotFactoryEnqueueToHost(factory.Building, type);
            return true;
        }

        return factory.EnqueueRobot(type, match);
    }

    private bool TogglePauseOnSelectedFactory(MatchController match)
    {
        var lan = LanSession.From(this);
        if (lan != null && lan.IsLanMatch && !lan.IsGameplayReady)
        {
            return false;
        }

        RobotFactory? factory = GetSelectedPlayerRobotFactory();
        if (factory == null)
        {
            return false;
        }

        if (lan != null && lan.IsLanGuest)
        {
            match?.LanSync?.SendToggleFactoryPauseToHost(factory.Building);
            return true;
        }

        factory.TogglePaused(match);
        return true;
    }

    /// <summary>B, then 1–7: start placing <paramref name="type"/>, or cancel if it is already being placed.</summary>
    private bool PickBuilding(BuildingType type)
    {
        if (_placementController == null)
        {
            return false;
        }

        bool wasPlacingThis = _placementController.IsPlacing && _placementController.ActiveBuildingType == type;
        _placementController.BeginPlacement(type);
        return wasPlacingThis ? !_placementController.IsPlacing : _placementController.IsPlacing;
    }

    public void HandleLeftMouseButton(bool pressed, Vector2 screenPos, bool shiftHeld)
    {
        if (pressed)
        {
            _isPointerDownForSelection = true;
            _isBoxDragging = false;
            _dragStartScreenPos = screenPos;
            return;
        }

        if (!_isPointerDownForSelection)
        {
            return;
        }

        _isPointerDownForSelection = false;
        SelectionBoxHidden?.Invoke();

        if (_isBoxDragging)
        {
            _isBoxDragging = false;
            PerformBoxSelection(_dragStartScreenPos, screenPos, shiftHeld);
        }
        else
        {
            PerformClickSelection(screenPos, shiftHeld);
        }
    }

    public void HandleLeftMouseMotion(Vector2 screenPos)
    {
        if (!_isPointerDownForSelection)
        {
            return;
        }

        if (!_isBoxDragging && (screenPos - _dragStartScreenPos).LengthSquared() >= _dragThresholdPixels * _dragThresholdPixels)
        {
            _isBoxDragging = true;
        }

        if (_isBoxDragging)
        {
            SelectionBoxUpdated?.Invoke(_dragStartScreenPos, screenPos);
        }
    }

    /// <summary>
    /// Right-click orders: Shift queues the Order (Order queue), Alt makes a friendly building Deliver
    /// Cargo, and Ctrl Attack-moves to the point under the cursor.
    /// </summary>
    public void HandleRightMouseClick(Vector2 screenPos, bool shiftHeld, bool altHeld = false, bool ctrlHeld = false)
    {
        if (!_selection.HasRobotSelection || _mainCamera == null || IsSpectating)
        {
            return;
        }

        if (PlayerWorldPicking.TryRaycastWorld(_mainCamera, screenPos, out Node? hitNode, out Vector3 hitPoint) && hitNode != null)
        {
            HandleRightClickTarget(hitNode, hitPoint, shiftHeld, altHeld, ctrlHeld, screenPos);
            return;
        }

        if (PlayerWorldPicking.TryIntersectGround(_mainCamera, screenPos, ActiveMatch?.Map?.Terrain, out Vector3 groundPoint))
        {
            IssueRightClickOrder(ctrlHeld ? MatchOrderKind.AttackMove : MatchOrderKind.Move, null, groundPoint, shiftHeld, screenPos);
            return;
        }

        OrderRefused?.Invoke("Destination unreachable");
    }

    public void HandleRightClickTarget(
        Node? hitNode, Vector3 hitPoint, bool shiftHeld, bool altHeld = false, bool ctrlHeld = false, Vector2? cursorPos = null)
    {
        if (hitNode == null || !_selection.HasRobotSelection || IsSpectating)
        {
            return;
        }

        // Ctrl Attack-moves to a point: whatever the ray hit stands in for the ground under it.
        if (ctrlHeld)
        {
            IssueRightClickOrder(MatchOrderKind.AttackMove, null, hitPoint, shiftHeld, cursorPos);
            return;
        }

        SideId localSide = LocalSide;

        // Right-clicking a visible enemy Robot or Building orders eligible selected Robots to attack.
        SideEntity? hitEntity = PlayerWorldPicking.FindAncestor<SideEntity>(hitNode);
        if (hitEntity != null && hitEntity.IsAlive && !MatchController.AreAllied(ActiveMatch, hitEntity.Side, localSide) && IsEnemyVisibleToPlayer(hitEntity))
        {
            IssueRightClickOrder(MatchOrderKind.Attack, hitEntity, hitPoint, shiftHeld, cursorPos);
            return;
        }

        Building? hitBuilding = PlayerWorldPicking.FindAncestor<Building>(hitNode);
        if (hitBuilding != null && hitBuilding.IsAlive && hitBuilding.Side == localSide)
        {
            // Alt-right-clicking any friendly building routes through Deliver Cargo so invalid recipients
            // (under-construction Stations, HQ, Factories) refuse cleanly without cancelling active Worker orders.
            // A friendly Construction site is built, a Resource Station worked, a Munitions Factory rearmed at.
            MatchOrderKind? buildingOrder = altHeld ? MatchOrderKind.DeliverCargo
                : hitBuilding.IsUnderConstruction ? MatchOrderKind.Build
                : hitBuilding.IsResourceStation ? MatchOrderKind.AssignWorker
                : hitBuilding.Type == BuildingType.MunitionsFactory ? MatchOrderKind.Rearm
                : null;
            if (buildingOrder != null)
            {
                IssueRightClickOrder(buildingOrder.Value, hitBuilding, hitPoint, shiftHeld, cursorPos);
                return;
            }
        }

        IssueRightClickOrder(MatchOrderKind.Move, null, hitPoint, shiftHeld, cursorPos);
    }

    public MoveOrderResult IssueMoveOrderForLocalPlayer(IReadOnlyList<Robot> robots, Vector3 worldPoint)
    {
        if (robots == null || robots.Count == 0)
        {
            return new MoveOrderResult(0, 0, "No Robots selected", Array.Empty<Vector3>());
        }

        if (IsSpectating)
        {
            return new MoveOrderResult(0, robots.Count, SpectatingRefusal, Array.Empty<Vector3>());
        }

        var lan = LanSession.From(this);
        if (lan != null && lan.IsLanMatch && !lan.IsGameplayReady)
        {
            return new MoveOrderResult(0, robots.Count, "Match not ready", Array.Empty<Vector3>());
        }

        if (lan != null && lan.IsLanGuest)
        {
            ActiveMatch?.LanSync?.SendMoveOrderToHost(robots, worldPoint);
            return new MoveOrderResult(robots.Count, 0, string.Empty, Array.Empty<Vector3>());
        }

        float spacing = GroupSpacing.Configured(ActiveMatch);

        MoveOrderResult result = RobotCommandService.IssueMoveOrder(robots, worldPoint, spacing);
        if (!result.AnyAccepted || result.RejectedCount > 0)
        {
            string message = string.IsNullOrEmpty(result.FailureReason)
                ? "Destination unreachable"
                : result.FailureReason;
            OrderRefused?.Invoke(message);
        }

        return result;
    }

    public void IssueResourceStationRightClickForLocalPlayer(IReadOnlyList<Robot> robots, Building station, bool altHeld)
    {
        if (altHeld)
        {
            IssueDeliverCargoOrderForLocalPlayer(robots, station);
        }
        else
        {
            IssueAssignWorkerOrderForLocalPlayer(robots, station);
        }
    }

    public AssignWorkerOrderResult IssueAssignWorkerOrderForLocalPlayer(IReadOnlyList<Robot> robots, Building station)
    {
        if (robots == null || robots.Count == 0 || station == null)
        {
            return new AssignWorkerOrderResult(0, 0, "Cannot assign Workers");
        }

        if (IsSpectating)
        {
            return new AssignWorkerOrderResult(0, robots.Count, SpectatingRefusal);
        }

        var lan = LanSession.From(this);
        if (lan != null && lan.IsLanMatch && !lan.IsGameplayReady)
        {
            return new AssignWorkerOrderResult(0, robots.Count, "Match not ready");
        }

        if (lan != null && lan.IsLanGuest)
        {
            ActiveMatch?.LanSync?.SendAssignWorkerToHost(robots, station);
            return new AssignWorkerOrderResult(robots.Count, 0, string.Empty);
        }

        AssignWorkerOrderResult assignResult = RobotCommandService.IssueAssignWorkerOrder(robots, station);
        if (!assignResult.AnyAccepted || assignResult.RejectedCount > 0)
        {
            string message = string.IsNullOrEmpty(assignResult.FailureReason)
                ? "Cannot assign Workers"
                : assignResult.FailureReason;
            OrderRefused?.Invoke(message);
        }

        return assignResult;
    }

    public BuildOrderResult IssueBuildOrderForLocalPlayer(IReadOnlyList<Robot> robots, Building site)
    {
        if (robots == null || robots.Count == 0 || site == null)
        {
            return new BuildOrderResult(0, 0, "Cannot build site");
        }

        if (IsSpectating)
        {
            return new BuildOrderResult(0, robots.Count, SpectatingRefusal);
        }

        var lan = LanSession.From(this);
        if (lan != null && lan.IsLanMatch && !lan.IsGameplayReady)
        {
            return new BuildOrderResult(0, robots.Count, "Match not ready");
        }

        if (lan != null && lan.IsLanGuest)
        {
            ActiveMatch?.LanSync?.SendBuildOrderToHost(robots, site);
            return new BuildOrderResult(robots.Count, 0, string.Empty);
        }

        BuildOrderResult buildResult = RobotCommandService.IssueBuildOrder(robots, site);
        if (!buildResult.AnyAccepted || buildResult.RejectedCount > 0)
        {
            string message = string.IsNullOrEmpty(buildResult.FailureReason)
                ? "Cannot build site"
                : buildResult.FailureReason;
            OrderRefused?.Invoke(message);
        }

        return buildResult;
    }

    public DeliverCargoOrderResult IssueDeliverCargoOrderForLocalPlayer(IReadOnlyList<Robot> robots, Building station)
    {
        if (robots == null || robots.Count == 0 || station == null)
        {
            return new DeliverCargoOrderResult(0, 0, "Cannot deliver cargo");
        }

        if (IsSpectating)
        {
            return new DeliverCargoOrderResult(0, robots.Count, SpectatingRefusal);
        }

        var lan = LanSession.From(this);
        if (lan != null && lan.IsLanMatch && !lan.IsGameplayReady)
        {
            return new DeliverCargoOrderResult(0, robots.Count, "Match not ready");
        }

        if (lan != null && lan.IsLanGuest)
        {
            ActiveMatch?.LanSync?.SendDeliverCargoToHost(robots, station);
            return new DeliverCargoOrderResult(robots.Count, 0, string.Empty);
        }

        DeliverCargoOrderResult deliverResult = RobotCommandService.IssueDeliverCargoOrder(robots, station);
        if (!deliverResult.AnyAccepted || deliverResult.RejectedCount > 0)
        {
            string message = string.IsNullOrEmpty(deliverResult.FailureReason)
                ? "Cannot deliver cargo"
                : deliverResult.FailureReason;
            OrderRefused?.Invoke(message);
        }

        return deliverResult;
    }

    public AttackOrderResult IssueAttackOrderForLocalPlayer(IReadOnlyList<Robot> robots, SideEntity target, MatchController? match = null)
    {
        if (robots == null || robots.Count == 0 || target == null)
        {
            return new AttackOrderResult(0, 0, "Cannot attack target");
        }

        if (IsSpectating)
        {
            return new AttackOrderResult(0, robots.Count, SpectatingRefusal);
        }

        var lan = LanSession.From(this);
        if (lan != null && lan.IsLanMatch && !lan.IsGameplayReady)
        {
            return new AttackOrderResult(0, robots.Count, "Match not ready");
        }

        if (lan != null && lan.IsLanGuest)
        {
            (match ?? ActiveMatch)?.LanSync?.SendAttackOrderToHost(robots, target);
            return new AttackOrderResult(robots.Count, 0, string.Empty);
        }

        AttackOrderResult attackResult = RobotCommandService.IssueAttackOrder(robots, target, match ?? ActiveMatch);
        if (!attackResult.AnyAccepted || attackResult.RejectedCount > 0)
        {
            string message = string.IsNullOrEmpty(attackResult.FailureReason)
                ? "Cannot attack target"
                : attackResult.FailureReason;
            OrderRefused?.Invoke(message);
        }

        return attackResult;
    }

    public bool IssueRearmOrderForLocalPlayer(IReadOnlyList<Robot> robots, Building? munitionsFactory, MatchController? match = null)
    {
        if (robots == null || robots.Count == 0 || IsSpectating)
        {
            return false;
        }

        var lan = LanSession.From(this);
        if (lan != null && lan.IsLanMatch && !lan.IsGameplayReady)
        {
            return false;
        }

        if (lan != null && lan.IsLanGuest)
        {
            (match ?? ActiveMatch)?.LanSync?.SendRearmOrderToHost(robots, munitionsFactory);
            return true;
        }

        RearmOrderResult rearmResult = RobotCommandService.IssueRearmOrder(robots, munitionsFactory, match ?? ActiveMatch);
        if (!rearmResult.AnyAccepted || rearmResult.RejectedCount > 0)
        {
            string message = string.IsNullOrEmpty(rearmResult.FailureReason)
                ? "Cannot rearm"
                : rearmResult.FailureReason;
            OrderRefused?.Invoke(message);
        }

        return rearmResult.AnyAccepted;
    }

    private bool RearmSelectedCombatRobots(MatchController match, bool queued)
    {
        if (!_selection.HasRobotSelection)
        {
            return false;
        }

        IReadOnlyList<Robot> selected = _selection.SelectedRobots;
        bool hasCombatRobot = false;
        for (int i = 0; i < selected.Count; i++)
        {
            Robot r = selected[i];
            if (r != null && GodotObject.IsInstanceValid(r) && r.IsAlive && r.Type == RobotType.CombatRobot)
            {
                hasCombatRobot = true;
                break;
            }
        }

        if (!hasCombatRobot)
        {
            return false;
        }

        return queued
            ? IssueQueuedOrderForLocalPlayer(selected, MatchOrderKind.Rearm, null, Vector3.Zero).AnyAccepted
            : IssueRearmOrderForLocalPlayer(selected, null, match);
    }

    private bool IsEnemyVisibleToPlayer(SideEntity enemy)
    {
        if (enemy == null || !GodotObject.IsInstanceValid(enemy) || !enemy.IsAlive)
        {
            return false;
        }

        FogOfWarSystem? fog = ActiveMatch?.FogOfWar ?? FogOfWarSystem.FindFor(this);
        if (fog != null && fog.IsInitialized)
        {
            return fog.IsEntityVisibleTo(LocalSide, enemy);
        }

        return enemy.IsVisibleToPlayer;
    }

    public void PerformClickSelection(Vector2 screenPos, bool shiftHeld)
    {
        PlayerWorldPicking.PerformClickSelection(_mainCamera, SelectableSide, _selection, screenPos, shiftHeld);
    }

    public void PerformBoxSelection(Vector2 startScreenPos, Vector2 endScreenPos, bool shiftHeld)
    {
        PlayerWorldPicking.PerformBoxSelection(
            _mainCamera, ActiveMatch, SelectableSide, _selection, _boxCandidates, startScreenPos, endScreenPos, shiftHeld);
    }

    private bool SelectAllCombatRobots(bool addToSelection, MatchController match)
    {
        return PlayerWorldPicking.SelectAllCombatRobots(match, LocalSide, _selection, _combatRobotBuffer, addToSelection);
    }

    private void CancelBoxDrag()
    {
        if (_isPointerDownForSelection || _isBoxDragging)
        {
            _isPointerDownForSelection = false;
            _isBoxDragging = false;
            SelectionBoxHidden?.Invoke();
        }
    }
}

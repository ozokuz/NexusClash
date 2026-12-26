using System;
using System.Collections.Generic;
using Godot;
using NexusClash.Data;
using NexusClash.Entities;
using NexusClash.Entities.Buildings;
using NexusClash.Entities.Piles;
using NexusClash.Entities.Units;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Views;
using NexusClash.Systems.Construction;
using NexusClash.Systems.FogOfWar;
using NexusClash.Systems.Lan;
using NexusClash.Systems.Orders;
using NexusClash.Ui.Screens;
using NexusClash.World;
using NexusClash.World.Carts;
using NexusClash.World.Links;
using NexusClash.World.Stakes;
using NexusClash.World.MapEvents;
using NexusClash.World.Traders;

namespace NexusClash.Player;

/// <summary>
/// Port of Unity's HumanPlayerInput (Slice 1: click, box and Shift selection; right-click move orders;
/// Q/Shift+Q Combat unit selection hotkey).
/// </summary>
public sealed partial class HumanPlayerInput : Node
{
    [Export] private float _dragThresholdPixels = 8f;

    private Camera3D? _mainCamera;
    [Export] private MatchController? _matchController;
    [Export] private BuildingPlacementController? _placementController;
    private readonly SelectionManager _selection = new();
    private readonly List<Unit> _boxCandidates = new();
    private readonly List<Unit> _combatUnitBuffer = new();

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

    /// <summary>The Side whose Units and buildings can be selected; null lets a Spectator select any in view.</summary>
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
            placement.Selection = _selection;
        }
    }

    private void ShowMatchRefusal(string reason) => OrderRefused?.Invoke(reason);

    public override void _ExitTree()
    {
        if (_matchController != null)
        {
            _matchController.OrderRefused -= ShowMatchRefusal;
        }

        if (_shownCursor != Input.CursorShape.Arrow)
        {
            Input.SetDefaultCursorShape();
        }
    }

    public override void _Ready()
    {
        ControlBindings.EnsureInputMapActions();
        _selection.SelectionChanged += KeepRetrainJobForSelection;
        if (_placementController != null)
        {
            _placementController.Selection = _selection;
        }
    }

    public override void _Process(double delta)
    {
        _selection.PruneDeadEntities(ActiveMatch);
        PruneSelectionToView();
        KeepAimWhileItCanBeCast();
        KeepSchemeWhileItIsHeld();
        ShowAimCursor();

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

        if (HandleSchemeInput(@event) || HandleAimInput(@event))
        {
            GetViewport()?.SetInputAsHandled();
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

        // Before all else, and it ends nothing: a building stays in hand, and the build menu open.
        if (key == ControlBindings.Bid)
        {
            return Bid(match);
        }

        if (ChoosingAbility != null && ControlBindings.ChoiceForKey(key) is int choice and > 0)
        {
            return Choose(choice);
        }

        if (IsForBuildMenu(key, match, out bool isUsed))
        {
            return isUsed;
        }

        if (key == ControlBindings.RotatePlacement && _placementController is { IsPlacing: true })
        {
            _placementController.RotatePlacement();
            return true;
        }

        // A selected Hero has no factory selected with it, so its ability keys can share the queue keys.
        if (ControlBindings.TryGetAbilityForKey(key, out AbilitySlot ability) && HasSelectedHero)
        {
            return UseAbility(ability);
        }

        if (System.Array.IndexOf(ControlBindings.QueueUnit, key) >= 0)
        {
            return QueueUnitOnSelectedFactory(key, match);
        }

        switch (key)
        {
            case ControlBindings.BuildMenu:
                return ArmBuildMenu();
            case ControlBindings.ToggleProductionPause:
                return TogglePauseOnSelectedFactory(match);
            case ControlBindings.SelectHero:
                return SelectHero(shiftHeld, match);
            case ControlBindings.SelectCombatUnits:
                return SelectAllCombatUnits(shiftHeld, match);
            case ControlBindings.RearmCombatUnits:
                return RearmSelectedCombatUnits(match, shiftHeld);
            case ControlBindings.ToggleAutoRearm:
                return ToggleAutoRearmOnSelection();
            case ControlBindings.FindIdleUnits:
                return shiftHeld ? SelectIdleUnits(null, match) : CycleIdleUnit(match);
            default:
                int group = ControlBindings.CommandGroupForKey(key);
                return group >= 0 && HandleCommandGroupKey(group, shiftHeld, ctrlHeld, match);
        }
    }

    private ProductionBuilding? GetSelectedPlayerProductionBuilding()
    {
        if (_selection.HasUnitSelection)
        {
            return null;
        }

        Building? building = _selection.SelectedBuilding;
        if (building == null || !building.IsAlive || !building.IsOperational || building.Side != SelectableSide)
        {
            return null;
        }

        return building.ProductionBuilding;
    }

    /// <summary>Queues the Unit <paramref name="key"/> stands for on the selected factory; false when none is selected or it makes no such Unit.</summary>
    private bool QueueUnitOnSelectedFactory(Key key, MatchController match)
    {
        var lan = LanSession.From(this);
        if (lan != null && lan.IsLanMatch && !lan.IsGameplayReady)
        {
            return false;
        }

        ProductionBuilding? factory = GetSelectedPlayerProductionBuilding();
        if (factory == null || !ControlBindings.TryGetUnitForKey(key, factory.ProducedIn(match), out DefinitionId type))
        {
            return false;
        }

        return factory.EnqueueUnit(type, match);
    }

    private bool TogglePauseOnSelectedFactory(MatchController match)
    {
        var lan = LanSession.From(this);
        if (lan != null && lan.IsLanMatch && !lan.IsGameplayReady)
        {
            return false;
        }

        ProductionBuilding? factory = GetSelectedPlayerProductionBuilding();
        if (factory == null)
        {
            return false;
        }

        factory.TogglePaused(match);
        return true;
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
        if (!_selection.CanTakeOrders || _mainCamera == null || IsSpectating)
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
            if (ctrlHeld || shiftHeld || !(TryRightClickGlade(groundPoint) || TryRightClickRoad(groundPoint)))
            {
                IssueRightClickOrder(ctrlHeld ? MatchOrderKind.AttackMove : MatchOrderKind.Move, null, groundPoint, shiftHeld, screenPos);
            }

            return;
        }

        OrderRefused?.Invoke("Destination unreachable");
    }

    public void HandleRightClickTarget(
        Node? hitNode, Vector3 hitPoint, bool shiftHeld, bool altHeld = false, bool ctrlHeld = false, Vector2? cursorPos = null)
    {
        if (hitNode == null || !_selection.CanTakeOrders || IsSpectating)
        {
            return;
        }

        // Ctrl Attack-moves to a point: whatever the ray hit stands in for the ground under it.
        if (ctrlHeld)
        {
            IssueRightClickOrder(MatchOrderKind.AttackMove, null, hitPoint, shiftHeld, cursorPos);
            return;
        }

        if (altHeld && TryRightClickRaid(hitNode, hitPoint, shiftHeld, cursorPos))
        {
            return;
        }

        // A Pile sends those who gather its Good; for anyone else it is only ground.
        if (PlayerWorldPicking.FindAncestor<Pile>(hitNode) is Pile pile && TryRightClickPile(pile, shiftHeld, cursorPos))
        {
            return;
        }

        if (PlayerWorldPicking.FindAncestor<ClaimStake>(hitNode) is ClaimStake stake && TryRightClickStake(stake))
        {
            return;
        }

        if (PlayerWorldPicking.FindAncestor<CartVisual>(hitNode) is CartVisual cart && TryRightClickCart(cart))
        {
            return;
        }

        if (PlayerWorldPicking.FindAncestor<BalloonVisual>(hitNode) is BalloonVisual balloon && TryRightClickBalloon(balloon))
        {
            return;
        }

        if (PlayerWorldPicking.FindAncestor<TraderLanding>(hitNode) is TraderLanding landing && TryRightClickLanding(landing))
        {
            return;
        }

        if (PlayerWorldPicking.FindAncestor<EventPlace>(hitNode) is EventPlace place && TryRightClickEvent(place, hitPoint))
        {
            return;
        }

        if (PlayerWorldPicking.FindAncestor<Unit>(hitNode) is Unit { Side: SideId.Neutral } beast && TryRightClickBeast(beast))
        {
            return;
        }

        if (!shiftHeld && PlayerWorldPicking.FindAncestor<Unit>(hitNode) is Unit unit && TryRightClickRobot(unit, altHeld))
        {
            return;
        }

        SideId localSide = LocalSide;

        // Right-clicking a visible enemy Unit or Building orders eligible selected Units to attack, and those that steal to rob a building.
        SideEntity? hitEntity = PlayerWorldPicking.FindAncestor<SideEntity>(hitNode);
        if (hitEntity != null && hitEntity.IsAlive && !MatchController.AreAllied(ActiveMatch, hitEntity.Side, localSide) && IsEnemyVisibleToPlayer(hitEntity))
        {
            if (hitEntity is Building robbed && TryRightClickSteal(robbed, shiftHeld, cursorPos))
            {
                return;
            }

            IssueRightClickOrder(MatchOrderKind.Attack, hitEntity, hitPoint, shiftHeld, cursorPos);
            return;
        }

        Building? hitBuilding = PlayerWorldPicking.FindAncestor<Building>(hitNode);
        if (hitBuilding != null && hitBuilding.IsAlive && hitBuilding.Side == localSide)
        {
            // Alt-right-clicking any friendly building routes through Deliver Cargo so invalid recipients
            // (under-construction Stations, HQ, Factories) refuse cleanly without cancelling active Worker orders.
            // A friendly Construction site is built, a Resource Station worked, a Munitions Factory rearmed at.
            // A job picked in the selection panel comes before what the building is otherwise clicked for.
            if (PickedRetrainJob != null && !altHeld && !hitBuilding.IsUnderConstruction && TryRightClickRetrain(hitBuilding, shiftHeld, cursorPos))
            {
                return;
            }

            if (!altHeld && !shiftHeld && TryRightClickHandWork(hitBuilding))
            {
                return;
            }

            if (!altHeld && !shiftHeld && TryRightClickShelter(hitBuilding))
            {
                return;
            }

            if (!altHeld && !shiftHeld && TryRightClickCharger(hitBuilding))
            {
                return;
            }

            if (TryRightClickCarry(hitBuilding, altHeld, shiftHeld))
            {
                return;
            }

            // Units that can crew the building go in; right-clicking with nobody who can keeps its other meaning.
            if (!altHeld && !hitBuilding.IsUnderConstruction && TryRightClickCrew(hitBuilding, shiftHeld))
            {
                return;
            }

            MatchOrderKind? buildingOrder = altHeld ? MatchOrderKind.DeliverCargo
                : hitBuilding.IsUnderConstruction ? MatchOrderKind.Build
                : hitBuilding.IsResourceStation ? MatchOrderKind.AssignWorker
                : hitBuilding.IsMunitionsFactory ? MatchOrderKind.Rearm
                : SelectionBringsCargoTo(hitBuilding) || SelectionBringsStolenGoodsTo(hitBuilding) ? MatchOrderKind.DeliverCargo
                : SelectionFillsPacksAt(hitBuilding) ? MatchOrderKind.Rearm
                : null;
            if (buildingOrder != null)
            {
                IssueRightClickOrder(buildingOrder.Value, hitBuilding, hitPoint, shiftHeld, cursorPos);
                return;
            }

            if ((!shiftHeld && TryRightClickPost(hitBuilding)) || TryRightClickRetrain(hitBuilding, shiftHeld, cursorPos))
            {
                return;
            }
        }

        if (hitEntity == null && !shiftHeld && (TryRightClickGlade(hitPoint) || TryRightClickRoad(hitPoint)))
        {
            return;
        }

        IssueRightClickOrder(MatchOrderKind.Move, null, hitPoint, shiftHeld, cursorPos);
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
        if (_mainCamera != null && PlayerWorldPicking.TryRaycastWorld(_mainCamera, screenPos, out Node? clicked, out _) && TryClickTell(clicked))
        {
            return;
        }

        if (!shiftHeld && TryClickGladeAt(screenPos))
        {
            return;
        }

        // A click on something of another Side the player has gives Orders for that one from now on.
        if (!shiftHeld && _mainCamera != null && PlayerWorldPicking.TryRaycastWorld(_mainCamera, screenPos, out Node? hit, out _)
            && PlayerWorldPicking.FindAncestor<SideEntity>(hit) is { IsAlive: true } entity)
        {
            ActiveMatch?.PlayAs(entity.Side);
        }

        PlayerWorldPicking.PerformClickSelection(_mainCamera, SelectableSide, _selection, screenPos, shiftHeld);
    }

    public void PerformBoxSelection(Vector2 startScreenPos, Vector2 endScreenPos, bool shiftHeld)
    {
        PlayerWorldPicking.PerformBoxSelection(
            _mainCamera, ActiveMatch, SelectableSide, _selection, _boxCandidates, startScreenPos, endScreenPos, shiftHeld);
    }

    private bool SelectAllCombatUnits(bool addToSelection, MatchController match)
    {
        return PlayerWorldPicking.SelectAllCombatUnits(match, LocalSide, _selection, _combatUnitBuffer, addToSelection);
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

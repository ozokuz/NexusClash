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
using NexusClash.World.Wounded;

namespace NexusClash.Player;

/// <summary>
/// What the player selects and orders with the mouse, and the keys and buttons of <see cref="GameActions"/> that do something in a match.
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

    /// <summary>"Alt+right-click to rob the Sawmill", with the player's key, for what the cursor says of the other order; empty when no key gives it.</summary>
    private static string OtherClickTo(string what) =>
        ControlBindings.Current.Label(GameActions.OtherOrderModifier) is { Length: > 0 } key ? $"{key}+right-click to {what}" : string.Empty;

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
        KeepBuildingWhileItIsPossible();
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

        if (HandleAnswerInput(@event) || HandleSchemeInput(@event) || HandleRelicInput(@event) || HandleAimInput(@event))
        {
            GetViewport()?.SetInputAsHandled();
            return;
        }

        ControlBindings keys = ControlBindings.Current;
        bool isAdding = keys.IsHeld(GameActions.AddModifier, @event);
        bool isAttackMoving = keys.IsHeld(GameActions.AttackMoveModifier, @event);
        if (@event is InputEventKey or InputEventMouseButton { ButtonIndex: not (MouseButton.Left or MouseButton.Right) })
        {
            if (@event.IsPressed() && !@event.IsEcho() && HandleHotkey(Binding.Of(@event), isAdding, attackMoveHeld: isAttackMoving))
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
            if (mouseButton.ButtonIndex == MouseButton.Left)
            {
                HandleLeftMouseButton(mouseButton.Pressed, mouseButton.Position, isAdding);
            }
            else if (mouseButton.ButtonIndex == MouseButton.Right && mouseButton.Pressed)
            {
                if (!_selection.CanTakeOrders && CloseBuildPage())
                {
                    return;
                }

                HandleRightMouseClick(mouseButton.Position, isAdding, keys.IsHeld(GameActions.OtherOrderModifier, @event), isAttackMoving);
            }
            return;
        }

        if (@event is InputEventMouseMotion mouseMotion && _isPointerDownForSelection)
        {
            HandleLeftMouseMotion(mouseMotion.Position);
        }
    }

    /// <summary>Does what <paramref name="press"/> does now; false when that is nothing. What is selected and in hand decides between actions that share it (see <see cref="InputContexts"/>).</summary>
    public bool HandleHotkey(Binding press, bool addHeld, MatchController? match = null, bool attackMoveHeld = false)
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

        // Before all else, and it ends nothing: a building stays in hand.
        ControlBindings keys = ControlBindings.Current;
        if (keys.Has(GameActions.Bid, press))
        {
            return Bid(match);
        }

        if (ChoosingAbility != null && keys.IndexIn(GameActions.CommandGroups, press) is int choice and >= 0)
        {
            return Choose(choice, press);
        }

        if (LiveBuildKeys.IsBuilding && keys.IndexIn(GameActions.PickBuilding, press) is int building and >= 0)
        {
            return PickFromBuildBar(building, match);
        }

        if (_placementController is { IsPlacing: true } && keys.Has(GameActions.RotatePlacement, press))
        {
            _placementController.RotatePlacement();
            return true;
        }

        if (HasSelectedHero)
        {
            foreach (AbilitySlot slot in Enum.GetValues<AbilitySlot>())
            {
                if (GameActions.OfAbility(slot) is GameAction ability && keys.Has(ability, press))
                {
                    return UseAbility(slot, press);
                }
            }
        }

        if (GetSelectedPlayerProductionBuilding() is ProductionBuilding factory)
        {
            if (keys.IndexIn(GameActions.QueueUnit, press) is int place and >= 0)
            {
                return QueueUnitOn(factory, place, match);
            }

            if (keys.Has(GameActions.ToggleProductionPause, press))
            {
                return TogglePauseOn(factory, match);
            }
        }

        return keys.Has(GameActions.BuildingMode, press) ? ToggleBuildingMode()
            : keys.Has(GameActions.SelectHero, press) ? SelectHero(addHeld, match)
            : keys.Has(GameActions.SelectCombatUnits, press) ? SelectAllCombatUnits(addHeld, match)
            : keys.Has(GameActions.RearmCombatUnits, press) ? RearmSelectedCombatUnits(match, addHeld)
            : keys.Has(GameActions.ToggleAutoRearm, press) ? ToggleAutoRearmOnSelection()
            : keys.Has(GameActions.FindIdleUnits, press) ? (addHeld ? SelectIdleUnits(null, match) : CycleIdleUnit(match))
            : !BuildKeys.IsBuilding && keys.IndexIn(GameActions.CommandGroups, press) is int group and >= 0 && HandleCommandGroupKey(group, addHeld, attackMoveHeld, match);
    }

    public void HandleLeftMouseButton(bool pressed, Vector2 screenPos, bool addHeld)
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
            PerformBoxSelection(_dragStartScreenPos, screenPos, addHeld);
        }
        else
        {
            PerformClickSelection(screenPos, addHeld);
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
    /// Right-click orders, with the modifiers held: <paramref name="addHeld"/> queues the Order (Order queue), <paramref name="otherHeld"/> makes a
    /// friendly building Deliver Cargo, and <paramref name="attackMoveHeld"/> Attack-moves to the point under the cursor.
    /// </summary>
    public void HandleRightMouseClick(Vector2 screenPos, bool addHeld, bool otherHeld = false, bool attackMoveHeld = false)
    {
        if (!_selection.CanTakeOrders || _mainCamera == null || IsSpectating)
        {
            return;
        }

        if (PlayerWorldPicking.TryRaycastWorld(_mainCamera, screenPos, out Node? hitNode, out Vector3 hitPoint) && hitNode != null)
        {
            HandleRightClickTarget(hitNode, hitPoint, addHeld, otherHeld, attackMoveHeld, screenPos);
            return;
        }

        if (PlayerWorldPicking.TryIntersectGround(_mainCamera, screenPos, ActiveMatch?.Map?.Terrain, out Vector3 groundPoint))
        {
            if (attackMoveHeld || addHeld || !(TryRightClickGlade(groundPoint) || TryRightClickRoad(groundPoint)))
            {
                IssueRightClickOrder(attackMoveHeld ? MatchOrderKind.AttackMove : MatchOrderKind.Move, null, groundPoint, addHeld, screenPos);
            }

            return;
        }

        OrderRefused?.Invoke("Destination unreachable");
    }

    public void HandleRightClickTarget(
        Node? hitNode, Vector3 hitPoint, bool addHeld, bool otherHeld = false, bool attackMoveHeld = false, Vector2? cursorPos = null)
    {
        if (hitNode == null || !_selection.CanTakeOrders || IsSpectating)
        {
            return;
        }

        // An Attack-move goes to a point: whatever the ray hit stands in for the ground under it.
        if (attackMoveHeld)
        {
            IssueRightClickOrder(MatchOrderKind.AttackMove, null, hitPoint, addHeld, cursorPos);
            return;
        }

        if (otherHeld && TryRightClickRaid(hitNode, hitPoint, addHeld, cursorPos))
        {
            return;
        }

        // A Pile sends those who gather its Good; for anyone else it is only ground.
        if (PlayerWorldPicking.FindAncestor<Pile>(hitNode) is Pile pile && TryRightClickPile(pile, addHeld, cursorPos))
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

        if (PlayerWorldPicking.FindAncestor<WoundedVisual>(hitNode) is WoundedVisual wounded && TryRightClickWounded(wounded))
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

        if (!addHeld && PlayerWorldPicking.FindAncestor<Unit>(hitNode) is Unit unit && TryRightClickRobot(unit, otherHeld))
        {
            return;
        }

        SideId localSide = LocalSide;

        // Right-clicking a visible enemy Unit or Building orders eligible selected Units to attack, and those that steal to rob a building.
        SideEntity? hitEntity = PlayerWorldPicking.FindAncestor<SideEntity>(hitNode);
        if (hitEntity != null && hitEntity.IsAlive && !MatchController.AreAllied(ActiveMatch, hitEntity.Side, localSide) && IsEnemyVisibleToPlayer(hitEntity))
        {
            if (hitEntity is Building { Side: SideId.Neutral } settlement && TryRightClickPeople(settlement))
            {
                return;
            }

            if (hitEntity is Building robbed && TryRightClickSteal(robbed, addHeld, cursorPos))
            {
                return;
            }

            IssueRightClickOrder(MatchOrderKind.Attack, hitEntity, hitPoint, addHeld, cursorPos);
            return;
        }

        Building? hitBuilding = PlayerWorldPicking.FindAncestor<Building>(hitNode);
        if (hitBuilding != null && hitBuilding.IsAlive && hitBuilding.Side == localSide)
        {
            // Alt-right-clicking any friendly building routes through Deliver Cargo so invalid recipients
            // (under-construction Stations, HQ, Factories) refuse cleanly without cancelling active Worker orders.
            // A friendly Construction site is built, a Resource Station worked, a Munitions Factory rearmed at.
            // A job picked in the selection panel comes before what the building is otherwise clicked for.
            if (PickedRetrainJob != null && !otherHeld && !hitBuilding.IsUnderConstruction && TryRightClickRetrain(hitBuilding, addHeld, cursorPos))
            {
                return;
            }

            if (!otherHeld && !addHeld && TryRightClickHandWork(hitBuilding))
            {
                return;
            }

            if (!otherHeld && !addHeld && TryRightClickShelter(hitBuilding))
            {
                return;
            }

            if (!otherHeld && !addHeld && TryRightClickCharger(hitBuilding))
            {
                return;
            }

            if (TryRightClickCarry(hitBuilding, otherHeld, addHeld))
            {
                return;
            }

            // Units that can crew the building go in; right-clicking with nobody who can keeps its other meaning.
            if (!otherHeld && !hitBuilding.IsUnderConstruction && TryRightClickCrew(hitBuilding, addHeld))
            {
                return;
            }

            MatchOrderKind? buildingOrder = otherHeld ? MatchOrderKind.DeliverCargo
                : hitBuilding.IsUnderConstruction ? MatchOrderKind.Build
                : hitBuilding.IsResourceStation ? MatchOrderKind.AssignWorker
                : hitBuilding.IsMunitionsFactory ? MatchOrderKind.Rearm
                : SelectionBringsCargoTo(hitBuilding) || SelectionBringsStolenGoodsTo(hitBuilding) ? MatchOrderKind.DeliverCargo
                : SelectionFillsPacksAt(hitBuilding) ? MatchOrderKind.Rearm
                : null;
            if (buildingOrder != null)
            {
                IssueRightClickOrder(buildingOrder.Value, hitBuilding, hitPoint, addHeld, cursorPos);
                return;
            }

            if ((!addHeld && TryRightClickPost(hitBuilding)) || TryRightClickRetrain(hitBuilding, addHeld, cursorPos))
            {
                return;
            }
        }

        if (hitEntity == null && !addHeld && (TryRightClickGlade(hitPoint) || TryRightClickRoad(hitPoint)))
        {
            return;
        }

        IssueRightClickOrder(MatchOrderKind.Move, null, hitPoint, addHeld, cursorPos);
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

    public void PerformClickSelection(Vector2 screenPos, bool addHeld)
    {
        if (_mainCamera != null && PlayerWorldPicking.TryRaycastWorld(_mainCamera, screenPos, out Node? clicked, out _) && TryClickTell(clicked))
        {
            return;
        }

        if (!addHeld && TryClickGladeAt(screenPos))
        {
            return;
        }

        // A click on something of another Side the player has gives Orders for that one from now on.
        if (!addHeld && _mainCamera != null && PlayerWorldPicking.TryRaycastWorld(_mainCamera, screenPos, out Node? hit, out _)
            && PlayerWorldPicking.FindAncestor<SideEntity>(hit) is { IsAlive: true } entity)
        {
            ActiveMatch?.PlayAs(entity.Side);
        }

        PlayerWorldPicking.PerformClickSelection(_mainCamera, SelectableSide, _selection, screenPos, addHeld);
    }

    public void PerformBoxSelection(Vector2 startScreenPos, Vector2 endScreenPos, bool addHeld)
    {
        PlayerWorldPicking.PerformBoxSelection(
            _mainCamera, ActiveMatch, SelectableSide, _selection, _boxCandidates, startScreenPos, endScreenPos, addHeld);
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

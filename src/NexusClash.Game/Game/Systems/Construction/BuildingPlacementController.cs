using System;
using Godot;
using NexusClash.App;
using NexusClash.Data;
using NexusClash.Entities.Buildings;
using NexusClash.Match;
using NexusClash.Player;
using NexusClash.Systems.Goods;
using NexusClash.Systems.Lan;

namespace NexusClash.Systems.Construction;

/// <summary>
/// Manages the player's building placement preview, live validation feedback,
/// left-click confirmation, Shift multi-place, and right-click / Esc cancellation.
/// Ported 1:1 from Unity's BuildingPlacementController.
/// </summary>
public sealed partial class BuildingPlacementController : Node
{
    private Camera3D? mainCamera;
    [Export] private MatchController? matchController;

    private bool isPlacing;
    private BuildingType activeBuildingType;
    private Node3D? previewObject;
    private MeshInstance3D[]? previewRenderers;
    private PlacementValidationResult lastValidation;
    private bool hasGroundPoint;
    private PlacementPreviewState previewState = PlacementPreviewState.Valid;
    private Vector2 pendingPlacementScreenPos;

    public event Action<bool, BuildingType>? PlacementModeChanged;
    public event Action<string, Vector2>? CursorMessageShown;
    public event Action<bool>? CursorMessageHidden;
    public event Action<string, Vector2>? PlacementRefusedAtCursor;

    public bool IsPlacing => isPlacing;
    public BuildingType ActiveBuildingType => activeBuildingType;
    public PlacementValidationResult LastValidation => lastValidation;
    /// <summary>The ghost's tint after the last preview update (amber = waiting for goods).</summary>
    public PlacementPreviewState PreviewState => previewState;
    /// <summary>The ghost's root (null when not placing). For verifiers.</summary>
    public Node3D? PreviewObject => previewObject;

    private MatchController? ActiveMatch => matchController ?? MatchController.FindFor(this);

    /// <summary>
    /// What the Stockpile still lacks for the building being placed ("12 Ore",
    /// "5 Wood and 12 Ore"); empty when not placing or when the cost is covered.
    /// Independent of the spot under the cursor.
    /// </summary>
    public string MissingGoods
    {
        get
        {
            if (!isPlacing)
            {
                return string.Empty;
            }

            MatchController? match = ActiveMatch;
            SideId localSide = match != null ? match.LocalSide : SideId.Cyan;
            Stockpile? stockpile = match != null ? match.GetStockpile(localSide) : null;
            if (match == null || match.Config == null || stockpile == null)
            {
                return string.Empty;
            }

            return GoodCatalog.FormatMissing(match.Config.GetBuildingCost(activeBuildingType), stockpile.Amounts);
        }
    }

    /// <summary>True while placing a building the Stockpile can't pay for yet.</summary>
    public bool IsWaitingForGoods => !string.IsNullOrEmpty(MissingGoods);

    public void ConfigureReferences(Camera3D? cam, MatchController? match = null)
    {
        if (cam != null)
        {
            mainCamera = cam;
        }

        if (match != null)
        {
            matchController = match;
        }
    }

    public override void _ExitTree()
    {
        ClearPreviewObject(deferred: true);
    }

    public override void _Process(double delta)
    {
        MatchController? match = ActiveMatch;
        if (match != null && match.HasMatchEnded)
        {
            if (isPlacing)
            {
                CancelPlacement();
            }
            return;
        }

        if (!isPlacing || mainCamera == null || !IsInsideTree())
        {
            return;
        }

        Viewport? viewport = GetViewport();
        if (viewport == null)
        {
            return;
        }

        bool overHud = viewport.GuiGetHoveredControl() != null;
        if (overHud)
        {
            if (previewObject != null && GodotObject.IsInstanceValid(previewObject))
            {
                previewObject.Visible = false;
            }
            CursorMessageHidden?.Invoke(false);
            return;
        }

        Vector2 mousePos = viewport.GetMousePosition();
        UpdatePreviewAtScreenPoint(mousePos);
    }

    public override void _UnhandledInput(InputEvent @event)
    {
        MatchController? match = ActiveMatch;
        if (match != null && match.HasMatchEnded)
        {
            if (isPlacing)
            {
                CancelPlacement();
            }
            return;
        }

        if (!isPlacing)
        {
            return;
        }

        if (@event is InputEventKey keyEvent && keyEvent.Pressed && !keyEvent.Echo)
        {
            if (keyEvent.Keycode == Key.Escape)
            {
                CancelPlacement();
                GetViewport()?.SetInputAsHandled();
            }
            return;
        }

        if (@event is InputEventMouseButton mouseButton && mouseButton.Pressed)
        {
            if (mouseButton.ButtonIndex == MouseButton.Right)
            {
                CancelPlacement();
                GetViewport()?.SetInputAsHandled();
                return;
            }

            if (mouseButton.ButtonIndex == MouseButton.Left)
            {
                Viewport? viewport = GetViewport();
                if (viewport != null && viewport.GuiGetHoveredControl() != null)
                {
                    return;
                }

                if (mainCamera != null)
                {
                    UpdatePreviewAtScreenPoint(mouseButton.Position);
                }

                TryConfirmPlacement(mouseButton.Position, mouseButton.ShiftPressed);
                viewport?.SetInputAsHandled();
            }
            return;
        }

        if (@event is InputEventMouseMotion mouseMotion && mainCamera != null)
        {
            Viewport? viewport = GetViewport();
            if (viewport != null && viewport.GuiGetHoveredControl() != null)
            {
                return;
            }

            UpdatePreviewAtScreenPoint(mouseMotion.Position);
        }
    }

    public void BeginPlacement(BuildingType type)
    {
        if (Array.IndexOf(BuildingCatalog.BuildableTypes, type) < 0)
        {
            return;
        }

        MatchController? match = ActiveMatch;
        if (match != null && (match.HasMatchEnded || match.IsSpectating))
        {
            return;
        }

        if (match?.ControlledSide is SideId side
            && BuildingPlacementService.IsAtBuildingLimit(match, side, type, out string limitMessage))
        {
            CancelPlacement();
            PlacementRefusedAtCursor?.Invoke(limitMessage, GetViewport()?.GetMousePosition() ?? Vector2.Zero);
            return;
        }

        if (isPlacing && activeBuildingType == type)
        {
            CancelPlacement();
            return;
        }

        ClearPreviewObject();

        activeBuildingType = type;
        previewState = PlacementPreviewState.Valid;
        isPlacing = true;

        MatchConfig? config = match?.Config;
        Vector2 footprint = config != null ? config.GetBuildingFootprint(type) : BuildingCatalog.GetFootprintSize(type);
        float previewRange = 0f;
        if (BuildingCatalog.IsResourceStation(type))
        {
            previewRange = config != null ? config.ResourceStationDepositRange : 12f;
        }
        else if (type == BuildingType.Turret)
        {
            previewRange = config != null ? config.TurretRange : 9f;
        }

        previewObject = BuildingPlacementPreview.CreatePlacementPreview(type, footprint, previewRange, out previewRenderers);
        Node previewParent = match?.BuildingsContainer?.GetParent() ?? GetParent() ?? this;
        previewParent.AddChild(previewObject);
        previewObject.Visible = false;

        PlacementModeChanged?.Invoke(true, activeBuildingType);
    }

    public bool TryCancelPlacement()
    {
        if (!isPlacing)
        {
            return false;
        }

        CancelPlacement();
        return true;
    }

    public void CancelPlacement()
    {
        if (!isPlacing && previewObject == null)
        {
            return;
        }

        isPlacing = false;
        hasGroundPoint = false;
        ClearPreviewObject();
        CursorMessageHidden?.Invoke(true);
        PlacementModeChanged?.Invoke(false, activeBuildingType);
    }

    private void UpdatePreviewAtScreenPoint(Vector2 screenPos)
    {
        if (mainCamera == null || !mainCamera.IsInsideTree())
        {
            return;
        }

        if (!PlayerWorldPicking.TryIntersectGround(mainCamera, screenPos, ActiveMatch?.Map?.Terrain, out Vector3 groundPoint))
        {
            hasGroundPoint = false;
            if (previewObject != null && GodotObject.IsInstanceValid(previewObject))
            {
                previewObject.Visible = false;
            }
            CursorMessageHidden?.Invoke(false);
            return;
        }

        UpdatePreviewAtGroundPoint(groundPoint, screenPos);
    }

    private void UpdatePreviewAtGroundPoint(Vector3 groundPoint, Vector2 screenPos)
    {
        hasGroundPoint = true;

        MatchController? match = ActiveMatch;
        SideId localSide = match != null ? match.LocalSide : SideId.Cyan;
        lastValidation = BuildingPlacementService.ValidatePlacement(localSide, activeBuildingType, groundPoint, match);

        // Cost is checked last, so InsufficientResources means the spot itself is fine:
        // the ghost turns amber and the hint chip says what it waits for (no cursor box,
        // so the message isn't shown twice). Any other failure is about the spot: red
        // ghost and the reason next to the cursor.
        previewState = lastValidation.IsValid
            ? PlacementPreviewState.Valid
            : lastValidation.Reason == PlacementFailureReason.InsufficientResources
                ? PlacementPreviewState.WaitingForGoods
                : PlacementPreviewState.Invalid;

        if (previewObject != null && GodotObject.IsInstanceValid(previewObject))
        {
            previewObject.Visible = true;
            previewObject.GlobalPosition = lastValidation.PlacementPosition;
            BuildingPlacementPreview.SetPreviewState(previewRenderers, previewState);
        }

        if (previewState == PlacementPreviewState.Invalid)
        {
            CursorMessageShown?.Invoke(lastValidation.Message, screenPos);
        }
        else
        {
            CursorMessageHidden?.Invoke(false);
        }
    }

    /// <summary>
    /// Moves the ghost to <paramref name="groundPoint"/> (cursor at <paramref name="screenPos"/>)
    /// and re-validates, as the game does every frame. For verifiers.
    /// </summary>
    public void UpdatePreviewAt(Vector3 groundPoint, Vector2 screenPos)
    {
        if (!isPlacing)
        {
            return;
        }

        UpdatePreviewAtGroundPoint(groundPoint, screenPos);
    }

    /// <summary>
    /// A placement click at <paramref name="groundPoint"/> (cursor at <paramref name="screenPos"/>),
    /// as if the pointer were there; <paramref name="keepPlacing"/> = Shift held. For
    /// verifiers; the game uses the mouse.
    /// </summary>
    public bool TryConfirmPlacementAt(Vector3 groundPoint, Vector2 screenPos, bool keepPlacing = false)
    {
        if (!isPlacing)
        {
            return false;
        }

        UpdatePreviewAtGroundPoint(groundPoint, screenPos);
        return TryConfirmPlacement(screenPos, keepPlacing);
    }

    private bool TryConfirmPlacement(Vector2 screenPos, bool keepPlacing)
    {
        if (!hasGroundPoint)
        {
            PlacementRefusedAtCursor?.Invoke("Unbuildable ground", screenPos);
            return false;
        }

        var lan = LanSession.From(this);
        if (lan != null && lan.IsLanMatch && !lan.IsGameplayReady)
        {
            return false;
        }

        MatchController? match = ActiveMatch;
        if (lan != null && lan.IsLanGuest)
        {
            pendingPlacementScreenPos = screenPos;
            match?.LanSync?.SendPlaceBuildingToHost(activeBuildingType, lastValidation.PlacementPosition, keepPlacing);
            return true;
        }

        SideId localSide = match != null ? match.LocalSide : SideId.Cyan;
        if (BuildingPlacementService.TryPlaceBuilding(
            localSide,
            activeBuildingType,
            lastValidation.PlacementPosition,
            out _,
            out PlacementValidationResult result,
            match))
        {
            NexusClashAudio.PlayCue(this, AudioCue.Build);
            if (keepPlacing)
            {
                // Shift: stay in placement mode; the next preview update re-validates
                // (the spot just taken now reads "Blocked by building").
                PlacementModeChanged?.Invoke(true, activeBuildingType);
            }
            else
            {
                CancelPlacement();
            }
            return true;
        }

        // Refused: keep the preview active, leave the Stockpile intact, flash the
        // cursor box with the reason (no second message box).
        lastValidation = result;
        previewState = result.Reason == PlacementFailureReason.InsufficientResources
            ? PlacementPreviewState.WaitingForGoods
            : PlacementPreviewState.Invalid;
        BuildingPlacementPreview.SetPreviewState(previewRenderers, previewState);
        string reason = string.IsNullOrEmpty(result.Message) ? "Cannot place here" : result.Message;
        PlacementRefusedAtCursor?.Invoke(reason, screenPos);
        return false;
    }

    /// <summary>
    /// Applies the authoritative Host placement outcome received by a LAN Guest.
    /// Accepted clears placement mode (unless Shift-kept); refused shows the cursor
    /// reason, leaves the Stockpile intact, and keeps the placement preview active.
    /// </summary>
    public void ApplyNetworkPlacementOutcome(
        bool accepted,
        PlacementFailureReason reason,
        string? message,
        Vector3 placementPosition,
        bool keepPlacing)
    {
        if (accepted)
        {
            if (!isPlacing)
            {
                return;
            }

            NexusClashAudio.PlayCue(this, AudioCue.Build);
            if (keepPlacing)
            {
                PlacementModeChanged?.Invoke(true, activeBuildingType);
            }
            else
            {
                CancelPlacement();
            }
            return;
        }

        if (!isPlacing)
        {
            return;
        }

        lastValidation = new PlacementValidationResult(false, reason, message ?? string.Empty, placementPosition);
        previewState = reason == PlacementFailureReason.InsufficientResources
            ? PlacementPreviewState.WaitingForGoods
            : PlacementPreviewState.Invalid;
        if (previewRenderers != null)
        {
            BuildingPlacementPreview.SetPreviewState(previewRenderers, previewState);
        }

        string displayReason = string.IsNullOrEmpty(message) ? "Cannot place here" : message;
        PlacementRefusedAtCursor?.Invoke(displayReason, pendingPlacementScreenPos);
    }

    private void ClearPreviewObject(bool deferred = false)
    {
        if (previewObject != null && GodotObject.IsInstanceValid(previewObject))
        {
            if (deferred)
            {
                if (!previewObject.IsQueuedForDeletion())
                {
                    previewObject.QueueFree();
                }
            }
            else
            {
                previewObject.GetParent()?.RemoveChild(previewObject);
                previewObject.Free();
            }
        }
        previewObject = null;
        previewRenderers = null;
    }
}

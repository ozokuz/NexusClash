using System.Collections.Generic;
using System.Linq;
using Godot;
using NexusClash.Entities.Deposits;
using NexusClash.Entities.Units;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Views;
using NexusClash.Systems.Orders;
using NexusClash.Ui.Screens;
using NexusClash.World;
using NexusClash.World.Clearing;

namespace NexusClash.Player;

/// <summary>What a click or the end of a drag would have the selected Workers clear.</summary>
/// <param name="Piece">The one piece under the cursor; none for an area.</param>
/// <param name="Area">The area dragged over or painted; null for one piece.</param>
/// <param name="Preview">What of it the player knows of.</param>
/// <param name="CanBeTakenApart">True for one piece that can be taken apart for all of it, or torn for a part.</param>
/// <param name="TakesApart">True when it would be taken apart.</param>
public sealed record ClearDraft(EntityId Piece, ClearArea? Area, ClearingPreview Preview, bool CanBeTakenApart = false, bool TakesApart = false);

/// <summary>
/// Clear Orders from the local player: <see cref="GameActions.ClearGround"/> or the button of the selection panel has the selected Workers clear the piece clicked next, or the area
/// dragged over or painted (HumanPlayerInput.Brush.cs), until a right-click or the same key puts that back. The area lies square to the camera. Everything shown comes from the view, so it never tells of a piece the Team hasn't found.
/// </summary>
public sealed partial class HumanPlayerInput
{
    /// <summary>The press that a drag began with: where on the screen, and the ground there, which stays while the camera moves.</summary>
    private (Vector2 Screen, Vector3 Ground)? _clearFrom;
    private bool _isClearDragging;

    /// <summary>True while a left-click says what to clear.</summary>
    public bool IsClearing { get; private set; }

    /// <summary>What letting go now would clear; null when nothing is under the cursor.</summary>
    public ClearDraft? ClearDraft { get; private set; }

    /// <summary>True when the selected Units can clear something in this match.</summary>
    public bool CanClear => ActiveMatch is { HasMatchEnded: false, IsSpectating: false } match && _selection.CanTakeOrders && SelectedClearers(match).Count > 0;

    /// <summary>Has the next left-click or drag say what to clear, or puts that back; false when nobody selected can.</summary>
    public bool ToggleClearing()
    {
        if (StopClearing())
        {
            return true;
        }

        if (!CanClear)
        {
            return false;
        }

        if (RefusalToGiveOrders() is string refusal)
        {
            OrderRefused?.Invoke(refusal);
            return true;
        }

        CancelAim();
        PutSchemeBack();
        AimedAnswer = null;
        ReadyForAim();
        CancelBoxDrag();
        IsClearing = true;
        return true;
    }

    /// <summary>Puts it back; false when nothing was to be cleared.</summary>
    public bool StopClearing()
    {
        bool wasClearing = IsClearing;
        IsClearing = false;
        LetGoOfArea();
        return wasClearing;
    }

    /// <summary>What a left-click or letting go would do now.</summary>
    public string ClearHint()
    {
        if (!IsClearing || ActiveMatch is not MatchController match)
        {
            return string.Empty;
        }

        int workers = SelectedClearers(match).Count;
        return IsBrushing ? BrushHint(match, workers)
            : ClearDraft is not ClearDraft draft ? ClearingText.HowTo
            : draft.CanBeTakenApart ? ClearingText.OfWreck(draft.Preview, match.Config, workers, draft.TakesApart)
            : draft.Area == null ? ClearingText.OfPiece(draft.Preview, match.Config, workers)
            : ClearingText.OfArea(draft.Preview, match.Config, workers);
    }

    /// <summary>Moves the cursor to <paramref name="screenPos"/>, as the game does every frame: a new view may know more, and the camera may have moved.</summary>
    public void MoveClearingTo(Vector2 screenPos)
    {
        if (IsClearing && IsBrushing && ActiveMatch is { LastView: MatchView seen, Definitions: MatchDefinitions known } painted)
        {
            PaintTo(painted, seen, known, screenPos);
            return;
        }

        ClearDraft = null;
        if (!IsClearing || ActiveMatch is not { LastView: MatchView view, Definitions: MatchDefinitions definitions } match)
        {
            return;
        }

        if (_clearFrom is (Vector2 screen, Vector3 from))
        {
            _isClearDragging |= (screenPos - screen).LengthSquared() >= _dragThresholdPixels * _dragThresholdPixels;
            if (_isClearDragging)
            {
                if (_mainCamera != null && PlayerWorldPicking.TryIntersectGround(_mainCamera, screenPos, match.Map?.Terrain, out Vector3 to))
                {
                    ClearArea area = AreaBetween(from, OnMap(match, to), _mainCamera.GlobalBasis.X);
                    ClearDraft = new ClearDraft(EntityId.None, area, ClearingPreview.ForArea(view, definitions, match.StartSettings(), area));
                }

                return;
            }
        }

        if (PlayerWorldPicking.TryRaycastWorld(_mainCamera, screenPos, out _, out Deposit? deposit, out _)
            && deposit != null && ClearingPreview.ForPiece(view, definitions, match.StartSettings(), deposit.Id) is { Pieces.Count: > 0 } piece)
        {
            bool canBeTakenApart = ClearingPreview.CanBeTakenApart(definitions, match.StartSettings(), piece.Pieces[0]);
            bool takesApart = canBeTakenApart && !ControlBindings.Current.IsHeld(GameActions.OtherOrderModifier);
            ClearDraft = new ClearDraft(deposit.Id, null, takesApart ? ClearingPreview.ForPiece(view, definitions, match.StartSettings(), deposit.Id, withCare: true) : piece, canBeTakenApart, takesApart);
        }
    }

    /// <summary>Presses the left button at <paramref name="screenPos"/>: a drag may begin there.</summary>
    public void PressToClear(Vector2 screenPos)
    {
        if (ActiveMatch is MatchController match && PlayerWorldPicking.TryIntersectGround(_mainCamera, screenPos, match.Map?.Terrain, out Vector3 ground))
        {
            _clearFrom = (screenPos, OnMap(match, ground));
            _isClearDragging = false;
            _brushPath = null;
        }
    }

    /// <summary>Lets go at <paramref name="screenPos"/> and gives the Order. With <paramref name="queued"/> it comes after the others, and the next thing to clear can be picked at once.</summary>
    public void ReleaseToClear(Vector2 screenPos, bool queued)
    {
        if (_clearFrom == null || ActiveMatch is not MatchController match)
        {
            return;
        }

        MoveClearingTo(screenPos);
        ClearDraft? draft = ClearDraft;
        LetGoOfArea();
        if (draft == null || draft.Preview.Pieces.Count == 0)
        {
            OrderRefusedAtCursor?.Invoke(OrderRejectionText.Format(MatchOrderKind.Clear, OrderRejection.NothingToClear), screenPos);
            return;
        }

        EntityId[] workers = IdsOf(SelectedClearers(match));
        MatchOrder order = draft.Area is ClearArea area
            ? MatchOrder.Clear(match.LocalSide, workers, area)
            : MatchOrder.ForUnits(draft.TakesApart ? MatchOrderKind.TakeApart : MatchOrderKind.Clear, match.LocalSide, workers, draft.Piece);
        PingOrder(MatchOrderKind.Clear, null, (draft.Area?.Center ?? draft.Preview.Pieces[0].Position).ToGodot());
        GiveGladeOrder(queued ? order with { Value = order.Value | MatchOrder.QueuedFlag } : order);
        if (!queued)
        {
            StopClearing();
        }
    }

    /// <summary>The ground between two corners, square to a camera whose right is <paramref name="right"/>.</summary>
    private static ClearArea AreaBetween(Vector3 from, Vector3 to, Vector3 right)
    {
        int turn = Mathf.PosMod(Mathf.RoundToInt(Mathf.Atan2(right.Z, right.X) * (ClearArea.FullTurn / Mathf.Tau)), ClearArea.FullTurn);
        System.Numerics.Vector3 along = new ClearArea(default, 0f, 0f, turn).Along;
        Vector3 across = to - from;
        return new ClearArea(
            ((from + to) * 0.5f).ToNumerics(),
            Mathf.Abs((across.X * along.X) + (across.Z * along.Z)) * 0.5f,
            Mathf.Abs((across.Z * along.X) - (across.X * along.Z)) * 0.5f,
            turn);
    }

    private static Vector3 OnMap(MatchController match, Vector3 point)
    {
        System.Numerics.Vector2 half = match.StartSettings().MapSize * 0.5f;
        return point with { X = Mathf.Clamp(point.X, -half.X, half.X), Z = Mathf.Clamp(point.Z, -half.Y, half.Y) };
    }

    /// <summary>The selected Units that can clear.</summary>
    private List<Unit> SelectedClearers(MatchController match) =>
        [.. _selection.SelectedUnits.Where(unit => unit.Shown is UnitView shown && shown.Side == match.LocalSide && Clearers.Has(match, shown))];

    /// <summary>Takes a click while something is to be cleared; true when it used it.</summary>
    private bool HandleClearInput(InputEvent @event)
    {
        if (!IsClearing)
        {
            return false;
        }

        switch (@event)
        {
            case InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left } press:
                PressToClear(press.Position);
                return true;
            case InputEventMouseButton { Pressed: false, ButtonIndex: MouseButton.Left } release:
                ReleaseToClear(release.Position, ControlBindings.Current.IsHeld(GameActions.AddModifier, release));
                return true;
            case InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Right }:
                return StopClearing();
            default:
                return false;
        }
    }

    private void LetGoOfArea()
    {
        _clearFrom = null;
        _isClearDragging = false;
        _brushPath = null;
        ClearDraft = null;
    }

    /// <summary>Follows the cursor, and puts it back once nobody who can clear is selected any more, a building is placed or the match ended.</summary>
    private void KeepClearingWhileItIsPossible()
    {
        if (!IsClearing)
        {
            return;
        }

        if (!CanClear || _placementController is { IsPlacing: true })
        {
            StopClearing();
        }
        else if (MatchFlowController.IsOverlayActiveIn(this))
        {
            // The button may be let go over the menu, which isn't heard here.
            LetGoOfArea();
        }
        else if (GetViewport() is Viewport viewport)
        {
            if (_clearFrom == null && viewport.GuiGetHoveredControl() != null)
            {
                ClearDraft = null;
            }
            else
            {
                MoveClearingTo(viewport.GetMousePosition());
            }
        }
    }
}

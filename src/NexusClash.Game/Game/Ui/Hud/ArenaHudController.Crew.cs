using System.Collections.Generic;
using Godot;
using NexusClash.Entities.Buildings;
using NexusClash.Player;
using NexusClash.Simulation.Matches;
using NexusClash.Ui.World;

namespace NexusClash.Ui.Hud;

/// <summary>Crews in the HUD: passes the selection panel's releases on to the bound player input, and shows at the cursor when a right-click would send Units in.</summary>
public sealed partial class ArenaHudController
{
    [Export] private CursorMessageBox _cursorHint = null!;

    /// <summary>The box next to the cursor that says what a right-click there does.</summary>
    public CursorMessageBox CursorHint => _cursorHint;

    private void BindCrewReleases()
    {
        _selectionView.CrewReleaseRequested -= ReleaseCrew;
        _selectionView.CrewReleaseRequested += ReleaseCrew;
    }

    private void ReleaseCrew(Building building, IReadOnlyList<EntityId> units) => _boundInput?.ReleaseCrewForLocalPlayer(building, units);

    private void RefreshCrewHint()
    {
        Viewport viewport = GetViewport();
        Vector2 pointer = viewport.GetMousePosition();
        bool isCovered = _cursorMessage.IsVisible || viewport.GuiGetHoveredControl() != null;
        ShowCursorHint(isCovered || _boundInput == null ? string.Empty : HintAt(_boundInput, pointer), pointer);
    }

    /// <summary>What a click at <paramref name="pointer"/> would do, or else what the Deposit there holds.</summary>
    private static string HintAt(HumanPlayerInput input, Vector2 pointer)
    {
        if (input.AimedAnswer is EventAnswer answer)
        {
            return $"Left-click a place: {answer.Text}";
        }

        if (input.AimedScheme != null)
        {
            return input.SchemeHintAt(pointer);
        }

        if (input.RelicHint() is { Length: > 0 } relic)
        {
            return relic;
        }

        if (input.IsClearing)
        {
            return input.ClearHint();
        }

        if (input.TellHintAt(pointer) is { Length: > 0 } tell)
        {
            return tell;
        }

        if (input.Aim != null)
        {
            return input.AimHintAt(pointer);
        }

        return input.RightClickHintAt(pointer) is { Length: > 0 } hint ? hint : input.DepositHintAt(pointer);
    }

    /// <summary>Shows <paramref name="hint"/> next to <paramref name="pointer"/>, or hides the box when there is nothing to say.</summary>
    public void ShowCursorHint(string hint, Vector2 pointer)
    {
        if (hint.Length > 0)
        {
            _cursorHint.Show(hint, pointer);
        }
        else if (_cursorHint.IsVisible)
        {
            _cursorHint.HideNow();
        }
    }
}

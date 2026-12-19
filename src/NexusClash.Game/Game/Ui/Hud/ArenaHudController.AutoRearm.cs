namespace NexusClash.Ui.Hud;

/// <summary>Passes the selection panel's Auto-rearm button on to the bound player input as the toggle Order.</summary>
public sealed partial class ArenaHudController
{
    private void BindAutoRearmToggle()
    {
        if (_selectionView == null)
        {
            return;
        }

        _selectionView.AutoRearmToggleRequested -= ToggleAutoRearm;
        _selectionView.AutoRearmToggleRequested += ToggleAutoRearm;
    }

    private void ToggleAutoRearm() => _boundInput?.ToggleAutoRearmOnSelection();
}

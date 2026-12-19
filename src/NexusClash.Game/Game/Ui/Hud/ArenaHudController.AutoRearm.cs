namespace NexusClash.Ui.Hud;

/// <summary>Passes the selection panel's Auto-rearm button on to the bound player input as the toggle Order.</summary>
public sealed partial class ArenaHudController
{
    private void BindAutoRearmToggle()
    {
        if (selectionView == null)
        {
            return;
        }

        selectionView.AutoRearmToggleRequested -= ToggleAutoRearm;
        selectionView.AutoRearmToggleRequested += ToggleAutoRearm;
    }

    private void ToggleAutoRearm() => boundInput?.ToggleAutoRearmOnSelection();
}

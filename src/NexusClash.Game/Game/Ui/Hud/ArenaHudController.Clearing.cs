namespace NexusClash.Ui.Hud;

/// <summary>Passes the selection panel's Clear button on to the bound player input.</summary>
public sealed partial class ArenaHudController
{
    private void BindClearButton()
    {
        _selectionView.ClearRequested -= ToggleClearing;
        _selectionView.ClearRequested += ToggleClearing;
    }

    private void ToggleClearing() => _boundInput?.ToggleClearing();
}

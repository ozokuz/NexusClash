using Godot;
using NexusClash.Player;
using NexusClash.Ui.Hud.InputMode;
using NexusClash.Ui.Kit;

namespace NexusClash.Ui.Hud;

/// <summary>Combat and building mode in the HUD: the switch on top of the build bar, and the key caps in it, which are only on what the number keys pick now.</summary>
public sealed partial class ArenaHudController
{
    [Export] private InputModeView _inputMode = null!;

    private HumanPlayerInput? _modeInput;

    public InputModeView InputMode => _inputMode;

    private void MakeRoomForInputMode()
    {
        _buildBar.PagePicked += page => _modeInput?.OpenBuildPage(page);
        foreach (Control panel in new[] { _buildBar.Panel, Ticker.Panel })
        {
            panel.ItemRectChanged += PlaceInputMode;
            panel.VisibilityChanged += PlaceInputMode;
        }

        _inputMode.Button.ThemeChanged += PlaceInputMode;
        PlaceInputMode();
    }

    private void BindInputMode()
    {
        UnbindInputMode();
        _modeInput = _boundInput;
        if (_modeInput != null)
        {
            _modeInput.BuildKeysChanged += ShowInputMode;
            _modeInput.AimedAbilityChanged += ShowInputMode;
        }

        _inputMode.Bind(_modeInput, () => _boundMatch is { } match ? match.Config.BuildMenuOf(match.LocalSide) : BuildMenu.OnOnePage([]));
        ShowInputMode();
    }

    private void UnbindInputMode()
    {
        if (_modeInput != null)
        {
            _modeInput.BuildKeysChanged -= ShowInputMode;
            _modeInput.AimedAbilityChanged -= ShowInputMode;
            _modeInput = null;
        }
    }

    private void ShowInputMode()
    {
        _buildBar.ShowKeys(_modeInput?.LiveBuildKeys ?? default);
        _inputMode.Refresh();
    }

    /// <summary>The switch is there where there is a build bar, above it and the pinned ticker, and the notices stand above the switch.</summary>
    private void PlaceInputMode()
    {
        UiKit.SetActive(_inputMode.Button, _buildBar.Panel.Visible);
        float below = Ticker.Panel.Visible ? Mathf.Min(_buildBar.Top, Ticker.Panel.GetGlobalRect().Position.Y) : _buildBar.Top;
        _inputMode.PlaceOn(below, _buildBar.Panel.GetGlobalRect().Position.X);
        _passingNotice.Lift = (Ticker.Panel.Visible ? Ticker.Panel.Size.Y + PanelGap : 0f)
            + (_inputMode.Button.Visible ? _inputMode.Button.CustomMinimumSize.Y + InputModeView.Gap : 0f);
    }
}

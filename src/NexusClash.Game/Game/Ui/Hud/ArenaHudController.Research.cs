using Godot;
using NexusClash.Match;
using NexusClash.Player;
using NexusClash.Ui.Hud.Research;
using NexusClash.Ui.Kit;

namespace NexusClash.Ui.Hud;

/// <summary>Research in the HUD: its button, and the screen that it, the K key and a Study Hall open.</summary>
public sealed partial class ArenaHudController
{
    [Export] private ResearchScreen _research = null!;
    [Export] private UiButton _researchButton = null!;

    public ResearchScreen Research => _research;
    public UiButton ResearchButton => _researchButton;

    private void MakeRoomForResearch()
    {
        _researchButton.Pressed += _research.Toggle;
        _selectionView.StudyBar.TreeAsked += hall => _research.Open(hall);
        UiKit.AddTooltip(_researchButton, new TooltipContent
        {
            Title = "Research",
            Hotkey = ControlBindings.KeyLabel(ControlBindings.ToggleResearch),
            Body = "What you can learn, what you study now, and what is known of the others.",
        });
    }

    private void BindResearch(MatchController? match) => _research.Bind(match);

    /// <summary>The button is there where anybody can learn something.</summary>
    private void RefreshResearch() => UiKit.SetActive(_researchButton, _research.HasResearch);
}

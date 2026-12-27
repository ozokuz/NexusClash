using Godot;
using NexusClash.Match;
using NexusClash.Player;
using NexusClash.Simulation.Matches;
using NexusClash.Ui.Hud.Research;
using NexusClash.Ui.Kit;
using NexusClash.World;

namespace NexusClash.Ui.Hud;

/// <summary>Research in the HUD: its button, and the screen that it, the K key and a Study Hall open.</summary>
public sealed partial class ArenaHudController
{
    [Export] private ResearchScreen _research = null!;
    [Export] private UiButton _researchButton = null!;

    private MatchController? _researchOf;

    public ResearchScreen Research => _research;
    public UiButton ResearchButton => _researchButton;

    private void MakeRoomForResearch()
    {
        _researchButton.Pressed += _research.Toggle;
        _selectionView.LearningBar.MoveAsked += laboratory => _placementController?.BeginMove(laboratory);
        _selectionView.StudyBar.TreeAsked += hall => _research.Open(hall);
        UiKit.AddTooltip(_researchButton, () => new TooltipContent
        {
            Title = "Research",
            Hotkey = ControlBindings.Current.Label(GameActions.ToggleResearch),
            Body = "What you can learn, what you study now, and what is known of the others.",
        });
    }

    private void BindResearch(MatchController? match)
    {
        if (_researchOf != null && IsInstanceValid(_researchOf))
        {
            _researchOf.ResearchNews -= MarkTest;
        }

        _researchOf = match;
        _research.Bind(match);
        if (match != null)
        {
            match.ResearchNews += MarkTest;
        }
    }

    /// <summary>Whoever hears a test of another Side hears where.</summary>
    private void MarkTest(TickEvent news)
    {
        if (news is TestHeard && _researchOf?.Controls(news.Side) == false)
        {
            _minimapView.Ping(news.Position.ToGodot());
        }
    }

    /// <summary>The button is there where anybody can learn something.</summary>
    private void RefreshResearch() => UiKit.SetActive(_researchButton, _research.HasResearch);
}

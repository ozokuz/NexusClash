using Godot;
using NexusClash.Match;
using NexusClash.Simulation.Matches;
using NexusClash.Ui.Hud.Panels;
using NexusClash.Ui.Hud.Research;
using NexusClash.World;

namespace NexusClash.Ui.Hud;

/// <summary>Research in the HUD: the screen that its key, its button and a Study Hall open.</summary>
public sealed partial class ArenaHudController
{
    [Export] private ResearchScreen _research = null!;

    private MatchController? _researchOf;

    public ResearchScreen Research => _research;

    private void ListenForResearch()
    {
        _selectionView.LearningBar.MoveAsked += laboratory => _placementController?.BeginMove(laboratory);
        _selectionView.StudyBar.TreeAsked += hall =>
        {
            if (_panels.Open(HudPanelTable.Research))
            {
                _research.ChooseHall(hall);
            }
        };
    }

    private void BindResearch(MatchController? match)
    {
        if (_researchOf != null && IsInstanceValid(_researchOf))
        {
            _researchOf.ResearchNews -= MarkTest;
        }

        _researchOf = match;
        _panels.Close(HudPanelTable.Research);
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
}

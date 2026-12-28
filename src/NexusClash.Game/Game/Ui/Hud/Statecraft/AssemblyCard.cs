using System.Linq;
using Godot;
using NexusClash.App;
using NexusClash.Data;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Views;
using NexusClash.Ui.Hud.SelectionPanel;
using NexusClash.Ui.Hud.Shocks;
using NexusClash.Ui.Kit;

namespace NexusClash.Ui.Hud.Statecraft;

/// <summary>The vote that is open, with what everybody has said so far and the player's yes or no, authored in assembly_card.tscn, in the panel for trade. Once it is law only its name and who broke it are left.</summary>
public sealed partial class AssemblyCard : PanelContainer
{
    [Export] private Label _title = null!;
    [Export] private Label _clock = null!;
    [Export] private Label _law = null!;
    [Export] private Label _text = null!;
    [Export] private Label _votes = null!;
    [Export] private Control _answers = null!;
    [Export] private UiButton _yesButton = null!;
    [Export] private UiButton _noButton = null!;

    private MatchController? _match;
    private MotionView? _open;

    public string LawName => _law.Text;
    public string VotesText => _votes.Text;
    public UiButton YesButton => _yesButton;
    public UiButton NoButton => _noButton;

    private SideId? Side => _match != null && IsInstanceValid(_match) ? _match.ControlledSeat : null;

    public void Bind(MatchController? match)
    {
        _match = match;
        _open = null;
        Refresh();
    }

    public override void _Process(double delta) => Refresh();

    /// <summary>Shows what the last view says.</summary>
    public void Refresh()
    {
        AssemblyView? assembly = _match != null && IsInstanceValid(_match) ? _match.LastView?.Assembly : null;
        MotionView? shown = assembly?.Open ?? assembly?.Law;
        UiKit.SetActive(this, shown != null);
        if (assembly == null || shown == null)
        {
            _open = null;
            return;
        }

        bool isOpen = assembly.Open != null;
        if (isOpen && _open == null)
        {
            NexusClashAudio.PlayCue(this, AudioCue.Bell);
        }

        _open = assembly.Open;
        bool mayVote = isOpen && Side is SideId voter && _match!.LastView!.Outcome.IsDefeated(voter) == false;
        bool? own = assembly.Votes.FirstOrDefault(vote => vote.Side == Side)?.IsYes;
        UiKit.SetText(_title, !isOpen ? "The law until the Storm" : shown.By == Side ? "You put a law to all" : $"{SideNames.Of(shown.By)} puts a law to all");
        UiKit.SetText(_clock, shown.SecondsLeft is float seconds ? ShockText.Clock(seconds) : string.Empty);
        UiKit.SetText(_law, LawText.NameOf(shown, _match!.Config));
        UiKit.SetText(_text, LawText.Of(shown, _match.Config));
        UiKit.SetActive(_text, isOpen);
        string votes = isOpen ? LawText.Votes(assembly) : LawText.Breaches(assembly);
        UiKit.SetText(_votes, votes);
        UiKit.SetActive(_votes, votes.Length > 0);
        UiKit.SetActive(_answers, mayVote);
        _yesButton.Disabled = own == true;
        _noButton.Disabled = own == false;
    }

    /// <summary>Connected in assembly_card.tscn, bound to true for yes and false for no.</summary>
    public void OnVotePressed(bool isYes)
    {
        if (Side is SideId side)
        {
            HudOrders.Give(this, _match, MatchOrder.Vote(side, isYes));
        }
    }
}

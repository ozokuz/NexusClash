using Godot;
using NexusClash.Ui.Kit;

namespace NexusClash.Ui.Screens.Title;

/// <summary>
/// Asks the Host for a preset's name when saving or renaming a Map preset or Match preset in Match
/// setup, authored in preset_name_dialog.tscn. Its buttons, and Enter in the name field, are raised
/// as <see cref="CancelRequested"/> and <see cref="SubmitRequested"/>; the owner checks the name and
/// shows any problem with <see cref="ShowProblem"/>.
/// </summary>
public sealed partial class PresetNameDialog : Panel
{
    [Signal]
    public delegate void CancelRequestedEventHandler();

    [Signal]
    public delegate void SubmitRequestedEventHandler();

    [Export] private Label _heading = null!;
    [Export] private Label _detail = null!;
    [Export] private LineEdit _nameEdit = null!;
    [Export] private Label _problem = null!;
    [Export] private UiButton _cancelButton = null!;
    [Export] private UiButton _submitButton = null!;

    public Label Heading => _heading;
    public Label Detail => _detail;
    public LineEdit NameEdit => _nameEdit;
    public Label ProblemLabel => _problem;
    public UiButton CancelButton => _cancelButton;
    public UiButton SubmitButton => _submitButton;
    /// <summary>The name typed so far.</summary>
    public string EnteredName => _nameEdit.Text;

    /// <summary>Shows the dialog with <paramref name="title"/>, <paramref name="body"/>, a starting <paramref name="name"/> and the submit button's <paramref name="verb"/>.</summary>
    public void Open(string title, string body, string name, string verb)
    {
        _heading.Text = title;
        _detail.Text = body;
        _detail.Visible = body.Length > 0;
        _nameEdit.Text = name;
        _submitButton.Text = verb;
        ShowProblem(string.Empty);
        Visible = true;
        if (_nameEdit.IsInsideTree())
        {
            _nameEdit.GrabFocus();
            _nameEdit.SelectAll();
        }
    }

    /// <summary>Says why the typed name can't be used; empty hides the message.</summary>
    public void ShowProblem(string text)
    {
        UiKit.SetStatusText(_problem, text, isError: true);
        _problem.Visible = text.Length > 0;
    }

    public void OnCancelPressed() => EmitSignal(SignalName.CancelRequested);

    public void OnSubmitPressed() => EmitSignal(SignalName.SubmitRequested);

    public void OnNameSubmitted(string text) => EmitSignal(SignalName.SubmitRequested);
}

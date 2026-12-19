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

    [Export] private Label heading = null!;
    [Export] private Label detail = null!;
    [Export] private LineEdit nameEdit = null!;
    [Export] private Label problem = null!;
    [Export] private UiButton cancelButton = null!;
    [Export] private UiButton submitButton = null!;

    public Label Heading => heading;
    public Label Detail => detail;
    public LineEdit NameEdit => nameEdit;
    public Label ProblemLabel => problem;
    public UiButton CancelButton => cancelButton;
    public UiButton SubmitButton => submitButton;
    /// <summary>The name typed so far.</summary>
    public string EnteredName => nameEdit.Text;

    /// <summary>Shows the dialog with <paramref name="title"/>, <paramref name="body"/>, a starting <paramref name="name"/> and the submit button's <paramref name="verb"/>.</summary>
    public void Open(string title, string body, string name, string verb)
    {
        heading.Text = title;
        detail.Text = body;
        detail.Visible = body.Length > 0;
        nameEdit.Text = name;
        submitButton.Text = verb;
        ShowProblem(string.Empty);
        Visible = true;
        if (nameEdit.IsInsideTree())
        {
            nameEdit.GrabFocus();
            nameEdit.SelectAll();
        }
    }

    /// <summary>Says why the typed name can't be used; empty hides the message.</summary>
    public void ShowProblem(string text)
    {
        UiKit.SetStatusText(problem, text, isError: true);
        problem.Visible = text.Length > 0;
    }

    public void OnCancelPressed() => EmitSignal(SignalName.CancelRequested);

    public void OnSubmitPressed() => EmitSignal(SignalName.SubmitRequested);

    public void OnNameSubmitted(string text) => EmitSignal(SignalName.SubmitRequested);
}

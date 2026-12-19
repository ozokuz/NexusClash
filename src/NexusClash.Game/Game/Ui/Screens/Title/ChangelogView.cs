using System.IO;
using Godot;
using NexusClash.Ui.Kit;

namespace NexusClash.Ui.Screens.Title;

/// <summary>
/// The title screen's Changelog card, authored in changelog.tscn. It fills in the release notes of
/// the current version and asks to be closed through <see cref="CloseRequested"/>.
/// </summary>
public sealed partial class ChangelogView : Panel
{
    public const string ReleaseNotesPath = "res://Game/Ui/Screens/Title/ReleaseNotes.txt";

    [Signal]
    public delegate void CloseRequestedEventHandler();

    [Export] private UiPanel _card = null!;
    [Export] private Label _releaseTitle = null!;
    [Export] private RichTextLabel _notes = null!;
    [Export] private UiButton _closeButton = null!;

    public Control Root => this;
    public UiPanel Card => _card;
    public UiButton CloseButton => _closeButton;

    public override void _Ready()
    {
        _releaseTitle.Text = $"v{TitleScreenController.AppVersion} — Godot Port";
        _notes.Text = LoadReleaseNotes()
            .Replace("<b>", "[b]")
            .Replace("</b>", "[/b]");
    }

    public void OnClosePressed() => EmitSignal(SignalName.CloseRequested);

    private static string LoadReleaseNotes()
    {
        string abs = ProjectSettings.GlobalizePath(ReleaseNotesPath);
        if (File.Exists(abs))
        {
            return File.ReadAllText(abs).TrimEnd();
        }

        if (Godot.FileAccess.FileExists(ReleaseNotesPath))
        {
            return Godot.FileAccess.GetFileAsString(ReleaseNotesPath).TrimEnd();
        }

        return "Release notes are unavailable.";
    }
}

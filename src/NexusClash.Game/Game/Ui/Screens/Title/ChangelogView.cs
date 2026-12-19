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

    [Export] private UiPanel card = null!;
    [Export] private Label releaseTitle = null!;
    [Export] private RichTextLabel notes = null!;
    [Export] private UiButton closeButton = null!;

    public Control Root => this;
    public UiPanel Card => card;
    public UiButton CloseButton => closeButton;

    public override void _Ready()
    {
        releaseTitle.Text = $"v{TitleScreenController.AppVersion} — Godot Port";
        notes.Text = LoadReleaseNotes()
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
